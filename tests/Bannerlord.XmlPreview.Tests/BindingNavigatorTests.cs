using System.IO;
using System.Windows;
using System.Windows.Threading;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.ViewModels;
using Bannerlord.XmlPreview.ViewModels.Mocks;
using Xunit;

namespace Bannerlord.XmlPreview.Tests;

public sealed partial class AuthoringTests
{
    private const string Screen = """
        <Prefab><Window><Widget Id="root"><Children>
          <Widget Id="panel" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" IsVisible="@ShowPanel"><Children>
            <TextWidget Id="title" Text="@Title"/>
            <TextWidget Id="again" Text="@Title" SuggestedWidth="@Wide" Color="@Tint"/>
          </Children></Widget>
          <Widget Id="outer" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" IsVisible="@ShowOuter"><Children>
            <Widget Id="inner" IsHidden="@HideInner"><Children><TextWidget Id="deep" Text="@Deep"/></Children></Widget>
          </Children></Widget>
          <Widget Id="fixed" IsVisible="false"><Children><TextWidget Text="@Never"/></Children></Widget>
          <ListPanel Id="list" DataSource="{Rows}"><ItemTemplate><TextWidget Id="cell" Text="@Row" IsVisible="@ShowPanel"/></ItemTemplate></ListPanel>
        </Children></Widget></Window></Prefab>
        """;

    private static Task OnScreen(Func<Fixture, Task> test) => Sta(async () =>
    {
        using var fixture = new Fixture();
        File.WriteAllText(fixture.RootPrefab, Screen);
        fixture.Bindings.Set("ShowPanel", "true");
        await fixture.ViewModel.ApplyStartupOptionsAsync(null, fixture.RootPrefab);
        Assert.StartsWith("Loaded", fixture.ViewModel.StatusText);
        await test(fixture);
    });

    private static async Task Edit(Fixture fixture, Action edit)
    {
        var loads = fixture.Loader.Count;
        edit();
        await WaitUntil(() => fixture.Loader.Count > loads && !fixture.ViewModel.IsPreviewStale);
    }

    private static string? IdOf(FrameworkElement? element) =>
        element is null ? null : PreviewElementDebugProperties.GetDebugInfo(element)?.GetAttributeDisplayValue("Id");

    private static void Pick(Fixture fixture, string id, int index = 0) => fixture.ViewModel.PreviewInspector.SelectPreviewTreeNode(
        Flatten(fixture.ViewModel.PreviewInspector.PreviewTree).Where(node => IdOf(node.Element) == id)
            .DistinctBy(node => PreviewElementDebugProperties.GetIdentity(node.Element)).ElementAt(index));

    private static string Listed(Fixture fixture) =>
        string.Join("; ", fixture.ViewModel.BindingNavigator.ElementBindings.Select(row => $"{row.Editor.Key}={row.Usage}"));

    private static EditableBindingViewModel Binding(Fixture fixture, string key) => fixture.ViewModel.MockEditor.Bindings.Single(binding => binding.Key == key);

    [Fact]
    public Task PickingAnElementListsItsBindingsAndThoseThatHideItsParents() => OnScreen(fixture =>
    {
        var navigator = fixture.ViewModel.BindingNavigator;
        Assert.False(navigator.IsElementMode);
        Pick(fixture, "title");
        Assert.Equal("Title=Text; ShowPanel=IsVisible (parent: panel)", Listed(fixture));
        Pick(fixture, "root");
        Assert.True(navigator.IsElementMode);
        Assert.True(navigator.HasNoElementBindings);
        navigator.ShowAllCommand.Execute(null);
        Assert.False(navigator.IsElementMode);
        navigator.ShowElementCommand.Execute(null);
        Assert.Equal("root", navigator.ElementTitle);
        return Task.CompletedTask;
    });

    [Fact]
    public Task FocusingAnEditorSelectsEveryUserAndKeepsTheList() => OnScreen(fixture =>
    {
        var (navigator, inspector) = (fixture.ViewModel.BindingNavigator, fixture.ViewModel.PreviewInspector);
        Pick(fixture, "root");
        navigator.FocusEditor(Binding(fixture, "Title"));
        Assert.Equal(["title", "again"], inspector.HighlightedElements.Select(IdOf));
        Assert.Equal("title", IdOf(inspector.SelectedElement));
        Assert.True(Flatten(inspector.PreviewTree).Single(node => IdOf(node.Element) == "title").IsSelected);
        Assert.Equal("root", navigator.ElementTitle);
        navigator.ShowAllCommand.Execute(null);
        navigator.FocusEditor(Binding(fixture, "Wide"));
        Assert.False(navigator.IsElementMode);
        return Task.CompletedTask;
    });

    [Fact]
    public Task ListEntriesHaveTheirOwnFieldsAndElements() => OnScreen(async fixture =>
    {
        var (navigator, inspector) = (fixture.ViewModel.BindingNavigator, fixture.ViewModel.PreviewInspector);
        var list = Assert.Single(fixture.ViewModel.MockEditor.Mocks);
        Pick(fixture, "cell");
        Assert.Same(list.Items[0].Field("Row"), navigator.ElementBindings[0].Editor);

        await Edit(fixture, () => list.AddItemCommand.Execute(null));
        Assert.Same(list, Assert.Single(fixture.ViewModel.MockEditor.Mocks));
        Pick(fixture, "cell", 1);
        Assert.Same(list.Items[1].Field("Row"), navigator.ElementBindings[0].Editor);
        Assert.Same(list.Items[1].Field("ShowPanel"), navigator.ElementBindings[1].Editor);

        var second = inspector.SelectedElement;
        Pick(fixture, "root");
        navigator.FocusEditor(list.Items[1].Field("Row")!);
        Assert.Same(second, Assert.Single(inspector.HighlightedElements));

        // The panel lies outside the list, so it follows the shared binding of the same name.
        navigator.FocusEditor(Binding(fixture, "ShowPanel"));
        Assert.Equal(["panel"], inspector.HighlightedElements.Select(IdOf));
    });

    [Fact]
    public Task SelectionEditorsAndListSurviveAReload() => OnScreen(async fixture =>
    {
        var (navigator, inspector) = (fixture.ViewModel.BindingNavigator, fixture.ViewModel.PreviewInspector);
        Pick(fixture, "again");
        var rows = navigator.ElementBindings.ToArray();
        var before = inspector.SelectedElement;
        var changes = 0;
        navigator.ElementBindings.CollectionChanged += (_, _) => changes++;
        fixture.ViewModel.MockEditor.Bindings.CollectionChanged += (_, _) => changes++;
        await Edit(fixture, () => rows[0].Editor.Value = "New title");
        Assert.NotSame(before, inspector.SelectedElement);
        Assert.Equal("again", IdOf(inspector.SelectedElement));
        Assert.Equal(rows, navigator.ElementBindings);
        Assert.Equal(0, changes);

        // Hiding the parent removes the element, but its bindings stay at hand to bring it back.
        var panel = rows.Single(row => row.Editor.Key == "ShowPanel").Editor;
        await Edit(fixture, () => panel.IsOn = false);
        Assert.Equal("panel", IdOf(inspector.SelectedElement));
        Assert.Equal(rows, navigator.ElementBindings);
        await Edit(fixture, () => panel.IsOn = true);
        Assert.Equal("again", IdOf(inspector.SelectedElement));
        Assert.False(navigator.HasNote);
    });

    [Fact]
    public Task AHiddenElementIsReportedAndShownWithItsBindings() => OnScreen(async fixture =>
    {
        var (navigator, inspector) = (fixture.ViewModel.BindingNavigator, fixture.ViewModel.PreviewInspector);
        // Neither value is a switch position yet: both are generated defaults.
        Assert.Equal("Not set", Binding(fixture, "ShowOuter").SwitchText);
        navigator.FocusEditor(Binding(fixture, "Deep"));
        Assert.Equal("outer", IdOf(inspector.SelectedElement));
        Assert.Equal(["root"], inspector.HighlightedElements.Select(IdOf));
        Assert.Equal("outer is hidden. Show this sets @ShowOuter to on.", navigator.Note);
        await Edit(fixture, () => navigator.ShowHiddenCommand.Execute(null));
        Assert.Equal("deep", IdOf(inspector.SelectedElement));
        Assert.False(navigator.HasNote);

        var loads = fixture.Loader.Count;
        await Edit(fixture, () => fixture.ViewModel.MockEditor.SetValues([(Binding(fixture, "ShowOuter"), "false"), (Binding(fixture, "HideInner"), "true")]));
        Assert.Equal(loads + 1, fixture.Loader.Count);
        Assert.True(navigator.CanShowHidden);
    });

    [Fact]
    public Task AnElementHiddenByAFixedValueIsLeftAlone() => OnScreen(fixture =>
    {
        var navigator = fixture.ViewModel.BindingNavigator;
        var values = fixture.ViewModel.MockEditor.Bindings.Select(binding => binding.Value).ToArray();
        Pick(fixture, "fixed");
        Assert.Contains("IsVisible of fixed is fixed to 'false'", navigator.Note);
        Assert.False(navigator.CanShowHidden);
        Assert.False(navigator.ShowHiddenCommand.CanExecute(null));
        Assert.Equal(values, fixture.ViewModel.MockEditor.Bindings.Select(binding => binding.Value));
        return Task.CompletedTask;
    });

    [Fact]
    public Task EditorsFitTheirAttributeAndDoNotChangeValuesThatDoNotFit() => OnScreen(fixture =>
    {
        Assert.Equal(1, fixture.Loader.Count);
        Assert.Equal((ValueEditorKind.Switch, ValueEditorKind.Number, ValueEditorKind.Color, ValueEditorKind.Text),
            (Binding(fixture, "ShowOuter").EditorKind, Binding(fixture, "Wide").EditorKind, Binding(fixture, "Tint").EditorKind, Binding(fixture, "Title").EditorKind));
        var wide = new EditableBindingViewModel("Wide", "Wide", [], _ => { }, ValueEditorKind.Number);
        Assert.Equal(("", "@Wide (not set)"), (wide.TypedText, wide.TypedHint));
        wide.TypedText = "";
        Assert.Equal("Wide", wide.Value);
        Assert.Throws<FormatException>(() => wide.TypedText = "wide");
        Assert.False(wide.IsChanged);
        wide.TypedText = "12.5";
        Assert.True(wide.IsChanged);
        wide.ResetCommand.Execute(null);
        Assert.Equal("Wide", wide.Value);
        var tint = new EditableBindingViewModel("Tint", "Tint", [], _ => { }, ValueEditorKind.Color) { TypedText = "#FF000080" };
        Assert.Equal(System.Windows.Media.Color.FromArgb(0x80, 0xFF, 0, 0), Assert.IsType<System.Windows.Media.SolidColorBrush>(tint.Swatch).Color);
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheFullListIsGroupedAndFilteredWithoutListOnlyBindings() => OnScreen(async fixture =>
    {
        var editor = fixture.ViewModel.MockEditor;
        string Shown() => string.Join("; ", editor.BindingsView.Groups!.Cast<System.Windows.Data.CollectionViewGroup>()
            .Select(group => $"{group.Name}: {string.Join(",", group.Items.Cast<EditableBindingViewModel>().Select(item => item.Key))}"));
        Assert.Equal("Visibility: HideInner,ShowOuter,ShowPanel; Text: Deep,Never,Title; Other: Tint,Wide", Shown());
        Assert.Equal(1, editor.ListOnlyCount);
        editor.OnlyChanged = true;
        Assert.Equal("Visibility: ShowPanel", Shown());
        var panel = Binding(fixture, "ShowPanel");
        await Edit(fixture, () => panel.ResetCommand.Execute(null));
        Assert.Equal("Visibility: ShowPanel", Shown());
        editor.OnlyChanged = false;
        editor.OnlyChanged = true;
        Assert.Empty(editor.BindingsView.Groups!);
    });
}
