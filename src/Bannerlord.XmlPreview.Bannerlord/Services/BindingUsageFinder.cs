using System.Reflection;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;
using Bannerlord.XmlPreview.Rendering;

namespace Bannerlord.XmlPreview.Services;

/// <summary>One widget attribute that takes its value from a binding.</summary>
public sealed record BindingUsage(string Key, BindingWidget Widget, string Attribute, ResolvedWidgetPropertyValueKind Kind)
{
    public bool ControlsVisibility => Attribute.Equals("IsVisible", StringComparison.OrdinalIgnoreCase) ||
                                      Attribute.Equals("IsHidden", StringComparison.OrdinalIgnoreCase);
}

/// <param name="Lists">Expanded Paths of the lists whose item template contains this widget, outermost first.</param>
public sealed class BindingWidget(string path, string label, BindingWidget? parent, IReadOnlyList<string> lists)
{
    public string Path { get; } = path;
    public string Label { get; } = label;
    public BindingWidget? Parent { get; } = parent;
    public IReadOnlyList<string> Lists { get; } = lists;
    public List<BindingUsage> Usages { get; } = [];
}

public sealed class BindingUsageIndex
{
    public static BindingUsageIndex Empty { get; } = new([]);
    private readonly Dictionary<string, BindingWidget> _widgets = new(StringComparer.Ordinal);
    private readonly ILookup<string, BindingUsage> _usages;

    public BindingUsageIndex(IEnumerable<BindingWidget> widgets)
    {
        foreach (var widget in widgets) _widgets.TryAdd(widget.Path, widget);
        _usages = _widgets.Values.SelectMany(widget => widget.Usages).ToLookup(usage => usage.Key, StringComparer.OrdinalIgnoreCase);
    }

    public BindingWidget? Widget(string path) => _widgets.GetValueOrDefault(path);

    public IEnumerable<BindingUsage> Of(string key) => _usages[key];
}

public interface IBindingUsageFinder
{
    BindingUsageIndex Find(PrefabDocument document);
}

/// <summary>Finds which widget attributes each binding feeds, and the type of value each attribute takes.</summary>
public sealed class BindingUsageFinder(IBannerlordWidgetReflectionService reflection) : IBindingUsageFinder
{
    public BindingUsageIndex Find(PrefabDocument document)
    {
        var widgets = new List<BindingWidget>();
        Collect(document.RootNode, null, [], document.PropertyMap, reflection.TryGetWidgetBaseType(out var type) ? type : null, widgets);
        return new(widgets);
    }

    private static void Collect(PrefabNode node, BindingWidget? parent, IReadOnlyList<string> lists,
        PrefabWidgetPropertyMap properties, Type? widgetType, List<BindingWidget> widgets)
    {
        if (node is ItemTemplateNode && parent is not null) lists = [.. lists, parent.Path];
        if (node.Attributes.GetValueOrDefault(PrefabVisualTreeHelper.DebugWidgetPathAttributeName) is { Length: > 0 } path)
        {
            var widget = new BindingWidget(path, node.Attributes.GetValueOrDefault("Id") is { Length: > 0 } id ? id : node.Name, parent, lists);
            foreach (var (name, value) in node.Attributes.Concat(node.VisualDefinition?.States.Values.SelectMany(state => state) ?? [])
                         .Where(pair => pair.Value is { Length: > 1 } && pair.Value[0] == '@').Distinct())
                widget.Usages.Add(new(value[1..], widget, name, KindOf(path, name, properties, widgetType)));
            widgets.Add(widget);
            parent = widget;
        }
        foreach (var child in node.Children) Collect(child, parent, lists, properties, widgetType, widgets);
    }

    private static ResolvedWidgetPropertyValueKind KindOf(string path, string attribute, PrefabWidgetPropertyMap properties, Type? widgetType)
    {
        if (properties.TryGetProperty(path, attribute, out var property) && property.ValueKind != ResolvedWidgetPropertyValueKind.Unknown)
            return property.ValueKind;
        // The type of a Code Widget is unknown, but it still has the properties that every widget has.
        PropertyInfo? declared;
        try { declared = widgetType?.GetProperty(attribute, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase); }
        catch (AmbiguousMatchException) { declared = null; }
        return declared?.PropertyType switch
        {
            { } type when type == typeof(bool) => ResolvedWidgetPropertyValueKind.Boolean,
            { } type when type == typeof(int) => ResolvedWidgetPropertyValueKind.Integer,
            { } type when type == typeof(float) => ResolvedWidgetPropertyValueKind.Float,
            { } type when type == typeof(string) => ResolvedWidgetPropertyValueKind.String,
            { Name: "Color" } => ResolvedWidgetPropertyValueKind.Color,
            { Name: "Sprite" } => ResolvedWidgetPropertyValueKind.Sprite,
            _ => ResolvedWidgetPropertyValueKind.Unknown
        };
    }
}
