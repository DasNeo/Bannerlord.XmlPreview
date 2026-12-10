namespace Bannerlord.XmlPreview.Interfaces;

public interface IBannerlordInstallationIndex
{
    BannerlordInstallationSnapshot GetSnapshot(string installRoot);

    Task<BannerlordInstallationSnapshot> GetSnapshotAsync(
        string installRoot,
        CancellationToken cancellationToken = default);

    void Invalidate();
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
