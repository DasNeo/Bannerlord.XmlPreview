using System.Collections.ObjectModel;
using System.Windows.Input;
using Bannerlord.XmlPreview.Infrastructure;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;

namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public sealed class EditableListMockViewModel : ViewModelBase
{
    private readonly Action<EditableListMockViewModel> _changed;
    private readonly IReadOnlyList<string> _fieldKeys;
    private ListFieldOptions _options;

    public EditableListMockViewModel(
        string targetKey,
        string displayName,
        string description,
        PrefabNode targetNode,
        IReadOnlyList<string> fieldKeys,
        IReadOnlyList<IReadOnlyDictionary<string, string>> items,
        ListFieldOptions options,
        Action<EditableListMockViewModel> changed)
    {
        TargetKey = targetKey;
        DisplayName = displayName;
        Description = description;
        TargetNode = targetNode;
        _fieldKeys = fieldKeys;
        _options = options;
        _changed = changed;
        AddItemCommand = new RelayCommand(AddItem);

        foreach (var item in items) Items.Add(CreateItem(item));
    }

    public string TargetKey { get; }

    public string DisplayName { get; }

    public string Description { get; }

    public PrefabNode TargetNode { get; private set; }

    /// <summary>Expanded Path of the list, which rows and scenarios refer to.</summary>
    public string ListPath => TargetNode.Attributes.GetValueOrDefault(PrefabVisualTreeHelper.DebugWidgetPathAttributeName, TargetNode.Name);

    public ObservableCollection<EditableListMockItemViewModel> Items { get; } = [];

    public ICommand AddItemCommand { get; }

    public IReadOnlyList<IReadOnlyDictionary<string, string>> CreateSnapshot()
    {
        return Items
            .Select(static item => item.CreateSnapshot())
            .ToArray();
    }

    private void AddItem()
    {
        var values = _fieldKeys.ToDictionary(
            static key => key,
            key => _options.DefaultValue(key),
            StringComparer.OrdinalIgnoreCase);
        values["__key"] = Guid.NewGuid().ToString("N");
        Items.Add(CreateItem(values));
        RefreshItemNumbers();
        _changed(this);
    }

    private EditableListMockItemViewModel CreateItem(IReadOnlyDictionary<string, string> values)
    {
        var keys = FieldKeysOf(values);
        return new EditableListMockItemViewModel(
            Items.Count + 1,
            keys,
            values,
            _options,
            OnItemChanged,
            RemoveItem);
    }

    private string[] FieldKeysOf(IReadOnlyDictionary<string, string> values) => _fieldKeys
        .Concat(values.Keys)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(static key => key, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    /// <summary>Takes over a reloaded list while keeping its entries' editors. Returns false when it is a different list.</summary>
    internal bool TryUpdate(string targetKey, string displayName, string description, PrefabNode targetNode, IReadOnlyList<string> fieldKeys,
        IReadOnlyList<IReadOnlyDictionary<string, string>> items, ListFieldOptions options)
    {
        if (TargetKey != targetKey || DisplayName != displayName || Description != description ||
            !_fieldKeys.SequenceEqual(fieldKeys, StringComparer.OrdinalIgnoreCase)) return false;
        TargetNode = targetNode;
        _options = options;
        for (var index = 0; index < items.Count; index++)
        {
            var values = items[index];
            var current = Items.Skip(index).FirstOrDefault(item => item.RowKey == values.GetValueOrDefault("__key") &&
                item.Fields.Select(field => field.Key).SequenceEqual(FieldKeysOf(values), StringComparer.OrdinalIgnoreCase));
            if (current is null)
            {
                Items.Insert(index, CreateItem(values));
                continue;
            }
            if (Items.IndexOf(current) is var from && from != index) Items.Move(from, index);
            current.Update(values, options);
        }
        while (Items.Count > items.Count) Items.RemoveAt(Items.Count - 1);
        RefreshItemNumbers();
        return true;
    }

    private void OnItemChanged()
    {
        _changed(this);
    }

    private void RemoveItem(EditableListMockItemViewModel item)
    {
        if (!Items.Remove(item)) return;

        RefreshItemNumbers();
        _changed(this);
    }

    private void RefreshItemNumbers()
    {
        for (var index = 0; index < Items.Count; index++) Items[index].Number = index + 1;
    }
}
