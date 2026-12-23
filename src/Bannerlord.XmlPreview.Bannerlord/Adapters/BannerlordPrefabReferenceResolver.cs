using Bannerlord.XmlPreview.Core.Abstractions;
using Bannerlord.XmlPreview.Interfaces;
using System.IO;

namespace Bannerlord.XmlPreview.Adapters.Bannerlord;

public sealed class BannerlordPrefabReferenceResolver : IPrefabReferenceResolver
{
    private readonly IAppSettingsService _appSettingsService;
    private readonly IBannerlordInstallationIndex _installationIndex;
    private readonly object _sync = new();
    private string? _indexedInstallRoot;
    private Dictionary<string, List<PrefabReferenceCandidate>> _index = new(StringComparer.OrdinalIgnoreCase);
    public void Invalidate() { lock (_sync) { _indexedInstallRoot = null; _index.Clear(); } }

    public BannerlordPrefabReferenceResolver(
        IAppSettingsService appSettingsService,
        IBannerlordInstallationIndex installationIndex)
    {
        _appSettingsService = appSettingsService;
        _installationIndex = installationIndex;
    }

    public string GetPrefabIdentity(string sourcePrefabPath)
    {
        var source = Path.GetFullPath(sourcePrefabPath);
        var relative = Path.GetRelativePath(_appSettingsService.BannerlordInstallRoot, source);
        if (IsOutside(relative))
        {
            // The same name as in the installation, so scenarios keep working once the module is installed or captured by the CLI.
            if (FindModule(Modules, source) is { } module)
                return global::Bannerlord.XmlPreview.Models.StableWidgetId.CanonicalPrefab(
                    "Modules/" + module.Id + "/" + Path.GetRelativePath(module.Directory, source));
            relative = ExternalIdentity(source);
        }
        return global::Bannerlord.XmlPreview.Models.StableWidgetId.CanonicalPrefab(relative);
    }

    public string? GetFormerPrefabIdentity(string sourcePrefabPath)
    {
        var source = Path.GetFullPath(sourcePrefabPath);
        return IsOutside(Path.GetRelativePath(_appSettingsService.BannerlordInstallRoot, source)) && FindModule(Modules, source) is not null
            ? global::Bannerlord.XmlPreview.Models.StableWidgetId.CanonicalPrefab(ExternalIdentity(source)) : null;
    }

    private IReadOnlyList<BannerlordModule> Modules => _installationIndex.GetSnapshot(Path.GetFullPath(_appSettingsService.BannerlordInstallRoot)).Modules;

    private static bool IsOutside(string relative) =>
        relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative);

    private static BannerlordModule? FindModule(IReadOnlyList<BannerlordModule> modules, string path) => modules.FirstOrDefault(module =>
        path.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(module.Directory)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

    private static string ExternalIdentity(string source)
    {
        var location = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source.ToLowerInvariant())))[..16];
        return "external/" + location + "/" + Path.GetFileName(source);
    }

    public PrefabReferenceResolveResult Resolve(string sourcePrefabPath, string referenceName)
    {
        if (string.IsNullOrWhiteSpace(sourcePrefabPath) ||
            string.IsNullOrWhiteSpace(referenceName))
        {
            return new PrefabReferenceResolveResult(
                referenceName,
                null,
                Array.Empty<string>(),
                PrefabReferenceResolveKind.NotFound);
        }

        var sibling = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(sourcePrefabPath))!, referenceName + ".xml");
        if (!referenceName.Contains('/') && !referenceName.Contains('\\') && File.Exists(sibling))
            return new(referenceName, sibling, [sibling], PrefabReferenceResolveKind.SameDirectory);
        var candidates = GetCandidates(referenceName);
        if (candidates.Count == 0)
        {
            return new PrefabReferenceResolveResult(
                referenceName,
                null,
                Array.Empty<string>(),
                PrefabReferenceResolveKind.NotFound);
        }

        var sourceDirectory = Path.GetDirectoryName(Path.GetFullPath(sourcePrefabPath)) ?? string.Empty;
        var sameDirectoryMatches = candidates
            .Where(candidate => string.Equals(candidate.DirectoryPath, sourceDirectory, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (sameDirectoryMatches.Length == 1)
        {
            return CreateResult(referenceName, sameDirectoryMatches[0].FullPath, candidates, PrefabReferenceResolveKind.SameDirectory);
        }

        var sourceModuleRoot = TryGetModuleRoot(Modules, sourcePrefabPath);
        if (!string.IsNullOrWhiteSpace(sourceModuleRoot))
        {
            var sameModuleMatches = candidates
                .Where(candidate => string.Equals(candidate.ModuleRootPath, sourceModuleRoot, StringComparison.OrdinalIgnoreCase))
                .OrderBy(candidate => GetRelativeDirectoryDistance(sourceDirectory, candidate.DirectoryPath))
                .ThenBy(candidate => candidate.FullPath, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (sameModuleMatches.Length == 1)
            {
                return CreateResult(referenceName, sameModuleMatches[0].FullPath, candidates, PrefabReferenceResolveKind.SameModule);
            }

            if (sameModuleMatches.Length > 1)
            {
                return CreateResult(referenceName, sameModuleMatches[0].FullPath, candidates, PrefabReferenceResolveKind.Heuristic);
            }
        }

        if (candidates.Count == 1)
        {
            return CreateResult(referenceName, candidates[0].FullPath, candidates, PrefabReferenceResolveKind.UniqueGlobal);
        }

        var heuristicMatch = candidates
            .OrderBy(candidate => GetRelativeDirectoryDistance(sourceDirectory, candidate.DirectoryPath))
            .ThenBy(candidate => candidate.FullPath, StringComparer.OrdinalIgnoreCase)
            .First();

        return CreateResult(referenceName, heuristicMatch.FullPath, candidates, PrefabReferenceResolveKind.Heuristic);
    }

    private static PrefabReferenceResolveResult CreateResult(
        string referenceName,
        string? resolvedPath,
        IEnumerable<PrefabReferenceCandidate> candidates,
        PrefabReferenceResolveKind kind)
    {
        return new PrefabReferenceResolveResult(
            referenceName,
            resolvedPath,
            candidates
                .Select(candidate => candidate.FullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            kind);
    }

    private IReadOnlyList<PrefabReferenceCandidate> GetCandidates(string referenceName)
    {
        EnsureIndex();
        return _index.TryGetValue(referenceName, out var candidates)
            ? candidates
            : Array.Empty<PrefabReferenceCandidate>();
    }

    private void EnsureIndex()
    {
        var installRoot = Path.GetFullPath(_appSettingsService.BannerlordInstallRoot);
        lock (_sync)
        {
            if (string.Equals(_indexedInstallRoot, installRoot, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var installation = _installationIndex.GetSnapshot(installRoot);
            _index = BuildIndex(installation.PrefabFiles, installation.Modules);
            _indexedInstallRoot = installRoot;
        }
    }

    private static Dictionary<string, List<PrefabReferenceCandidate>> BuildIndex(
        IEnumerable<string> prefabFiles,
        IReadOnlyList<BannerlordModule> modules)
    {
        var index = new Dictionary<string, List<PrefabReferenceCandidate>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in prefabFiles)
        {
            var normalizedPath = Path.GetFullPath(file);
            var referenceName = Path.GetFileNameWithoutExtension(normalizedPath);
            if (string.IsNullOrWhiteSpace(referenceName))
            {
                continue;
            }

            var candidate = new PrefabReferenceCandidate(
                normalizedPath,
                Path.GetDirectoryName(normalizedPath) ?? string.Empty,
                TryGetModuleRoot(modules, normalizedPath) ?? string.Empty);

            if (!index.TryGetValue(referenceName, out var candidates))
            {
                candidates = [];
                index[referenceName] = candidates;
            }

            candidates.Add(candidate);
        }

        return index;
    }

    private static string? TryGetModuleRoot(IReadOnlyList<BannerlordModule> modules, string path)
    {
        var normalizedPath = Path.GetFullPath(path);
        if (FindModule(modules, normalizedPath) is { } module) return module.Directory;
        var pathParts = normalizedPath.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        var modulesIndex = Array.FindIndex(
            pathParts,
            part => string.Equals(part, "Modules", StringComparison.OrdinalIgnoreCase));
        if (modulesIndex < 0 || modulesIndex + 1 >= pathParts.Length)
        {
            return null;
        }

        return Path.Combine(pathParts.Take(modulesIndex + 2).ToArray());
    }

    private static int GetRelativeDirectoryDistance(string sourceDirectory, string targetDirectory)
    {
        try
        {
            var relative = Path.GetRelativePath(sourceDirectory, targetDirectory);
            return relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries).Length;
        }
        catch
        {
            return int.MaxValue;
        }
    }

    private sealed record PrefabReferenceCandidate(
        string FullPath,
        string DirectoryPath,
        string ModuleRootPath);
}
