using System.Windows.Input;
using Bannerlord.XmlPreview.Infrastructure;

namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public sealed class EditableListMockItemViewModel : ViewModelBase
{
    private int _number;

    public EditableListMockItemViewModel(
        int number,
        IReadOnlyList<string> keys,
        IReadOnlyDictionary<string, string> values,
        ListFieldOptions options,
        Action changed,
        Action<EditableListMockItemViewModel> remove)
    {
        _number = number;
        Fields = keys
            .Select(key => new EditableListMockFieldViewModel(
                key,
                values.GetValueOrDefault(key, string.Empty),
                options.ImageFiles(key),
                options.EditorKind(key),
                changed) { UsageText = options.UsageText(key) })
            .ToArray();
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    public int Number
    {
        get => _number;
        set => SetProperty(ref _number, value);
    }

    /// <summary>The entry's stable identity, which its generated widgets carry too.</summary>
    public string RowKey => Field("__key")?.Value ?? string.Empty;

    public IReadOnlyList<EditableListMockFieldViewModel> Fields { get; }

    public ICommand RemoveCommand { get; }

    public EditableListMockFieldViewModel? Field(string key) =>
        Fields.FirstOrDefault(field => field.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyDictionary<string, string> CreateSnapshot()
    {
        return Fields.ToDictionary(
            static field => field.Key,
            static field => field.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    internal void Update(IReadOnlyDictionary<string, string> values, ListFieldOptions options)
    {
        foreach (var field in Fields)
        {
            field.Update(values.GetValueOrDefault(field.Key, string.Empty), options.ImageFiles(field.Key), options.EditorKind(field.Key));
            field.UsageText = options.UsageText(field.Key);
        }
    }
}

/// <summary>What the editors of a list's fields need to know, looked up by binding key.</summary>
public sealed record ListFieldOptions(
    Func<string, string> DefaultValue,
    Func<string, IReadOnlyList<string>> ImageFiles,
    Func<string, ValueEditorKind> EditorKind,
    Func<string, string> UsageText);
