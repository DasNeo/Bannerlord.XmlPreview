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

    public MockEditorViewModel(ITemplateMockService templateMockService, Bannerlord.XmlPreview.Preview.Bannerlord.PreviewBindingStore bindings)
    {
        _templateMockService = templateMockService;
        _bindings = bindings;
        BindingsView = CollectionViewSource.GetDefaultView(Bindings);
        BindingsView.Filter = FilterBinding;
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

    public event EventHandler? Changed;

    public void Load(PrefabDocument document, Bannerlord.XmlPreview.VisualRegression.PreviewScenario? scenario = null,
        ImageBindingChoices? images = null)
    {
        images ??= ImageBindingChoices.None;
        _isPopulating = true;
        try
        {
            _currentSourcePath = document.SourcePath;
            PopulateBindings(document, images);
            PopulateListMocks(document, scenario, images);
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
        Bindings.Clear();
        foreach (var key in document.BindingKeys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase))
        {
            var value = _bindings.Resolve(key);
            _bindings.Set(key, value);
            Bindings.Add(new EditableBindingViewModel(key, value, images.For(key), OnBindingValueChanged));
        }
    }

    private void PopulateListMocks(PrefabDocument document, Bannerlord.XmlPreview.VisualRegression.PreviewScenario? scenario, ImageBindingChoices images)
    {
        Mocks.Clear();
        _definitions.Clear();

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
            var mock = new EditableListMockViewModel(
                definition.TargetKey,
                definition.DisplayName,
                definition.Description,
                definition.Node,
                definition.FieldKeys,
                items,
                _bindings.Resolve,
                images.For,
                OnListMockChanged);
            _definitions[mock] = definition;
            Mocks.Add(mock);
        }
    }

    private void OnBindingValueChanged(EditableBindingViewModel binding)
    {
        if (_isPopulating) return;

        _bindings.Set(binding.Key, binding.Value);
        if (!string.IsNullOrWhiteSpace(BindingsFilter)) BindingsView.Refresh();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Dictionary<string, List<Dictionary<string, string>>> CaptureLists() => Mocks.ToDictionary(
        mock => mock.TargetNode.Attributes.GetValueOrDefault(PrefabVisualTreeHelper.DebugWidgetPathAttributeName, mock.TargetNode.Name),
        mock => mock.CreateSnapshot().Select(row => new Dictionary<string, string>(row, StringComparer.OrdinalIgnoreCase)).ToList(), StringComparer.Ordinal);

    private void OnListMockChanged(EditableListMockViewModel mock)
    {
        if (_isPopulating ||
            string.IsNullOrWhiteSpace(_currentSourcePath) ||
            !_definitions.TryGetValue(mock, out var definition))
            return;

        _templateMockService.ApplyItems(_currentSourcePath, definition, mock.CreateSnapshot());
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private bool FilterBinding(object item)
    {
        if (item is not EditableBindingViewModel binding) return false;
        if (string.IsNullOrWhiteSpace(BindingsFilter)) return true;

        return binding.Key.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase) ||
               binding.DisplayKey.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase) ||
               binding.Value.Contains(BindingsFilter, StringComparison.OrdinalIgnoreCase);
    }
}
