using Bannerlord.XmlPreview.Adapters.Bannerlord;
using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using System.IO;

namespace Bannerlord.XmlPreview.Services;

public sealed class BannerlordInstallationIndex(IReadOnlyList<string>? moduleOverlays = null) : IBannerlordInstallationIndex
{
    private readonly IReadOnlyList<string> _moduleOverlays = (moduleOverlays ?? []).Select(Path.GetFullPath).ToArray();
    private readonly object _sync = new();
    private string? _prefabModule;
    private string? _indexedRoot;
    private Task<BannerlordInstallationSnapshot>? _snapshotTask;

    public BannerlordInstallationSnapshot GetSnapshot(string installRoot)
    {
        return GetOrCreateSnapshotTask(installRoot).GetAwaiter().GetResult();
    }

    public Task<BannerlordInstallationSnapshot> GetSnapshotAsync(
        string installRoot,
        CancellationToken cancellationToken = default)
    {
        return GetOrCreateSnapshotTask(installRoot).WaitAsync(cancellationToken);
    }

    public void Invalidate()
    {
        lock (_sync)
        {
            _indexedRoot = null;
            _snapshotTask = null;
        }
    }

    public bool SelectModuleFor(string installRoot, string prefabPath)
    {
        var module = FindExternalModule(installRoot, prefabPath);
        lock (_sync)
        {
            if (string.Equals(_prefabModule, module, StringComparison.OrdinalIgnoreCase)) return false;
            _prefabModule = module;
            _indexedRoot = null;
            _snapshotTask = null;
            return true;
        }
    }

    private static string? FindExternalModule(string installRoot, string prefabPath)
    {
        var installedModules = Path.Combine(Path.GetFullPath(installRoot), "Modules") + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(prefabPath);
        if (path.StartsWith(installedModules, StringComparison.OrdinalIgnoreCase)) return null;
        var directory = Path.GetDirectoryName(path);
        while (directory is not null && !File.Exists(Path.Combine(directory, "SubModule.xml"))) directory = Path.GetDirectoryName(directory);
        // A copy of a shipped module must not replace the one whose assemblies describe the game's widgets.
        return directory is null || BannerlordWidgetMetadataTrust.IsShippedModule(ModuleAssetOrder.Read(directory).Id) ? null : directory;
    }

    private Task<BannerlordInstallationSnapshot> GetOrCreateSnapshotTask(string installRoot)
    {
        var normalizedRoot = Path.GetFullPath(installRoot);
        lock (_sync)
        {
            if (_snapshotTask is { IsFaulted: false, IsCanceled: false } &&
                string.Equals(_indexedRoot, normalizedRoot, StringComparison.OrdinalIgnoreCase))
                return _snapshotTask;

            _indexedRoot = normalizedRoot;
            var prefabModule = _prefabModule;
            _snapshotTask = Task.Run(() => BuildSnapshot(normalizedRoot, _moduleOverlays, prefabModule));
            return _snapshotTask;
        }
    }

    private static BannerlordInstallationSnapshot BuildSnapshot(string installRoot, IReadOnlyList<string> overlays, string? prefabModule)
    {
        using var timing = PreviewDiagnostics.MeasureCurrentPhase(
            "BannerlordInstallationIndex.BuildSnapshot.Total");

        var prefabFiles = new List<string>();
        var brushFiles = new List<string>();
        var spriteDataFiles = new List<string>();
        var assemblyFiles = new List<string>();
        var modules = new List<BannerlordModule>();
        var modulesPath = Path.Combine(installRoot, "Modules");

        AddFiles(
            Path.Combine(installRoot, "bin", "Win64_Shipping_Client"),
            "*.dll",
            SearchOption.TopDirectoryOnly,
            assemblyFiles);

        var notes = new List<string>();
        var layered = LayerModules(modulesPath, prefabModule is null ? overlays : [.. overlays, prefabModule], notes);
        if (prefabModule is not null && notes.Count == 0)
            notes.Add($"Module '{layered[^1].Id}' is not installed and was loaded from '{prefabModule}'.");
        foreach (var module in layered)
        {
            var modulePath = module.Directory;
            modules.Add(module);
            {
                AddFiles(
                    Path.Combine(modulePath, "GUI", "Prefabs"),
                    "*.xml",
                    SearchOption.AllDirectories,
                    prefabFiles);
                AddFiles(
                    Path.Combine(modulePath, "GUI", "Brushes"),
                    "*.xml",
                    SearchOption.AllDirectories,
                    brushFiles);
                AddFiles(
                    Path.Combine(modulePath, "bin", "Win64_Shipping_Client"),
                    "*.dll",
                    SearchOption.TopDirectoryOnly,
                    assemblyFiles);

                // LauncherGUI is a separate atlas namespace and reuses game sprite names.
                AddFiles(Path.Combine(modulePath, "GUI"), "*SpriteData.xml",
                    SearchOption.AllDirectories, spriteDataFiles);
            }
        }

        return new BannerlordInstallationSnapshot(
            installRoot,
            NormalizeAndSort(prefabFiles),
            NormalizeAndSort(brushFiles),
            NormalizeAndSort(spriteDataFiles),
            NormalizeAndSort(assemblyFiles)) { Modules = modules.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToArray(), OverlayNotes = notes };
    }

    /// <summary>
    /// Installed modules, then overlay module directories in order. An overlay replaces any earlier module with the
    /// same Id (installed or an earlier overlay), so the later source wins and the replaced copy takes no part in lookup.
    /// </summary>
    private static List<BannerlordModule> LayerModules(string modulesPath, IReadOnlyList<string> overlays, List<string> notes)
    {
        var layered = new List<BannerlordModule>();
        if (Directory.Exists(modulesPath))
            layered.AddRange(Directory.EnumerateDirectories(modulesPath).Select(ModuleAssetOrder.Read));
        foreach (var overlay in overlays)
        {
            if (!File.Exists(Path.Combine(overlay, "SubModule.xml")))
                throw new DirectoryNotFoundException($"Module directory '{overlay}' has no SubModule.xml.");
            var module = ModuleAssetOrder.Read(overlay);
            var replaced = layered.FindIndex(m => m.Id.Equals(module.Id, StringComparison.OrdinalIgnoreCase));
            if (replaced >= 0)
            {
                notes.Add($"Module '{module.Id}' from '{overlay}' replaces '{layered[replaced].Directory}'.");
                layered.RemoveAt(replaced);
            }
            layered.Add(module);
        }
        return layered;
    }

    private static void AddFiles(
        string directory,
        string pattern,
        SearchOption searchOption,
        ICollection<string> target)
    {
        if (!Directory.Exists(directory)) return;

        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, pattern, searchOption))
                target.Add(file);
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (IOException)
        {
        }
    }

    private static IReadOnlyList<string> NormalizeAndSort(IEnumerable<string> paths)
    {
        return paths
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
