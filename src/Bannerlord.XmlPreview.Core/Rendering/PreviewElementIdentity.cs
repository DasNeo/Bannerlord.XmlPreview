namespace Bannerlord.XmlPreview.Rendering;

/// <summary>One generated list row: the Expanded Path of its list and the row's <c>__key</c>.</summary>
public readonly record struct PreviewRow(string ListPath, string Key);

/// <summary>Names a rendered widget independently of its WPF element, so it can be found again after a reload.</summary>
/// <param name="Rows">The rows that generated the widget, outermost list first.</param>
public sealed record PreviewElementIdentity(string ExpandedPath, IReadOnlyList<PreviewRow> Rows)
{
    public bool Equals(PreviewElementIdentity? other) =>
        other is not null && ExpandedPath == other.ExpandedPath && Rows.SequenceEqual(other.Rows);

    public override int GetHashCode() => HashCode.Combine(ExpandedPath, Rows.Count);
}

/// <summary>The unresolved values that decided a widget's own visibility, after behaviors and Widget States were applied.</summary>
public sealed record VisibilityInputs(string? IsVisible, string? IsHidden);
