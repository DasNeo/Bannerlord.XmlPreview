using Bannerlord.XmlPreview.Core.Abstractions;
using Bannerlord.XmlPreview.Models;
using Bannerlord.XmlPreview.Models.Nodes;

namespace Bannerlord.XmlPreview.Rendering;

public sealed partial class PrefabRenderContext
{
    /// <summary>
    /// Generates values for bindings without data and reports them. Bindings inside the item template of a
    /// Preview Scenario list are checked per list item, because each item supplies its own binding scope.
    /// </summary>
    public void EnsureBindings(PrefabDocument document)
    {
        // The desktop app's generated demo rows keep the per-document report.
        if (_regressionOptions is null)
        {
            EnsureBindings(document.BindingKeys);
            return;
        }

        var provided = new HashSet<string>(_runBindings.Keys, StringComparer.OrdinalIgnoreCase);
        var documentKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lists = new List<ListBindingScope>();
        var scenarioLists = _previewData.TemplateItems.ToDictionary(p => p.Key,
            p => (IReadOnlyList<IReadOnlyDictionary<string, string>>)p.Value.Select(row => (IReadOnlyDictionary<string, string>)row).ToArray(), StringComparer.Ordinal);
        CollectBindingScopes(document.RootNode, documentKeys, lists, scenarioLists);
        EnsureBindings(document.BindingKeys.Where(documentKeys.Contains));
        foreach (var key in document.BindingKeys)
            _runBindings.TryAdd(key, HumanizeBindingKey(key));
        foreach (var list in lists)
            ReportListItems(list, [], [], provided, document.BindingKeys);
    }

    private sealed record ListBindingScope(string Path, IReadOnlyList<IReadOnlyDictionary<string, string>> Items,
        HashSet<string> OwnKeys, HashSet<string> AllKeys, List<ListBindingScope> Nested);

    private static void CollectBindingScopes(PrefabNode node, HashSet<string> keys, List<ListBindingScope> lists,
        IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>> scenarioLists, HashSet<string>? allKeys = null)
    {
        foreach (var value in node.Attributes.Values.Concat(node.VisualDefinition?.States.Values.SelectMany(s => s.Values) ?? []))
            if (value is { Length: > 1 } && value[0] == '@')
            {
                keys.Add(value[1..]);
                allKeys?.Add(value[1..]);
            }

        foreach (var child in node.Children)
        {
            if (child is ItemTemplateNode && scenarioLists.TryGetValue(PreviewDataSnapshot.Path(node), out var items))
            {
                var list = new ListBindingScope(PreviewDataSnapshot.Path(node), items,
                    new(StringComparer.OrdinalIgnoreCase), new(StringComparer.OrdinalIgnoreCase), []);
                CollectBindingScopes(child, list.OwnKeys, list.Nested, scenarioLists, list.AllKeys);
                allKeys?.UnionWith(list.AllKeys);
                lists.Add(list);
            }
            else
            {
                CollectBindingScopes(child, keys, lists, scenarioLists, allKeys);
            }
        }
    }

    // Mirrors ResolveBinding: inner item scopes first, then enclosing items, then run bindings.
    private void ReportListItems(ListBindingScope list, IReadOnlyList<IReadOnlyDictionary<string, string>> enclosingScopes,
        IReadOnlyList<(string Path, string Key)> enclosingItems, HashSet<string> provided, IReadOnlySet<string> documentKeys)
    {
        for (var index = 0; index < list.Items.Count; index++)
        {
            var item = list.Items[index];
            var itemKey = item.GetValueOrDefault("__key", index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var chain = enclosingItems.Append((list.Path, itemKey)).ToArray();
            var scopes = enclosingScopes.Append(item).ToArray();
            var selector = ItemSelector(chain);
            foreach (var key in list.OwnKeys.Order(StringComparer.OrdinalIgnoreCase))
                if (!scopes.Any(scope => ContainsKeyIgnoreCase(scope, key)) && !provided.Contains(key))
                    _diagnostics.Add($"{selector}: Binding '@{key}' had no list item value. Preview generated '{HumanizeBindingKey(key)}'.");
            foreach (var field in item.Keys.Where(k => k != "__key").Order(StringComparer.OrdinalIgnoreCase))
                if (!list.AllKeys.Contains(field) && !documentKeys.Contains(field))
                    _diagnostics.Add($"{selector}: List item field '{field}' matches no binding in the item template or anywhere in the prefab.");
            foreach (var nested in list.Nested)
                ReportListItems(nested, scopes, chain, provided, documentKeys);
        }
    }

    private static bool ContainsKeyIgnoreCase(IReadOnlyDictionary<string, string> scope, string key) =>
        scope.ContainsKey(key) || scope.Keys.Any(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>The generated row as a Widget States selector: each list's ItemTemplate segment carries the row key.</summary>
    internal static string ItemSelector(IReadOnlyList<(string Path, string Key)> chain)
    {
        var selector = "";
        var consumed = "";
        foreach (var (path, key) in chain)
        {
            var template = path + " > ItemTemplate";
            selector += (template.StartsWith(consumed, StringComparison.Ordinal) ? template[consumed.Length..] : template) + $"[Key={key}]";
            consumed = template;
        }
        return selector;
    }
}
