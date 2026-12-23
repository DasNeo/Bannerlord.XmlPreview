namespace Bannerlord.XmlPreview.ViewModels.Mocks;

/// <summary>One editable binding value, with a list of image files when the binding can hold an image path.</summary>
public abstract class EditableValueViewModel(string key, string value, IReadOnlyList<string> imageFiles) : ViewModelBase
{
    private string _value = value;

    public string Key { get; } = key;

    public string DisplayKey => $"@{Key}";

    public IReadOnlyList<string> ImageFiles { get; } = imageFiles;

    public bool CanPickImage => ImageFiles.Count > 0;

    public string Value
    {
        get => _value;
        set
        {
            if (!SetProperty(ref _value, value)) return;
            OnPropertyChanged(nameof(PickedImage));
            OnValueChanged();
        }
    }

    /// <summary>The listed file that the value names. Null while the value is something else, which clearing the selection must not change.</summary>
    public string? PickedImage
    {
        get => ImageFiles.FirstOrDefault(file => file.Equals(Value.Trim().Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
        set
        {
            if (value is not null) Value = value;
        }
    }

    protected abstract void OnValueChanged();
}
