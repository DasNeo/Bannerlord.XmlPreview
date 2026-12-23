using System.Collections.Immutable;
using Bannerlord.XmlPreview.Core.Behaviors;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Adapters.Bannerlord;

namespace Bannerlord.XmlPreview.Behaviors.Bannerlord;

public sealed class BannerlordBehaviorRuleProvider(IBannerlordWidgetReflectionService? reflection = null,
    ICodeWidgetBaseResolver? codeWidgets = null) : IBehaviorRuleProvider
{
    public ImmutableArray<BehaviorRule> Rules => BannerlordBehaviorRules.All;
    public BehaviorTypeMetadata Describe(PrefabNode node)
    {
        var bases = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        if (reflection is not null && reflection.TryGetWidgetType(node.Name, out var type))
            for (var parent = type.BaseType; parent is not null; parent = parent.BaseType) bases.Add(parent.Name);
        var caps = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var renderedAsBase = false;
        // Fallback nodes keep their placeholder, so behavior rules for their base types must not apply.
        if (bases.Count == 0 && node is not FallbackNode && codeWidgets is not null && !BannerlordWidgetNodeFactory.IsBuiltIn(node.Name) &&
            codeWidgets.TryResolve(node.Name, out var codeWidget) && codeWidget.RenderBase is { } renderBase)
        {
            bases.UnionWith(codeWidget.BaseTypes);
            caps.Add(BannerlordBehaviorRules.CodeWidgetBaseCapability + renderBase);
            renderedAsBase = true;
        }
        caps.Add("preview-state");
        if (node is BrushWidgetNode or TextWidgetNodeBase or ButtonWidgetNode || node is ListPanelNode { RendersBrush: true } || bases.Contains("BrushWidget")) caps.Add("brush");
        if (node.Name.EndsWith("TableauWidget", StringComparison.Ordinal) || bases.Any(b => b.EndsWith("TableauWidget", StringComparison.Ordinal))) caps.Add("runtime-tableau");
        if (node is ScrollablePanelNode || node.Name == "ScrollablePanel" || bases.Contains("ScrollablePanel")) caps.Add("scroll-viewport");
        if (node is ScrollbarWidgetNode || node.Name == "ScrollbarWidget" || bases.Contains("ScrollbarWidget")) caps.Add("scroll-handle");
        if (node is FallbackNode && node.Name is not ("EditableTextWidget" or "InputKeyVisualWidget" or "ImageWidget" or "ImageIdentifierWidget" or "MaskedTextureWidget") && !caps.Contains("runtime-tableau") && !node.Name.Contains("CodeWidget", StringComparison.Ordinal)) caps.Add("unknown");
        if (!renderedAsBase && node.Name.Contains("CodeWidget", StringComparison.Ordinal)) caps.Add("code-widget");
        return new(bases.ToImmutable(), caps.ToImmutable());
    }
}
