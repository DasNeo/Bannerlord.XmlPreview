using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Rendering;
using Bannerlord.XmlPreview.Models;

namespace Bannerlord.XmlPreview.ViewModels;

public sealed class PreviewInspectorViewModel : ViewModelBase
{
    private const string DefaultEmptyMessage =
        "Click an element in the preview to inspect its layout and assets.";

    private readonly IPreviewTreeBuilder _previewTreeBuilder;
    private FrameworkElement? _interactivePreviewRoot;
    private IReadOnlyDictionary<FrameworkElement, PreviewTreeNodeViewModel> _previewTreeLookup =
        new Dictionary<FrameworkElement, PreviewTreeNodeViewModel>();
    private bool _isSynchronizingSelection;
    private SelectedElementInfoViewModel _selectedElementInfo =
        SelectedElementInfoViewModel.Empty(DefaultEmptyMessage);
    private readonly List<(AdornerLayer Layer, SelectionBorderAdorner Adorner)> _adorners = [];
    private IReadOnlyList<FrameworkElement> _relatedElements = [];
    private FrameworkElement? _selectedPreviewElement;
    private PreviewTreeNodeViewModel? _selectedPreviewTreeNode;

    public PreviewInspectorViewModel(IPreviewTreeBuilder previewTreeBuilder)
    {
        _previewTreeBuilder = previewTreeBuilder;
    }

    public ObservableCollection<PreviewTreeNodeViewModel> PreviewTree { get; } = [];

    /// <summary>Raised when the user picks an element, but not when one is selected with <see cref="Select"/>.</summary>
    public event EventHandler<FrameworkElement>? ElementPicked;

    /// <summary>Every inspectable element, parents before their children.</summary>
    public IEnumerable<FrameworkElement> Elements => _previewTreeLookup.Keys;

    public FrameworkElement? SelectedElement => _selectedPreviewElement;

    /// <summary>The elements that are outlined, starting with the selected one or its nearest visible parent.</summary>
    public IReadOnlyList<FrameworkElement> HighlightedElements { get; private set; } = [];

    public SelectedElementInfoViewModel SelectedElementInfo
    {
        get => _selectedElementInfo;
        private set => SetProperty(ref _selectedElementInfo, value);
    }

    public void Attach(FrameworkElement root)
    {
        DetachInteractions();
        ClearSelection();

        _interactivePreviewRoot = root;
        _interactivePreviewRoot.PreviewMouseLeftButtonDown += PreviewRootOnPreviewMouseLeftButtonDown;
        RebuildTree(root);
        SelectedElementInfo = SelectedElementInfoViewModel.Empty(DefaultEmptyMessage);
    }

    public void Reset(string message)
    {
        DetachInteractions();
        ClearSelection();
        ClearTree();
        SelectedElementInfo = SelectedElementInfoViewModel.Empty(message);
    }

    public void SelectPreviewTreeNode(PreviewTreeNodeViewModel? node)
    {
        // The tree also reports selections made here, sometimes only after it has created the item.
        if (node?.Element is null || _isSynchronizingSelection || ReferenceEquals(node, _selectedPreviewTreeNode)) return;
        PickElement(node.Element);
    }
    public void SelectSource(SourceLocation source)
    {
        var node = _previewTreeLookup.Keys.FirstOrDefault(element => PreviewElementDebugProperties.GetSourceLocation(element) == source);
        if (node is not null) PickElement(node);
    }

    public static bool IsHidden(FrameworkElement element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
            if (current is UIElement { Visibility: not Visibility.Visible }) return true;
        return false;
    }

    private void PickElement(FrameworkElement element)
    {
        Select(element);
        ElementPicked?.Invoke(this, element);
    }

    private void DetachInteractions()
    {
        if (_interactivePreviewRoot is not null)
            _interactivePreviewRoot.PreviewMouseLeftButtonDown -= PreviewRootOnPreviewMouseLeftButtonDown;

        _interactivePreviewRoot = null;
    }

    private void PreviewRootOnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject originalSource) return;

        var element = FindDebugElement(originalSource);
        if (element is not null) PickElement(element);
    }

    private static FrameworkElement? FindDebugElement(DependencyObject? current)
    {
        while (current is not null)
        {
            if (current is FrameworkElement element &&
                PreviewElementDebugProperties.GetDebugInfo(element) is not null)
                return element;

            current = current switch
            {
                Visual visual => VisualTreeHelper.GetParent(visual),
                Visual3D visual3D => VisualTreeHelper.GetParent(visual3D),
                FrameworkContentElement contentElement => contentElement.Parent,
                _ => null
            };
        }

        return null;
    }

    /// <param name="related">Further elements to outline.</param>
    /// <param name="scrollIntoView">Scrolls the preview to the element, or to its nearest visible parent.</param>
    public void Select(FrameworkElement element, IReadOnlyList<FrameworkElement>? related = null, bool scrollIntoView = false)
    {
        if (_isSynchronizingSelection) return;

        _isSynchronizingSelection = true;
        try
        {
            related ??= [];
            if (!ReferenceEquals(_selectedPreviewElement, element) || !_relatedElements.SequenceEqual(related))
            {
                RemoveHighlights();
                _selectedPreviewElement = element;
                _relatedElements = related;
                Highlight(element, related);
            }
            if (scrollIntoView && HighlightedElements.FirstOrDefault() is { } target)
            {
                if (_adorners.Count > 0) target.BringIntoView();
                // A new preview has no position to scroll to before its first layout.
                else _ = target.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => target.BringIntoView());
            }

            SelectedElementInfo = SelectedElementInfoViewModel.FromDebugInfo(
                PreviewElementDebugProperties.GetDebugInfo(element));
            SetSelectedTreeNode(_previewTreeLookup.GetValueOrDefault(element));
        }
        finally
        {
            _isSynchronizingSelection = false;
        }
    }

    public void ClearSelection()
    {
        RemoveHighlights();
        _selectedPreviewElement = null;
        _relatedElements = [];
        SetSelectedTreeNode(null);
    }

    private void Highlight(FrameworkElement element, IReadOnlyList<FrameworkElement> related)
    {
        // A hidden element has no outline of its own, so its nearest visible parent shows where it would be.
        var target = element;
        while (target is not null && IsHidden(target)) target = FindDebugElement(VisualTreeHelper.GetParent(target));
        var targets = related.Where(other => !ReferenceEquals(other, target) && !IsHidden(other)).ToList();
        if (target is not null) targets.Insert(0, target);
        HighlightedElements = targets;
        if (!TryAddAdorners())
            // A preview that was only just loaded gets its adorner layer with its first layout.
            _ = element.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
            {
                if (ReferenceEquals(HighlightedElements, targets) && _adorners.Count == 0) TryAddAdorners();
            });
    }

    private bool TryAddAdorners()
    {
        foreach (var target in HighlightedElements)
        {
            if (AdornerLayer.GetAdornerLayer(target) is not { } layer) continue;
            var adorner = new SelectionBorderAdorner(target, isRelated: _adorners.Count > 0);
            layer.Add(adorner);
            _adorners.Add((layer, adorner));
        }
        return _adorners.Count > 0 || HighlightedElements.Count == 0;
    }

    private void RemoveHighlights()
    {
        foreach (var (layer, adorner) in _adorners) layer.Remove(adorner);
        _adorners.Clear();
        HighlightedElements = [];
    }

    private void RebuildTree(FrameworkElement root)
    {
        ClearTree();
        var result = _previewTreeBuilder.Build(root);
        _previewTreeLookup = result.NodesByElement;
        foreach (var node in result.Roots) PreviewTree.Add(node);
    }

    private void ClearTree()
    {
        PreviewTree.Clear();
        _previewTreeLookup = new Dictionary<FrameworkElement, PreviewTreeNodeViewModel>();
        _selectedPreviewTreeNode = null;
    }

    private void SetSelectedTreeNode(PreviewTreeNodeViewModel? node)
    {
        if (ReferenceEquals(_selectedPreviewTreeNode, node)) return;

        if (_selectedPreviewTreeNode is not null) _selectedPreviewTreeNode.IsSelected = false;
        _selectedPreviewTreeNode = node;
        if (_selectedPreviewTreeNode is null) return;

        _selectedPreviewTreeNode.ExpandPath();
        _selectedPreviewTreeNode.IsSelected = true;
    }
}
