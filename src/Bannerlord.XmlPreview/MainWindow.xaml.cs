using Bannerlord.XmlPreview.ViewModels;
using Bannerlord.XmlPreview.ViewModels.Mocks;
using System.Windows;
using System.Windows.Controls;

namespace Bannerlord.XmlPreview;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void PreviewTreeOnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.PreviewInspector.SelectPreviewTreeNode(e.NewValue as PreviewTreeNodeViewModel);
            if (e.NewValue is PreviewTreeNodeViewModel node)
                viewModel.SelectedSource = Bannerlord.XmlPreview.Rendering.PreviewElementDebugProperties.GetSourceLocation(node.Element);
        }
    }
    private void PreviewTreeItemOnSelected(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource)) ((FrameworkElement)sender).BringIntoView();
    }

    private void EditorsOnGotKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && e.NewFocus is FrameworkElement { DataContext: EditableValueViewModel editor })
            viewModel.BindingNavigator.FocusEditor(editor);
    }

    // Takes the focus from an editor, which applies its value and lets a later click on it select its elements again.
    private void PreviewOnMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e) => ((UIElement)sender).Focus();

    private void PreviewTreeOnDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && viewModel.SelectedSource is not null)
            viewModel.OpenSourceCommand.Execute(null);
    }
}
