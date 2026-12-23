using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Bannerlord.XmlPreview.Infrastructure;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;
using Bannerlord.XmlPreview.ViewModels.Mocks;

namespace Bannerlord.XmlPreview.ViewModels;

/// <summary>An editor in the list of one element.</summary>
/// <param name="Usage">The attributes that the value feeds, such as <c>ImagePath</c> or <c>IsVisible (parent: Panel)</c>.</param>
public sealed record ElementBindingViewModel(EditableValueViewModel Editor, string Usage);

/// <summary>
/// Connects the preview with the binding editors: picking an element lists the values that affect it, and focusing an
/// editor selects the elements that use it.
/// </summary>
public sealed class BindingNavigatorViewModel : ViewModelBase
{
    private readonly MockEditorViewModel _editor;
    private readonly PreviewInspectorViewModel _inspector;
    private readonly RelayCommand _showAllCommand;
    private readonly RelayCommand _showElementCommand;
    private readonly RelayCommand _showHiddenCommand;
    private BindingUsageIndex _usages = BindingUsageIndex.Empty;
    private string? _sourcePath;

    // What the selection stands for. The element itself is replaced by every reload, or missing while a parent is hidden.
    private EditableValueViewModel? _focused;
    private PreviewElementIdentity? _selected;
    private PreviewElementIdentity? _listed;

    private bool _scrollAfterReload;
    private string _elementTitle = string.Empty;
    private string _note = string.Empty;
    private IReadOnlyList<(EditableValueViewModel Editor, string Value)> _showChanges = [];

    public BindingNavigatorViewModel(MockEditorViewModel editor, PreviewInspectorViewModel inspector)
    {
        _editor = editor;
        _inspector = inspector;
        _inspector.ElementPicked += (_, element) => PickElement(element);
        _showAllCommand = new RelayCommand(() => List(null));
        _showElementCommand = new RelayCommand(() => List(_selected), () => _selected is not null);
        _showHiddenCommand = new RelayCommand(ShowHidden, () => CanShowHidden);
    }

    public ObservableCollection<ElementBindingViewModel> ElementBindings { get; } = [];

    /// <summary>True while only the bindings of one element are listed.</summary>
    public bool IsElementMode => _listed is not null;

    public bool CanListElement => !IsElementMode && _selected is not null;

    public bool HasNoElementBindings => IsElementMode && ElementBindings.Count == 0;

    public string ElementTitle { get => _elementTitle; private set => SetProperty(ref _elementTitle, value); }

    /// <summary>Says that the selection is hidden and what would show it. Empty when it is visible.</summary>
    public string Note { get => _note; private set { if (SetProperty(ref _note, value)) OnPropertyChanged(nameof(HasNote)); } }

    public bool HasNote => Note.Length > 0;

    public bool CanShowHidden => _showChanges.Count > 0;

    public ICommand ShowAllCommand => _showAllCommand;

    public ICommand ShowElementCommand => _showElementCommand;

    public ICommand ShowHiddenCommand => _showHiddenCommand;

    /// <summary>Selects the elements that use an editor's value. The listed bindings stay as they are.</summary>
    public void FocusEditor(EditableValueViewModel editor) => SelectUsers(editor, scrollIntoView: true);

    /// <summary>Restores the selection after a reload, or drops it when another prefab was opened.</summary>
    public void Refresh(string sourcePath, BindingUsageIndex usages)
    {
        _usages = usages;
        var scroll = _scrollAfterReload;
        _scrollAfterReload = false;
        if (!string.Equals(_sourcePath, sourcePath, StringComparison.OrdinalIgnoreCase))
        {
            _sourcePath = sourcePath;
            (_focused, _selected) = (null, null);
            List(null);
        }
        if (_focused is not null && _editor.Contains(_focused)) SelectUsers(_focused, scroll);
        else
        {
            _focused = null;
            if (_selected is not null && FindRendered(_selected) is { } element)
            {
                _inspector.Select(element, scrollIntoView: scroll);
                if (IdentityOf(element) is { } found && found.ExpandedPath == _selected.ExpandedPath) _selected = found;
            }
            else _selected = null;
            UpdateNote();
        }
        // An element that lost its rows or its widget is gone for good; one below a hidden parent is still listed.
        if (_listed is not null && _usages.Widget(_listed.ExpandedPath) is null) _listed = null;
        else if (_listed is { Rows.Count: 0 } && _selected?.ExpandedPath == _listed.ExpandedPath) _listed = _selected;
        List(_listed);
    }

    private void ShowHidden()
    {
        _scrollAfterReload = true;
        _editor.SetValues(_showChanges);
    }

    private void PickElement(FrameworkElement element)
    {
        _focused = null;
        _selected = IdentityOf(element);
        List(_selected);
        UpdateNote();
    }

    private void SelectUsers(EditableValueViewModel editor, bool scrollIntoView)
    {
        _focused = editor;
        var users = new HashSet<string>(_usages.Of(editor.Key).Select(usage => usage.Widget.Path), StringComparer.Ordinal);
        var elements = Distinct(_inspector.Elements.Where(element => IdentityOf(element) is { } identity && users.Contains(identity.ExpandedPath) &&
            _usages.Widget(identity.ExpandedPath) is { } widget && ReferenceEquals(_editor.FindEditor(editor.Key, widget, identity.Rows), editor)));
        var visible = elements.Where(element => !PreviewInspectorViewModel.IsHidden(element)).ToArray();
        var target = visible.FirstOrDefault() ?? elements.FirstOrDefault() ?? NearestRenderedUser(editor);
        if (target is null)
        {
            _inspector.ClearSelection();
            _selected = null;
            _showChanges = [];
            Note = $"No element in the preview uses {editor.DisplayKey}.";
            NotifySelection();
            return;
        }
        _inspector.Select(target, visible, scrollIntoView);
        _selected = IdentityOf(target);
        UpdateNote();
    }

    /// <summary>Widgets below a hidden parent are not rendered, so the hidden parent stands in for them.</summary>
    private FrameworkElement? NearestRenderedUser(EditableValueViewModel editor)
    {
        var row = _editor.RowOf(editor);
        foreach (var usage in _usages.Of(editor.Key))
        {
            if (row is { } entry && !usage.Widget.Lists.Contains(entry.ListPath)) continue;
            if (row is null && usage.Widget.Lists.Count > 0 && _editor.FindEditor(editor.Key, usage.Widget, []) != editor) continue;
            for (var widget = usage.Widget.Parent; widget is not null; widget = widget.Parent)
                if (_inspector.Elements.FirstOrDefault(element => IdentityOf(element) is { } identity && identity.ExpandedPath == widget.Path &&
                        (row is not { } wanted || !widget.Lists.Contains(wanted.ListPath) || identity.Rows.Count == 0 || identity.Rows.Contains(wanted))) is { } found)
                {
                    // A visible parent means that nothing was generated for the value, such as an empty list.
                    if (PreviewInspectorViewModel.IsHidden(found)) return found;
                    break;
                }
        }
        return null;
    }

    private FrameworkElement? FindRendered(PreviewElementIdentity identity)
    {
        var elements = _inspector.Elements.ToArray();
        if (elements.FirstOrDefault(element => identity.Equals(IdentityOf(element))) is { } exact) return exact;
        if (_usages.Widget(identity.ExpandedPath) is not { } widget) return null;
        // The first edit of a list turns its template into rows.
        if (identity.Rows.Count == 0 && elements.FirstOrDefault(element => IdentityOf(element)?.ExpandedPath == identity.ExpandedPath) is { } row) return row;
        for (var parent = widget.Parent; parent is not null; parent = parent.Parent)
            if (elements.FirstOrDefault(element => IdentityOf(element) is { } candidate && candidate.ExpandedPath == parent.Path &&
                    candidate.Rows.SequenceEqual(identity.Rows.Take(candidate.Rows.Count))) is { } found)
                return PreviewInspectorViewModel.IsHidden(found) ? found : null;
        return null;
    }

    private void List(PreviewElementIdentity? identity)
    {
        _listed = identity;
        var bindings = identity is null ? [] : BindingsOf(identity);
        // Replacing equal rows would take the keyboard focus out of the editor in use.
        if (!ElementBindings.SequenceEqual(bindings))
        {
            ElementBindings.Clear();
            foreach (var binding in bindings) ElementBindings.Add(binding);
        }
        if (identity is not null) ElementTitle = _usages.Widget(identity.ExpandedPath)?.Label ?? identity.ExpandedPath;
        OnPropertyChanged(nameof(IsElementMode));
        OnPropertyChanged(nameof(HasNoElementBindings));
        NotifySelection();
    }

    private List<ElementBindingViewModel> BindingsOf(PreviewElementIdentity identity)
    {
        var usages = new List<(EditableValueViewModel Editor, string Usage)>();
        var start = _usages.Widget(identity.ExpandedPath);
        for (var widget = start; widget is not null; widget = widget.Parent)
            foreach (var usage in widget.Usages.Where(usage => widget == start || usage.ControlsVisibility))
                if (_editor.FindEditor(usage.Key, widget, identity.Rows) is { } editor)
                    usages.Add((editor, widget == start ? usage.Attribute : $"{usage.Attribute} (parent: {widget.Label})"));
        return usages.GroupBy(usage => usage.Editor)
            .Select(group => new ElementBindingViewModel(group.Key, string.Join(", ", group.Select(usage => usage.Usage).Distinct()))).ToList();
    }

    private void UpdateNote()
    {
        _showChanges = [];
        if (_inspector.SelectedElement is { } element && PreviewInspectorViewModel.IsHidden(element))
        {
            var label = LabelOf(element);
            var obstacle = PlanShowing(element, out _showChanges);
            Note = obstacle is not null
                ? $"{label} is hidden. It cannot be shown with bindings alone, because {obstacle}."
                : $"{label} is hidden. Show this sets {string.Join(" and ", _showChanges.Select(change => $"{change.Editor.DisplayKey} to {(change.Value == "true" ? "on" : "off")}"))}.";
        }
        else Note = string.Empty;
        NotifySelection();
    }

    /// <summary>Collects the values that hide an element and its parents. Returns what else hides them, if anything does.</summary>
    private string? PlanShowing(FrameworkElement element, out IReadOnlyList<(EditableValueViewModel Editor, string Value)> changes)
    {
        changes = [];
        var required = new Dictionary<EditableValueViewModel, bool>();
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is not FrameworkElement ancestor) continue;
            if (IdentityOf(ancestor) is not { } identity || PreviewElementDebugProperties.GetVisibilityInputs(ancestor) is not { } inputs)
            {
                if (ancestor.Visibility != Visibility.Visible) return "the widget that contains it hides it";
                continue;
            }
            var label = LabelOf(ancestor);
            var explained = false;
            foreach (var (attribute, raw, wanted) in new[] { ("IsVisible", inputs.IsVisible, true), ("IsHidden", inputs.IsHidden, false) })
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var bound = raw.Length > 1 && raw[0] == '@';
                var editor = bound && _usages.Widget(identity.ExpandedPath) is { } widget ? _editor.FindEditor(raw[1..], widget, identity.Rows) : null;
                if (editor is null)
                {
                    if ((EditableValueViewModel.ParseSwitch(raw) ?? false) != wanted) return $"{attribute} of {label} is fixed to '{raw}' here";
                    continue;
                }
                if (required.TryGetValue(editor, out var other) && other != wanted) return $"{editor.DisplayKey} would have to be on and off at once";
                required[editor] = wanted;
                explained |= (EditableValueViewModel.ParseSwitch(editor.Value) ?? false) != wanted;
            }
            var ownVisible = PreviewElementDebugProperties.GetDeferredHiddenSubtree(ancestor)?.IsLocallyVisible ?? ancestor.Visibility == Visibility.Visible;
            if (!ownVisible && !explained) return $"the behavior of {label} hides it";
        }
        changes = required.Where(pair => (EditableValueViewModel.ParseSwitch(pair.Key.Value) ?? false) != pair.Value)
            .Select(pair => (pair.Key, pair.Value ? "true" : "false")).ToArray();
        return changes.Count == 0 ? "no binding controls its visibility" : null;
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(CanListElement));
        OnPropertyChanged(nameof(CanShowHidden));
        _showElementCommand.RaiseCanExecuteChanged();
        _showHiddenCommand.RaiseCanExecuteChanged();
    }

    private string LabelOf(FrameworkElement element) =>
        IdentityOf(element) is { } identity && _usages.Widget(identity.ExpandedPath) is { } widget ? widget.Label
            : PreviewElementDebugProperties.GetDebugInfo(element)?.NodeName ?? "The element";

    private static PreviewElementIdentity? IdentityOf(FrameworkElement element) => PreviewElementDebugProperties.GetIdentity(element);

    /// <summary>Some widgets consist of nested elements with one identity. The outermost one stands for the widget.</summary>
    private static List<FrameworkElement> Distinct(IEnumerable<FrameworkElement> elements) => elements.DistinctBy(IdentityOf).ToList();
}
