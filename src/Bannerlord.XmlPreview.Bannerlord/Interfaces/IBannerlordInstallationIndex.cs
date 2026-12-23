namespace Bannerlord.XmlPreview.Interfaces;

public interface IBannerlordInstallationIndex
{
    BannerlordInstallationSnapshot GetSnapshot(string installRoot);

    Task<BannerlordInstallationSnapshot> GetSnapshotAsync(
        string installRoot,
        CancellationToken cancellationToken = default);

    void Invalidate();

    /// <summary>
    /// Layers the module folder that contains the prefab over the installation, when that folder lies outside it.
    /// Any other prefab removes the layer again. Returns true when the snapshot changed, so callers can drop derived caches.
    /// </summary>
    bool SelectModuleFor(string installRoot, string prefabPath);
}

public sealed record BannerlordInstallationSnapshot(
    string InstallRoot,
    IReadOnlyList<string> PrefabFiles,
    IReadOnlyList<string> BrushFiles,
    IReadOnlyList<string> SpriteDataFiles,
    IReadOnlyList<string> AssemblyFiles)
{
    public IReadOnlyList<BannerlordModule> Modules { get; init; } = [];

    /// <summary>One line per module directory layered over the installation that replaced a module with the same Id.</summary>
    public IReadOnlyList<string> OverlayNotes { get; init; } = [];
}

public sealed record BannerlordModule(string Id, string Directory, IReadOnlyList<string> Dependencies,
    IReadOnlyList<string> Packages, string? MetadataError = null);
