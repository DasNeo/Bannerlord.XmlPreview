using System.Windows;
using Bannerlord.XmlPreview.Models;

namespace Bannerlord.XmlPreview.Rendering;

public static class PreviewElementDebugProperties
{
    public static readonly DependencyProperty DeferredHiddenSubtreeProperty = DependencyProperty.RegisterAttached(
        "DeferredHiddenSubtree", typeof(DeferredHiddenSubtree), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static DeferredHiddenSubtree? GetDeferredHiddenSubtree(DependencyObject element) =>
        (DeferredHiddenSubtree?)element.GetValue(DeferredHiddenSubtreeProperty);
    public static void SetDeferredHiddenSubtree(DependencyObject element, DeferredHiddenSubtree value) =>
        element.SetValue(DeferredHiddenSubtreeProperty, value);

    public static readonly DependencyProperty IdentityProperty = DependencyProperty.RegisterAttached(
        "Identity", typeof(PreviewElementIdentity), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static PreviewElementIdentity? GetIdentity(DependencyObject element) => (PreviewElementIdentity?)element.GetValue(IdentityProperty);
    public static void SetIdentity(DependencyObject element, PreviewElementIdentity value) => element.SetValue(IdentityProperty, value);

    public static readonly DependencyProperty VisibilityInputsProperty = DependencyProperty.RegisterAttached(
        "VisibilityInputs", typeof(VisibilityInputs), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static VisibilityInputs? GetVisibilityInputs(DependencyObject element) => (VisibilityInputs?)element.GetValue(VisibilityInputsProperty);
    public static void SetVisibilityInputs(DependencyObject element, VisibilityInputs value) => element.SetValue(VisibilityInputsProperty, value);

    // Alpha applied to a widget's own visuals, independently of its child host.
    public static readonly DependencyProperty OwnVisualAlphaProperty = DependencyProperty.RegisterAttached(
        "OwnVisualAlpha", typeof(double), typeof(PreviewElementDebugProperties), new PropertyMetadata(1d));
    public static double GetOwnVisualAlpha(DependencyObject element) => (double)element.GetValue(OwnVisualAlphaProperty);
    public static void SetOwnVisualAlpha(DependencyObject element, double value) => element.SetValue(OwnVisualAlphaProperty, value);

    public static readonly DependencyProperty SourceLocationProperty = DependencyProperty.RegisterAttached(
        "SourceLocation", typeof(SourceLocation), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static SourceLocation? GetSourceLocation(DependencyObject element) => (SourceLocation?)element.GetValue(SourceLocationProperty);
    public static void SetSourceLocation(DependencyObject element, SourceLocation value) => element.SetValue(SourceLocationProperty, value);
    public static readonly DependencyProperty ImageResolutionProperty = DependencyProperty.RegisterAttached(
        "ImageResolution", typeof(Bannerlord.XmlPreview.Models.Assets.ImageResolution), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static Bannerlord.XmlPreview.Models.Assets.ImageResolution? GetImageResolution(DependencyObject element) =>
        (Bannerlord.XmlPreview.Models.Assets.ImageResolution?)element.GetValue(ImageResolutionProperty);
    public static void SetImageResolution(DependencyObject element, Bannerlord.XmlPreview.Models.Assets.ImageResolution value) => element.SetValue(ImageResolutionProperty, value);
    public static readonly DependencyProperty MaskResolutionProperty = DependencyProperty.RegisterAttached(
        "MaskResolution", typeof(Bannerlord.XmlPreview.Models.Assets.ImageResolution), typeof(PreviewElementDebugProperties), new PropertyMetadata(null));
    public static Bannerlord.XmlPreview.Models.Assets.ImageResolution? GetMaskResolution(DependencyObject element) =>
        (Bannerlord.XmlPreview.Models.Assets.ImageResolution?)element.GetValue(MaskResolutionProperty);
    public static void SetMaskResolution(DependencyObject element, Bannerlord.XmlPreview.Models.Assets.ImageResolution value) => element.SetValue(MaskResolutionProperty, value);
    public static readonly DependencyProperty DebugInfoProperty =
        DependencyProperty.RegisterAttached(
            "DebugInfo",
            typeof(ElementDebugInfo),
            typeof(PreviewElementDebugProperties),
            new PropertyMetadata(null));

    public static readonly DependencyProperty TreeLabelProperty =
        DependencyProperty.RegisterAttached(
            "TreeLabel",
            typeof(string),
            typeof(PreviewElementDebugProperties),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SelectionBoundsProperty =
        DependencyProperty.RegisterAttached(
            "SelectionBounds",
            typeof(Rect),
            typeof(PreviewElementDebugProperties),
            new PropertyMetadata(Rect.Empty));

    public static readonly DependencyProperty PreviewStateProperty =
        DependencyProperty.RegisterAttached(
            "PreviewState",
            typeof(string),
            typeof(PreviewElementDebugProperties),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty PreviewBaseStateProperty =
        DependencyProperty.RegisterAttached(
            "PreviewBaseState",
            typeof(string),
            typeof(PreviewElementDebugProperties),
            new PropertyMetadata(string.Empty));

    public static ElementDebugInfo? GetDebugInfo(DependencyObject element)
    {
        return (ElementDebugInfo?)element.GetValue(DebugInfoProperty);
    }

    public static void SetDebugInfo(DependencyObject element, ElementDebugInfo? value)
    {
        element.SetValue(DebugInfoProperty, value);
    }

    public static string GetTreeLabel(DependencyObject element)
    {
        return (string)element.GetValue(TreeLabelProperty);
    }

    public static void SetTreeLabel(DependencyObject element, string value)
    {
        element.SetValue(TreeLabelProperty, value);
    }

    public static Rect GetSelectionBounds(DependencyObject element)
    {
        return (Rect)element.GetValue(SelectionBoundsProperty);
    }

    public static void SetSelectionBounds(DependencyObject element, Rect value)
    {
        element.SetValue(SelectionBoundsProperty, value);
    }

    public static string GetPreviewState(DependencyObject element)
    {
        return (string)element.GetValue(PreviewStateProperty);
    }

    public static void SetPreviewState(DependencyObject element, string value)
    {
        element.SetValue(PreviewStateProperty, value);
    }

    public static string GetPreviewBaseState(DependencyObject element)
    {
        return (string)element.GetValue(PreviewBaseStateProperty);
    }

    public static void SetPreviewBaseState(DependencyObject element, string value)
    {
        element.SetValue(PreviewBaseStateProperty, value);
    }
}
