using Bannerlord.XmlPreview.ViewModels.Mocks;

namespace Bannerlord.XmlPreview.ViewModels;

public sealed class EditableBindingViewModel(
    string key,
    string value,
    IReadOnlyList<string> imageFiles,
    Action<EditableBindingViewModel> valueChanged) : EditableValueViewModel(key, value, imageFiles)
{
    protected override void OnValueChanged() => valueChanged(this);
}
