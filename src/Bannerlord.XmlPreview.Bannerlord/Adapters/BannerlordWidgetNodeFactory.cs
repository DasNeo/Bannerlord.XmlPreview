using Bannerlord.XmlPreview.Core.Abstractions;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Widgets.Bannerlord;

namespace Bannerlord.XmlPreview.Adapters.Bannerlord;

public sealed class BannerlordWidgetNodeFactory : IWidgetNodeFactory
{
    private readonly IBannerlordWidgetReflectionService _reflectionService;
    private readonly ICodeWidgetBaseResolver? _codeWidgets;

    public BannerlordWidgetNodeFactory(
        IBannerlordWidgetReflectionService reflectionService,
        ICodeWidgetBaseResolver? codeWidgets = null)
    {
        _reflectionService = reflectionService;
        _codeWidgets = codeWidgets;
    }

    public PrefabNode CreateNode(
        string name,
        IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<PrefabNode> children)
    {
        return CreateBuiltInNode(name, attributes, children) ??
               CreateCodeWidgetNode(name, attributes, children) ??
               CreateNodeByNameSuffix(name, attributes, children) ??
               CreateInheritedWidgetNode(name, ResolveRenderKind(name), attributes, children) ??
               new FallbackNode(name, attributes, children);
    }

    private static readonly IReadOnlyDictionary<string, string> NoAttributes = new Dictionary<string, string>();

    /// <summary>True for names the preview handles itself, so they never need a lookup in mod assemblies.</summary>
    internal static bool IsBuiltIn(string name) => CreateBuiltInNode(name, NoAttributes, []) is not null;

    private static PrefabNode? CreateBuiltInNode(
        string name,
        IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<PrefabNode> children)
    {
        return name switch
        {
            "Window" => new WindowNode(attributes, children),
            "RichTextWidget" => new RichTextWidgetNode(attributes, children),
            "TextWidget" => new TextWidgetNode(attributes, children),
            "ButtonWidget" => new ButtonWidgetNode(name, attributes, children),
            "Standard.PopupCloseButton" => new ButtonWidgetNode(name, attributes, children),
            "EscapeMenuButtonWidget" => new EscapeMenuButtonWidgetNode(attributes, children),
            "TabControl" => new TabControlNode(attributes, children),
            "ListPanel" => new ListPanelNode(attributes, children),
            "NavigatableListPanel" => new NavigatableListPanelNode(attributes, children),
            "ScrollablePanelFixedHeaderWidget" => new ScrollablePanelFixedHeaderWidgetNode(attributes, children),
            "NavigationScopeTargeter" => new NavigationScopeTargeterNode(attributes, children),
            "ItemTemplate" => new ItemTemplateNode(attributes, children),
            "HintWidget" => new HintWidgetNode(attributes, children),
            "Widget" => new WidgetNode(attributes, children),
            "BrushWidget" => new BrushWidgetNode(attributes, children),
            "ScrollablePanel" => new WidgetNode(name, attributes, children),
            _ => null
        };
    }

    /// <summary>A mod class renders as its standard base. One without a usable base keeps the placeholder, whatever its name ends with.</summary>
    private PrefabNode? CreateCodeWidgetNode(
        string name,
        IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<PrefabNode> children)
    {
        if (_codeWidgets is null ||
            _reflectionService.TryGetWidgetType(name, out _) ||
            !_codeWidgets.TryResolve(name, out var codeWidget))
            return null;
        return codeWidget.RenderBase is { } renderBase
            ? CreateInheritedWidgetNode(name, ResolveRenderKind(renderBase), attributes, children)
            : new FallbackNode(name, attributes, children);
    }

    private static PrefabNode? CreateNodeByNameSuffix(
        string name,
        IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<PrefabNode> children)
    {
        return name switch
        {
            _ when string.Equals(name, "ScrollbarWidget", StringComparison.OrdinalIgnoreCase) ||
                   name.EndsWith("ScrollbarWidget", StringComparison.OrdinalIgnoreCase) =>
                new ScrollbarWidgetNode(name, attributes, children),
            _ when name.EndsWith("NavigatableGridWidget", StringComparison.OrdinalIgnoreCase) =>
                new NavigatableGridWidgetNode(name, attributes, children),
            _ when string.Equals(name, "GridWidget", StringComparison.OrdinalIgnoreCase) ||
                   name.EndsWith("GridWidget", StringComparison.OrdinalIgnoreCase) =>
                new GridWidgetNode(name, attributes, children),
            _ => null
        };
    }

    private static PrefabNode? CreateInheritedWidgetNode(
        string name,
        BannerlordWidgetRenderKind renderKind,
        IReadOnlyDictionary<string, string> attributes,
        IReadOnlyList<PrefabNode> children)
    {
        return renderKind switch
        {
            BannerlordWidgetRenderKind.Widget => new WidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.BrushWidget => new BrushWidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.ButtonWidget => new ButtonWidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.ListPanel => new ListPanelNode(name, attributes, children),
            BannerlordWidgetRenderKind.BrushListPanel => new ListPanelNode(name, attributes, children, renderBrush: true),
            BannerlordWidgetRenderKind.TextWidget => new PreviewTextNode(name, attributes, children),
            BannerlordWidgetRenderKind.RichTextWidget => new RichTextWidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.NavigationScopeTargeter => new NavigationScopeTargeterNode(name, attributes, children),
            BannerlordWidgetRenderKind.GridWidget => new GridWidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.ScrollablePanel => new WidgetNode(name, attributes, children),
            BannerlordWidgetRenderKind.ScrollbarWidget => new ScrollbarWidgetNode(name, attributes, children),
            _ => null
        };
    }

    private BannerlordWidgetRenderKind ResolveRenderKind(string widgetName)
    {
        return _reflectionService.TryGetRenderKind(widgetName, out var renderKind)
            ? renderKind
            : BannerlordWidgetRenderKind.Unknown;
    }
}
