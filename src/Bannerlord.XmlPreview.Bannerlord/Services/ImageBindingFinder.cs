using System.Collections.Frozen;
using System.Reflection;
using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;

namespace Bannerlord.XmlPreview.Services;

/// <param name="Bindings">Bindings that may hold an image path.</param>
/// <param name="Files">Image files of the prefab's module, or empty when no binding can use one.</param>
public sealed record ImageBindingChoices(IReadOnlySet<string> Bindings, IReadOnlyList<string> Files)
{
    public static ImageBindingChoices None { get; } = new(FrozenSet<string>.Empty, []);

    public IReadOnlyList<string> For(string binding) => Bindings.Contains(binding) ? Files : [];
}

public interface IImageBindingFinder
{
    ImageBindingChoices Find(PrefabDocument document, string? assetModule = null);
}

/// <summary>
/// Finds bindings on Code Widgets that render as a placeholder, because only those show a loose image file.
/// Mods name the attribute themselves, so every attribute that the game's own widgets do not declare counts.
/// </summary>
public sealed class ImageBindingFinder(IBannerlordWidgetReflectionService reflection, IAssetCatalog assets) : IImageBindingFinder
{
    public ImageBindingChoices Find(PrefabDocument document, string? assetModule = null)
    {
        var bindings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Collect(document.RootNode, reflection.TryGetWidgetBaseType(out var widget) ? widget : null, bindings);
        if (bindings.Count == 0) return ImageBindingChoices.None;
        return new(bindings, assets.ForPrefab(document.SourcePath, assetModule).ListModuleImages());
    }

    private void Collect(PrefabNode node, Type? widget, HashSet<string> bindings)
    {
        if (node is FallbackNode && !reflection.TryGetWidgetType(node.Name, out _))
            foreach (var (name, value) in node.Attributes)
                // Dotted names are commands, parameters and layout settings.
                if (value.Length > 1 && value[0] == '@' && !name.Contains('.') &&
                    widget?.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase) is null)
                    bindings.Add(value[1..]);
        foreach (var child in node.Children) Collect(child, widget, bindings);
    }
}
