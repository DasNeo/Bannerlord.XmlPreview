using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Bannerlord.XmlPreview.Rendering;

public sealed class SelectionBorderAdorner : Adorner
{
    private static readonly Brush SelectionBrush = new SolidColorBrush(Color.FromArgb(224, 0, 191, 255));
    private static readonly Pen SelectionPen = CreateSelectionPen(DashStyles.Solid);
    private static readonly Pen RelatedPen = CreateSelectionPen(DashStyles.Dash);
    private readonly Pen _pen;

    /// <param name="isRelated">Marks an element that belongs to the selection without being the selected one.</param>
    public SelectionBorderAdorner(UIElement adornedElement, bool isRelated = false)
        : base(adornedElement)
    {
        _pen = isRelated ? RelatedPen : SelectionPen;
        IsHitTestVisible = false;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var rect = PreviewElementDebugProperties.GetSelectionBounds(AdornedElement);
        if (rect == Rect.Empty)
        {
            rect = new Rect(AdornedElement.RenderSize);
        }

        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        var inset = _pen.Thickness / 2d;
        rect = new Rect(
            rect.X + inset,
            rect.Y + inset,
            Math.Max(0, rect.Width - _pen.Thickness),
            Math.Max(0, rect.Height - _pen.Thickness));

        drawingContext.DrawRectangle(null, _pen, rect);
    }

    private static Pen CreateSelectionPen(DashStyle dash)
    {
        var pen = new Pen(SelectionBrush, 2) { DashStyle = dash };
        pen.Freeze();
        return pen;
    }
}
