namespace Bannerlord.XmlPreview.Rendering;

/// <summary>
/// A Widget States selector that names generated list rows by their Preview Scenario <c>__key</c>:
/// <c>Window &gt; … &gt; ListPanel &gt; ItemTemplate[Key=b] &gt; RowButton</c>. Lists inside lists repeat the segment.
/// </summary>
public sealed record RowSelector(string Selector, string ExpandedPath, IReadOnlyList<(string ListPath, string Key)> Rows)
{
    private const string Separator = " > ";
    private const string KeyedTemplate = "ItemTemplate[Key=";

    /// <summary>Parses a selector. Returns false for a selector without row keys, which applies to every row.</summary>
    public static bool TryParse(string selector, out RowSelector row)
    {
        row = null!;
        if (!selector.Contains(KeyedTemplate, StringComparison.Ordinal)) return false;
        var segments = selector.Split(Separator);
        var path = new List<string>();
        var rows = new List<(string ListPath, string Key)>();
        foreach (var segment in segments)
        {
            if (segment.StartsWith(KeyedTemplate, StringComparison.Ordinal) && segment.EndsWith(']'))
            {
                var key = segment[KeyedTemplate.Length..^1];
                if (key.Length == 0 || path.Count == 0) throw new ArgumentException("Row selector segments need a list and a nonempty key: " + selector);
                rows.Add((string.Join(Separator, path), key));
                path.Add("ItemTemplate");
            }
            else path.Add(segment);
        }
        row = new(selector, string.Join(Separator, path), rows);
        return true;
    }

    /// <summary>True when every row this selector names is part of the current (outer-to-inner) row chain.</summary>
    public bool Matches(IReadOnlyList<(string ListPath, string Key)> chain) =>
        Rows.All(row => chain.Any(current => current.ListPath == row.ListPath && current.Key == row.Key));
}
