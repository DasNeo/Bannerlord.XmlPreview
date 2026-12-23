using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Services;

namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public sealed class MockEditorViewModel : ViewModelBase
{
    private readonly Dictionary<EditableListMockViewModel, TemplateMockDefinition> _definitions = [];
    private readonly Bannerlord.XmlPreview.Preview.Bannerlord.PreviewBindingStore _bindings;
    private readonly ITemplateMockService _templateMockService;
    private string _bindingsFilter = string.Empty;
    private string? _currentSourcePath;
    private bool _isPopulating;
    private bool _isBatching;
    private bool _onlyChanged;
    private int _listOnlyCount;
    private BindingUsageIndex _usages = BindingUsageIndex.Empty;

    public MockEditorViewModel(ITemplateMockService templateMockService, Bannerlord.XmlPreview.Preview.Bannerlord.PreviewBindingStore bindings)
    {
        _templateMockService = templateMockService;
        _bindings = bindings;
        BindingsView = CollectionViewSource.GetDefaultView(Bindings);
        BindingsView.Filter = FilterBinding;
        BindingsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(EditableBindingViewModel.Group)));
        BindingsView.SortDescriptions.Add(new(nameof(EditableBindingViewModel.Group), ListSortDirection.Ascending));
        BindingsView.SortDescriptions.Add(new(nameof(EditableBindingViewModel.Key), ListSortDirection.Ascending));
    }

    public ObservableCollection<EditableBindingViewModel> Bindings { get; } = [];

    public ICollectionView BindingsView { get; }

    public ObservableCollection<EditableListMockViewModel> Mocks { get; } = [];

    public string BindingsFilter
    {
        get => _bindingsFilter;
        set
        {
            if (!SetProperty(ref _bindingsFilter, value)) return;
            BindingsView.Refresh();
        }
    }

    /// <summary>Lists only changed bindings. A binding stays listed while it is edited, until a filter changes.</summary>
    public bool OnlyChanged
    {
        get => _onlyChanged;
        set
        {
            if (SetProperty(ref _onlyChanged, value)) BindingsView.Refresh();
        }
    }

    /// <summary>How many bindings are left out of the list because only list entries use them.</summary>
    public int ListOnlyCount { get => _listOnlyCount; private set => SetProperty(ref _listOnlyCount, value); }

    public event EventHandler? Changed;

    public void Load(PrefabDocument document, Bannerlord.XmlPreview.VisualRegression.PreviewScenario? scenario = null,
        ImageBindingChoices? images = null, BindingUsageIndex? usages = null)
    {
        images ??= ImageBindingChoices.None;
        _usages = usages ?? BindingUsageIndex.Empty;
        if (!string.Equals(_currentSourcePath, document.SourcePath, StringComparison.OrdinalIgnoreCase)) Clear();
        _isPopulating = true;
        try
        {
            _currentSourcePath = document.SourcePath;
            PopulateListMocks(document, scenario, images);
            PopulateBindings(document, images);
        }
        finally
        {
            _isPopulating = false;
        }
    }

    /// <summary>Call before rendering a document without a scenario; a scenario supplies its own lists.</summary>
    public void RestoreEditedLists(PrefabDocument document) => _templateMockService.RestoreEditedItems(document);

    public void Clear()
    {
        _isPopulating = true;
        try
        {
            _currentSourcePath = null;
            Bindings.Clear();
            Mocks.Clear();
            _definitions.Clear();
        }
        finally
        {
            _isPopulating = false;
        }
    }

    private void PopulateBindings(PrefabDocument document, ImageBindingChoices images)
    {
        var keys = document.BindingKeys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase).ToArray();
        for (var index = Bindings.Count - 1; index >= 0; index--)
            if (!document.BindingKeys.Contains(Bindings[index].Key)) Bindings.RemoveAt(index);
        var existing = Bindings.ToDictionary(binding => binding.Key, StringComparer.OrdinalIgnoreCase);
        var regroup = false;
        foreach (var key in keys)
        {
            var value = _bindings.Resolve(key);
            _bindings.Set(key, value);
            var all = _usages.Of(key).ToArray();
            var shared = all.Where(usage => !IsListField(usage)).ToArray();
            var kind = KindOf(shared);
            var isNew = !existing.TryGetValue(key, out var binding);
            if (isNew) binding = new EditableBindingViewModel(key, value, images.For(key), OnBindingValueChanged, kind);
            else binding!.Update(value, images.For(key), kind);
            var group = GroupOf(binding!, shared);
            var listOnly = all.Length > 0 && shared.Length == 0;
            regroup |= !isNew && (binding!.Group != group || binding.IsListOnly != listOnly);
            (binding!.Group, binding.IsListOnly, binding.UsageText) = (group, listOnly, Describe(shared));
            if (isNew) Bindings.Add(binding);
        }
        // Refreshing recreates every editor, so it must not happen on an ordinary reload.
        if (regroup) BindingsView.Refresh();
        ListOnlyCount = Bindings.Count(binding => binding.IsListOnly);
    }

    private bool IsListField(BindingUsage usage) => InnermostList(usage) is not null;

    private EditableListMockViewModel? InnermostList(BindingUsage usage) => usage.Widget.Lists.Reverse()
        .Select(path => Mocks.FirstOrDefault(mock => mock.ListPath == path)).FirstOrDefault(mock => mock is not null);

    private static ValueEditorKind KindOf(IEnumerable<BindingUsage> usages)
    {
        var kinds = usages.Select(usage => usage.Kind switch
        {
            ResolvedWidgetPropertyValueKind.Boolean => ValueEditorKind.Switch,
            ResolvedWidgetPropertyValueKind.Integer or ResolvedWidgetPropertyValueKind.Float => ValueEditorKind.Number,
            ResolvedWidgetPropertyValueKind.Color => ValueEditorKind.Color,
            _ => ValueEditorKind.Text
        }).Distinct().ToArray();
        return kinds.Length == 1 ? kinds[0] : ValueEditorKind.Text;
    }

    private static BindingGroup GroupOf(EditableBindingViewModel binding, IReadOnlyList<BindingUsage> usages)
    {
        if (binding.CanPickImage || usages.Any(usage => usage.Kind == ResolvedWidgetPropertyValueKind.Sprite)) return BindingGroup.Images;
        if (usages.Any(usage => usage.ControlsVisibility)) return BindingGroup.Visibility;
        return usages.Any(usage => usage.Kind == ResolvedWidgetPropertyValueKind.String ||
                                   usage.Attribute.EndsWith("Text", StringComparison.OrdinalIgnoreCase)) ? BindingGroup.Text : BindingGroup.Other;
    }

    private static string Describe(IReadOnlyList<BindingUsage> usages)
    {
        const int shown = 5;
        var lines = usages.Take(shown).Select(usage => $"{usage.Attribute} of {usage.Widget.Label}").ToList();
        if (usages.Count > shown) lines.Add($"and {usages.Count - shown} more");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Finds the editor whose value a widget uses for a binding: the field of the list entry that generated the widget,
    /// otherwise the shared binding.
    /// </summary>
    public EditableValueViewModel? FindEditor(string key, BindingWidget widget, IReadOnlyList<PreviewRow> rows)
    {
        // A parent outside the list uses the shared binding, even when the entry has a field of the same name.
        rows = rows.Where(row => widget.Lists.Contains(row.ListPath)).ToArray();
        foreach (var row in rows.Reverse())
            if (Mocks.FirstOrDefault(mock => mock.ListPath == row.ListPath)?.Items.FirstOrDefault(item => item.RowKey == row.Key)?.Field(key) is { } field)
                return field;
        // A list that nobody edited yet is drawn once without rows. Its first entry holds the values to edit.
        if (rows.Count == 0)
            foreach (var path in widget.Lists.Reverse())
                if (Mocks.FirstOrDefault(mock => mock.ListPath == path)?.Items.FirstOrDefault()?.Field(key) is { } field)
                    return field;
        return Bindings.FirstOrDefault(binding => binding.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The list and entry that a field belongs to, or null for a shared binding or a removed entry.</summary>
    public PreviewRow? RowOf(EditableValueViewModel editor)
    {
        foreach (var mock in Mocks)
            foreach (var item in mock.Items)
                if (item.Fields.Contains(editor)) return new(mock.ListPath, item.RowKey);
        return null;
    }

    public bool Contains(EditableValueViewModel editor) => editor is EditableBindingViewModel binding ? Bindings.Contains(binding) : RowOf(editor) is not null;

    /// <summary>Sets several values and reloads once.</summary>
    public void SetValues(IEnumerable<(EditableValueViewModel Editor, string Value)> values)
    {
        var changed = false;
        _isBatching = true;
        try
        {
            foreach (var (editor, value) in values)
            {
                changed |= editor.Value != value;
                editor.Value = value;
            }
        }
        finally { _isBatching = false; }
        if (changed) RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_isBatching) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void PopulateListMocks(PrefabDocument document, Bannerlord.XmlPreview.VisualRegression.PreviewScenario? scenario, ImageBindingChoices images)
    {
        _definitions.Clear();
        var position = 0;

        foreach (var definition in _templateMockService.Discover(document))
        {
            var items = _templateMockService.PrepareItems(document.SourcePath, definition);
            var path = definition.Node.Attributes.GetValueOrDefault(PrefabVisualTreeHelper.DebugWidgetPathAttributeName, definition.Node.Name);
            if (scenario is not null)
                items = scenario.Lists.TryGetValue(path, out var rows) ? rows.Cast<IReadOnlyDictionary<string, string>>().ToArray() : [];
            items = items.Select((row, index) =>
            {
                var copy = new Dictionary<string, string>(row, StringComparer.OrdinalIgnoreCase);
                copy.TryAdd("__key", index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return (IReadOnlyDictionary<string, string>)copy;
            }).ToArray();
            BindingUsage[] FieldUsages(string key) => _usages.Of(key).Where(usage => usage.Widget.Lists.Contains(path)).ToArray();
            var options = new ListFieldOptions(_bindings.Resolve, images.For, key => KindOf(FieldUsages(key)), key => Describe(FieldUsages(key)));
            var mock = position < Mocks.Count ? Mocks[position] : null;
            if (mock is null || !mock.TryUpdate(definition.TargetKey, definition.DisplayName, definition.Description, definition.Node,
                    definition.FieldKeys, items, options))
            {
                while (Mocks.Count > position) Mocks.RemoveAt(position);
                mock = new EditableListMockViewModel(
                    definition.TargetKey,
                    definition.DisplayName,
                    definition.Description,
                    definition.Node,
                    definition.FieldKeys,
                    items,
                    options,
                    OnListMockChanged);
                Mocks.Add(mock);
            }
            _definitions[mock] = definition;
            position++;
        }
        while (Mocks.Count > position) Mocks.RemoveAt(position);
    }

    private void OnBindingValueChanged(EditableBindingViewModel binding)
    {
        if (_isPopulating) return;

        _bindings.Set(binding.Key, binding.Value);
        RaiseChanged();
    }

    public Dictionary<string, List<Dictionary<string, string>>> CaptureLists() => Mocks.ToDictionary(
        mock => mock.ListPath,
        mock => mock.CreateSnapshot().Select(row => new Dictionary<string, string>(row, StringComparer.OrdinalIgnoreCase)).ToList(), StringComparer.Ordinal);

    private void OnListMockChanged(EditableListMockViewModel mock)
    {
        if (_isPopulating ||
            string.IsNullOrWhiteSpace(_currentSourcePath) ||
            !_definitions.TryGetValue(mock, out var definition))
            return;

        _templateMockService.ApplyItems(_currentSourcePath, definition, mock.CreateSnapshot());
        RaiseChanged();
    }

    private bool FilterBinding(object item)
    {
        if (item is not EditableBindingViewModel binding || binding.IsListOnly || (OnlyChanged && !binding.IsChanged)) return false;
        if (string.IsNullOrWhiteSpace(BindingsFilter)) return true;

        return binding.Key.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase) ||
               binding.DisplayKey.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase) ||
               binding.Value.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase);
    }
}
