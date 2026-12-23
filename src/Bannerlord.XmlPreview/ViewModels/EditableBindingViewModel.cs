using Bannerlord.XmlPreview.Preview.Bannerlord;
using Bannerlord.XmlPreview.ViewModels.Mocks;

namespace Bannerlord.XmlPreview.ViewModels;

public sealed class EditableBindingViewModel(
    string key,
    string value,
    IReadOnlyList<string> imageFiles,
    Action<EditableBindingViewModel> valueChanged,
    ValueEditorKind editorKind = ValueEditorKind.Text)
    : EditableValueViewModel(key, value, imageFiles, editorKind, PreviewBindingStore.Default(key))
{
    private BindingGroup _group = BindingGroup.Other;

    public BindingGroup Group { get => _group; set => SetProperty(ref _group, value); }

    /// <summary>True when only list entries use this binding, which makes the shared value irrelevant.</summary>
    public bool IsListOnly { get; set; }

    protected override void OnValueChanged() => valueChanged(this);
}

/// <summary>Sections of the full binding list, in display order.</summary>
public enum BindingGroup { Images, Visibility, Text, Other }
