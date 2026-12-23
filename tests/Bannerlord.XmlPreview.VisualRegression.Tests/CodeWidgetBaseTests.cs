using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Behaviors.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Services;
using Bannerlord.XmlPreview.VisualRegression.Cli;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>Mod widget classes render as their standard base type, found from generated assemblies that are never loaded.</summary>
public sealed class CodeWidgetBaseTests(CodeWidgetBaseTests.Game game) : IClassFixture<CodeWidgetBaseTests.Game>
{
    private const string Panel = "Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"100\" SuggestedHeight=\"100";

    [Theory]
    [InlineData("ModScrollablePanel", "ScrollablePanel")]
    [InlineData("ModListPanel", "ListPanel")]
    [InlineData("ModBrushListPanel", "BrushListPanel")]
    [InlineData("ModGrid", "GridWidget")]
    [InlineData("ModButton", "ButtonWidget")]
    [InlineData("ModText", "TextWidget")]
    [InlineData("ModRichText", "RichTextWidget")]
    [InlineData("ModInput", "EditableTextWidget")]
    [InlineData("ModScrollbar", "ScrollbarWidget")]
    [InlineData("ModToggle", "ButtonWidget")] // through a more derived game type
    [InlineData("ModDerived", "ScrollablePanel")] // through another class of the same mod
    [InlineData("OtherDerived", "ScrollablePanel")] // through a class of another module
    [InlineData("SharedPanel", "ScrollablePanel")] // two modules agree
    [InlineData("ModPlain", null)]
    [InlineData("ModBrush", null)]
    [InlineData("ModImage", null)]
    public void FindsTheNearestRenderableBase(string name, string? expected)
    {
        Assert.True(game.Resolver().TryResolve(name, out var result));
        Assert.Equal(expected, result.RenderBase);
        Assert.Equal("Widget", result.BaseTypes[^1]);
    }

    [Theory]
    [InlineData("ModService")] // not a widget
    [InlineData("ModOrphan")] // its base assembly is not installed
    [InlineData("Conflicting")] // two modules disagree
    [InlineData("ScrollablePanel")] // a game type
    [InlineData("Missing")]
    public void LeavesOtherNamesUnresolved(string name) => Assert.False(game.Resolver().TryResolve(name, out _));

    [Fact]
    public void ANameEndingInAStandardTypeDoesNotHideAPlainWidget()
    {
        var factory = new BannerlordWidgetNodeFactory(game.Reflection(), game.Resolver());
        var attributes = new Dictionary<string, string>();
        Assert.IsType<FallbackNode>(factory.CreateNode("PlainGridWidget", attributes, []));
        Assert.IsType<GridWidgetNode>(factory.CreateNode("UnknownGridWidget", attributes, []));
    }

    [Fact]
    public async Task AScrollablePanelSubclassLaysOutLikeScrollablePanel()
    {
        var standard = await Capture(ScrollPrefab("ScrollablePanel"));
        var custom = await Capture(ScrollPrefab("ModScrollablePanel"));
        Assert.Equal(RenderCompletionStatus.Complete, standard.CompletionStatus);
        Assert.Equal(RenderCompletionStatus.Partial, custom.CompletionStatus);
        Assert.Equal(Bounds(standard), Bounds(custom));
        Assert.DoesNotContain(custom.Diagnostics, d => d.Message.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
        Assert.Single(custom.Diagnostics, d => d.Message.Contains("Code Widget 'ModScrollablePanel' is rendered as its standard base type 'ScrollablePanel'"));
        AssertNoModAssemblyIsLoaded();
    }

    [Fact]
    public async Task ASubclassThatConnectsItsPanelsInCodeStillRenders()
    {
        var result = await Capture($"""<ModScrollablePanel WidthSizePolicy="{Panel}"/>""");
        Assert.Equal(RenderCompletionStatus.Partial, result.CompletionStatus);
    }

    [Theory]
    [InlineData("ModPlain")]
    [InlineData("ModOrphan")]
    [InlineData("Conflicting")]
    public async Task AClassWithoutAUsableBaseKeepsItsPlaceholder(string name)
    {
        var result = await Capture($"""<{name} WidthSizePolicy="{Panel}"/>""");
        Assert.Equal(RenderCompletionStatus.Partial, result.CompletionStatus);
        Assert.Contains(result.Diagnostics, d => d.Message.EndsWith("Unknown widget rendered as a visible placeholder."));
        Assert.DoesNotContain(result.Diagnostics, d => d.Message.Contains("standard base type"));
        AssertNoModAssemblyIsLoaded();
    }

    [Fact]
    public async Task AnOverlayModuleSuppliesItsOwnBaseTypes()
    {
        Assert.False(game.Resolver().TryResolve("OverlayPanel", out _));
        var result = await Capture($"""<OverlayPanel WidthSizePolicy="{Panel}"/>""", game.Overlay);
        Assert.Contains(result.Diagnostics, d => d.Message.Contains("Code Widget 'OverlayPanel' is rendered as its standard base type 'ListPanel'"));
        AssertNoModAssemblyIsLoaded();
    }

    [Theory]
    [InlineData("Window")]
    [InlineData("ItemTemplate")]
    [InlineData("ListPanel")]
    [InlineData("ScrollablePanel")]
    public void BuiltInNamesNeverReadModAssemblies(string name)
    {
        var attributes = new Dictionary<string, string>();
        var node = new BannerlordWidgetNodeFactory(game.Reflection(), new Unexpected()).CreateNode(name, attributes, []);
        Assert.NotEmpty(new BannerlordBehaviorRuleProvider(null, new Unexpected()).Describe(node).Capabilities);
    }

    [Fact]
    public void AnUnchangedAssemblyIsReadOnceAndAChangedOneAgain()
    {
        using var own = new Game();
        var installation = new BannerlordInstallationIndex();
        var resolver = new CodeWidgetBaseResolver(new Settings(own.Install), installation);
        var file = new FileInfo(Path.Combine(own.Install, "Modules", "Other", "bin", "Win64_Shipping_Client", "CodeWidgetTest.Other.dll"));
        var written = file.LastWriteTimeUtc;
        Assert.True(resolver.TryResolve("OtherDerived", out _));

        // Unreadable content behind an unchanged time and length shows whether the file is read again.
        File.WriteAllBytes(file.FullName, new byte[file.Length]);
        File.SetLastWriteTimeUtc(file.FullName, written);
        installation.Invalidate();
        Assert.True(resolver.TryResolve("OtherDerived", out _));

        File.SetLastWriteTimeUtc(file.FullName, written.AddSeconds(2));
        installation.Invalidate();
        Assert.False(resolver.TryResolve("OtherDerived", out _));
    }

    private sealed class Unexpected : ICodeWidgetBaseResolver
    {
        public bool TryResolve(string widgetName, out CodeWidgetBase result) => throw new InvalidOperationException($"'{widgetName}' was looked up in mod assemblies.");
    }

    private static string ScrollPrefab(string type) => $"""
        <{type} WidthSizePolicy="{Panel}" ClipRect="Clip" InnerPanel="Clip\Inner" VerticalScrollbar="..\Bar" HorizontalScrollbar="..\Bar"><Children>
          <Widget Id="Clip" WidthSizePolicy="StretchToParent" HeightSizePolicy="StretchToParent" ClipContents="true"><Children>
            <ListPanel Id="Inner" WidthSizePolicy="StretchToParent" HeightSizePolicy="CoverChildren" StackLayout.LayoutMethod="VerticalBottomToTop"><Children>
              <Widget Id="First" WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="80"/>
              <Widget Id="Second" WidthSizePolicy="StretchToParent" HeightSizePolicy="Fixed" SuggestedHeight="80"/>
            </Children></ListPanel></Children></Widget></Children></{type}>
        <ScrollbarWidget Id="Bar" WidthSizePolicy="Fixed" HeightSizePolicy="StretchToParent" SuggestedWidth="10"/>
        """;

    private static IEnumerable<(double, double, double, double)> Bounds(CapturedPreview capture) =>
        capture.Layout.KeyBounds.Select(b => (b.X, b.Y, b.Width, b.Height)).Order(); // the order follows IDs, which contain the class name

    private async Task<CapturedPreview> Capture(string content, params string[] modules)
    {
        var file = Path.Combine(game.Root, Guid.NewGuid().ToString("N") + ".xml");
        await File.WriteAllTextAsync(file, $"""
            <Prefab><Window><Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="200" SuggestedHeight="200"><Children>
            {content}
            </Children></Widget></Window></Prefab>
            """, TestContext.Current.CancellationToken);
        var custom = content.Contains("Id=\"Clip\"") ? content[(content.IndexOf('<') + 1)..content.IndexOf(' ')] : null;
        var panel = $"Window > Widget > {custom}";
        var scenario = new PreviewScenario
        {
            Id = "code-widget", PrefabIdentity = "modules/mod/gui/prefabs/screen.xml", AssetModule = "Mod",
            CaptureProfile = new("code-widget", 200, 200), Scene = "s", DataState = "d",
            KeyBoundsSelectors = custom is null ? ["Window"] : ["Window", panel, $"{panel} > Widget[Id=Clip]",
                $"{panel} > Widget[Id=Clip] > ListPanel[Id=Inner]", $"{panel} > Widget[Id=Clip] > ListPanel[Id=Inner] > Widget[Id=Second]"]
        };
        using var capture = new BannerlordPreviewCapture(game.Install, modules: modules, prefabFile: file);
        return await capture.CaptureAsync(scenario, VisualRegressionMode.StructureOnly, TestContext.Current.CancellationToken);
    }

    private static void AssertNoModAssemblyIsLoaded() => Assert.DoesNotContain(
        AssemblyLoadContext.All.SelectMany(context => context.Assemblies), a => a.GetName().Name!.StartsWith("CodeWidgetTest.", StringComparison.Ordinal));

    /// <summary>A minimal installation: the Gauntlet types the preview looks for, and modules with widget classes.</summary>
    public sealed class Game : IDisposable
    {
        private readonly Dictionary<string, Type> _types = new() { ["object"] = typeof(object) };
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "code-widget-" + Guid.NewGuid().ToString("N"));
        public string Install => Path.Combine(Root, "game");
        public string Overlay => Path.Combine(Root, "repo", "_Module");

        public Game()
        {
            const string b = "TaleWorlds.GauntletUI.BaseTypes.";
            Assembly(Path.Combine(Install, "bin", "Win64_Shipping_Client"), "TaleWorlds.GauntletUI",
                (b + "Widget", "object"), (b + "BrushWidget", "Widget"), (b + "ImageWidget", "BrushWidget"), (b + "Container", "Widget"),
                (b + "ListPanel", "Container"), ("TaleWorlds.GauntletUI.BrushListPanel", "ListPanel"), (b + "GridWidget", "Container"),
                (b + "ScrollablePanel", "Widget"), (b + "ButtonWidget", "ImageWidget"), (b + "TextWidget", "ImageWidget"),
                (b + "RichTextWidget", "ImageWidget"), (b + "EditableTextWidget", "BrushWidget"), (b + "ScrollbarWidget", "ImageWidget"),
                (b + "ToggleButtonWidget", "ButtonWidget"));
            Module("Native", null);
            Module("Mod", "CodeWidgetTest.Mod", ("Mod.ModScrollablePanel", "ScrollablePanel"), ("Mod.ModListPanel", "ListPanel"),
                ("Mod.ModBrushListPanel", "BrushListPanel"), ("Mod.ModGrid", "GridWidget"), ("Mod.ModButton", "ButtonWidget"),
                ("Mod.ModText", "TextWidget"), ("Mod.ModRichText", "RichTextWidget"), ("Mod.ModInput", "EditableTextWidget"),
                ("Mod.ModScrollbar", "ScrollbarWidget"), ("Mod.ModToggle", "ToggleButtonWidget"), ("Mod.ModDerived", "ModScrollablePanel"),
                ("Mod.ModPlain", "Widget"), ("Mod.ModBrush", "BrushWidget"), ("Mod.ModImage", "ImageWidget"), ("Mod.PlainGridWidget", "Widget"),
                ("Mod.ModService", "object"), ("Mod.SharedPanel", "ScrollablePanel"), ("Mod.Conflicting", "ScrollablePanel"));
            Module("Other", "CodeWidgetTest.Other", ("Other.OtherDerived", "ModScrollablePanel"), ("Other.SharedPanel", "ScrollablePanel"),
                ("Other.Conflicting", "Widget"));
            Module("Orphan", "CodeWidgetTest.Absent", ("Absent.AbsentPanel", "ScrollablePanel"));
            Module("Orphan", "CodeWidgetTest.Orphan", ("Orphan.ModOrphan", "AbsentPanel"));
            var bin = Path.Combine(Install, "Modules", "Orphan", "bin", "Win64_Shipping_Client");
            File.Delete(Path.Combine(bin, "CodeWidgetTest.Absent.dll"));
            File.WriteAllText(Path.Combine(bin, "Damaged.dll"), "MZ not an assembly");
            WriteModule(Overlay, "Developed", "CodeWidgetTest.Overlay", ("Developed.OverlayPanel", "ListPanel"));
        }

        public ICodeWidgetBaseResolver Resolver() => new CodeWidgetBaseResolver(new Settings(Install), new BannerlordInstallationIndex());
        public IBannerlordWidgetReflectionService Reflection() => new BannerlordWidgetReflectionService(new Settings(Install), new BannerlordInstallationIndex());

        private void Module(string id, string? assembly, params (string Name, string Base)[] types) =>
            WriteModule(Path.Combine(Install, "Modules", id), id, assembly, types);

        private void WriteModule(string directory, string id, string? assembly, params (string Name, string Base)[] types)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "SubModule.xml"), $"""<Module><Id value="{id}"/><Version value="v1.0.0"/><DependedModules/></Module>""");
            if (assembly is not null) Assembly(Path.Combine(directory, "bin", "Win64_Shipping_Client"), assembly, types);
        }

        private void Assembly(string directory, string name, params (string Name, string Base)[] types)
        {
            Directory.CreateDirectory(directory);
            var assembly = new PersistedAssemblyBuilder(new AssemblyName(name) { Version = new(1, 0, 0, 0) }, typeof(object).Assembly);
            var module = assembly.DefineDynamicModule(name);
            foreach (var (fullName, parent) in types)
            {
                var type = module.DefineType(fullName, TypeAttributes.Public | TypeAttributes.Class, _types[parent]);
                type.DefineDefaultConstructor(MethodAttributes.Public);
                type.CreateType();
                _types[type.Name] = type;
            }
            assembly.Save(Path.Combine(directory, name + ".dll"));
        }

        public void Dispose()
        {
            // The game assembly is mapped until its collectible load context is released.
            for (var attempt = 0; attempt < 10; attempt++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                try { Directory.Delete(Root, true); return; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private sealed class Settings(string root) : IAppSettingsService
    {
        public string BannerlordInstallRoot => root;
        public bool TrySetBannerlordInstallRoot(string path, out string normalizedPath, out string errorMessage) => throw new NotSupportedException();
    }
}
