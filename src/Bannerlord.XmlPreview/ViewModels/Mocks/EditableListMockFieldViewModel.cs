using Bannerlord.XmlPreview.Preview.Bannerlord;

namespace Bannerlord.XmlPreview.ViewModels.Mocks;

public sealed class EditableListMockFieldViewModel(string key, string value, IReadOnlyList<string> imageFiles, ValueEditorKind editorKind, Action changed)
    : EditableValueViewModel(key, value, imageFiles, editorKind, key == "__key" ? value : PreviewBindingStore.Default(key))
{
    protected override void OnValueChanged() => changed();
}
