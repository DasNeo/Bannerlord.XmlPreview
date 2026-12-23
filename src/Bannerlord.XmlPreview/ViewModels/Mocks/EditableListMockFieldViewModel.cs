namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public sealed class EditableListMockFieldViewModel(string key, string value, IReadOnlyList<string> imageFiles, Action changed)
    : EditableValueViewModel(key, value, imageFiles)
{
    protected override void OnValueChanged() => changed();
}
