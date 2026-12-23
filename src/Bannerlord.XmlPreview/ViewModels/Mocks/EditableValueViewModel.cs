using System.Globalization;
using System.Windows.Input;
using System.Windows.Media;
using Bannerlord.XmlPreview.Infrastructure;
using Bannerlord.XmlPreview.Rendering;

namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public enum ValueEditorKind { Text, Switch, Number, Color, Image }

/// <summary>
/// One editable binding value and the control that fits it. A value that does not fit, such as a generated default,
/// is shown as not set and stays as it is until someone edits it.
/// </summary>
public abstract class EditableValueViewModel : ViewModelBase
{
    private readonly string _defaultValue;
    private ValueEditorKind _editorKind;
    private IReadOnlyList<string> _imageFiles;
    private string _usageText = string.Empty;
    private string _value;

    protected EditableValueViewModel(string key, string value, IReadOnlyList<string> imageFiles,
        ValueEditorKind editorKind = ValueEditorKind.Text, string? defaultValue = null)
    {
        Key = key;
        _value = value;
        _imageFiles = imageFiles;
        _editorKind = imageFiles.Count > 0 ? ValueEditorKind.Image : editorKind;
        _defaultValue = defaultValue ?? key;
        ResetCommand = new RelayCommand(() => Value = _defaultValue);
    }

    public string Key { get; }

    public string DisplayKey => $"@{Key}";

    public IReadOnlyList<string> ImageFiles => _imageFiles;

    public bool CanPickImage => ImageFiles.Count > 0;

    public ValueEditorKind EditorKind => _editorKind;

    /// <summary>The attributes that this value feeds.</summary>
    public string UsageText { get => _usageText; set => SetProperty(ref _usageText, value); }

    public ICommand ResetCommand { get; }

    public bool IsChanged => !string.Equals(Value, _defaultValue, StringComparison.Ordinal);

    public string Value
    {
        get => _value;
        set
        {
            if (!SetProperty(ref _value, value)) return;
            OnPropertyChanged(nameof(PickedImage));
            OnPropertyChanged(nameof(IsOn));
            OnPropertyChanged(nameof(SwitchText));
            OnPropertyChanged(nameof(TypedText));
            OnPropertyChanged(nameof(TypedHint));
            OnPropertyChanged(nameof(Swatch));
            OnPropertyChanged(nameof(IsChanged));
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

    public bool IsOn
    {
        get => ParseSwitch(Value) == true;
        set => Value = value ? "true" : "false";
    }

    public string SwitchText => ParseSwitch(Value) switch { true => "On", false => "Off", null => "Not set" };

    /// <summary>The value of a number or color editor. Empty while the value is not one.</summary>
    public string TypedText
    {
        get => Fits(Value) ? Value : string.Empty;
        set
        {
            var text = value.Trim();
            if (text == TypedText) return;
            if (text.Length == 0) Value = _defaultValue;
            else if (Fits(text)) Value = text;
            else throw new FormatException(EditorKind == ValueEditorKind.Color
                ? "Enter a color such as #FF8800FF (red, green, blue, opacity)."
                : "Enter a number such as 12 or 1.5.");
        }
    }

    public string TypedHint => Fits(Value) ? DisplayKey : $"{DisplayKey} (not set)";

    public Brush Swatch => PrefabRenderContext.ParseBannerlordColor(Value) is { } color ? new SolidColorBrush(color) : Brushes.Transparent;

    /// <summary>Reads a value the way the renderer does. Null when it is neither on nor off.</summary>
    public static bool? ParseSwitch(string value)
    {
        if (bool.TryParse(value, out var boolean)) return boolean;
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)) return number != 0;
        return value.Trim().ToLowerInvariant() switch
        {
            "yes" or "on" or "visible" or "enabled" => true,
            "no" or "off" or "hidden" or "collapsed" or "disabled" => false,
            _ => null
        };
    }

    /// <summary>Takes over what a reload found, keeping this instance and with it the focused control.</summary>
    internal void Update(string value, IReadOnlyList<string> imageFiles, ValueEditorKind editorKind)
    {
        // Replacing an equal list would make an open image picker drop its selection.
        if (!_imageFiles.SequenceEqual(imageFiles))
        {
            _imageFiles = imageFiles;
            OnPropertyChanged(nameof(ImageFiles));
            OnPropertyChanged(nameof(CanPickImage));
            OnPropertyChanged(nameof(PickedImage));
        }
        if (imageFiles.Count > 0) editorKind = ValueEditorKind.Image;
        if (SetProperty(ref _editorKind, editorKind, nameof(EditorKind)))
        {
            OnPropertyChanged(nameof(TypedText));
            OnPropertyChanged(nameof(TypedHint));
        }
        Value = value;
    }

    protected abstract void OnValueChanged();

    private bool Fits(string value) => EditorKind == ValueEditorKind.Color
        ? PrefabRenderContext.ParseBannerlordColor(value) is not null
        : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number);
}
