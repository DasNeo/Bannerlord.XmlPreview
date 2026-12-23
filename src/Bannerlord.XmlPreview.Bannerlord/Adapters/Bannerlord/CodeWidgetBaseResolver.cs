using Bannerlord.XmlPreview.Interfaces;
using Bannerlord.XmlPreview.Models;
using System.Collections.Immutable;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Bannerlord.XmlPreview.Adapters.Bannerlord;

/// <summary>Finds what a mod's widget class derives from, without loading or running the mod's assembly.</summary>
public interface ICodeWidgetBaseResolver
{
    /// <summary>True when the name is a mod class derived from a Gauntlet widget and all mods defining it agree on its base.</summary>
    bool TryResolve(string widgetName, out CodeWidgetBase result);
}

/// <param name="RenderBase">Standard type the preview renders instead, or null when the class must keep its placeholder.</param>
/// <param name="GameType">Nearest ancestor shipped with the game. It can be more derived than <paramref name="RenderBase"/>.</param>
/// <param name="BaseTypes">Simple names of all ancestors, nearest first.</param>
public sealed record CodeWidgetBase(string? RenderBase, string GameType, ImmutableArray<string> BaseTypes);

/// <summary>Reads assembly metadata as data. Mod assemblies never enter a load context.</summary>
public sealed class CodeWidgetBaseResolver(IAppSettingsService settings, IBannerlordInstallationIndex installationIndex) : ICodeWidgetBaseResolver
{
    private const string BaseTypes = "TaleWorlds.GauntletUI.BaseTypes.";
    private const string RootWidget = BaseTypes + "Widget";
    private const int MaximumDepth = 64;

    /// <summary>Bases whose standard rendering is meaningful alone. Widget and BrushWidget subclasses may draw everything themselves.</summary>
    private static readonly ImmutableDictionary<string, string> RenderableBases = new[]
    {
        BaseTypes + "ScrollablePanel", BaseTypes + "ListPanel", "TaleWorlds.GauntletUI.BrushListPanel", BaseTypes + "GridWidget",
        BaseTypes + "ButtonWidget", BaseTypes + "TextWidget", BaseTypes + "RichTextWidget", BaseTypes + "EditableTextWidget",
        BaseTypes + "ScrollbarWidget"
    }.ToImmutableDictionary(name => name, SimpleName, StringComparer.Ordinal);

    public static IEnumerable<string> RenderableBaseNames => RenderableBases.Values.Order(StringComparer.Ordinal);

    private readonly object _sync = new();
    private readonly AssemblyCache _assemblies = new();
    private MetadataIndex? _index;

    public bool TryResolve(string widgetName, out CodeWidgetBase result)
    {
        result = null!;
        // Names of included prefabs, such as Standard.Window, are never class names.
        if (widgetName.Contains('.')) return false;
        var installation = installationIndex.GetSnapshot(Path.GetFullPath(settings.BannerlordInstallRoot));
        CodeWidgetBase? found;
        lock (_sync)
        {
            if (!ReferenceEquals(_index?.Installation, installation)) _index = new(installation, _assemblies);
            found = _index.Resolve(widgetName);
        }
        result = found!;
        return found is not null;
    }

    private static string SimpleName(string fullName) => fullName[(fullName.LastIndexOfAny(['.', '+']) + 1)..];

    /// <param name="BaseAssembly">Name of the assembly that holds the base type, or null for the declaring assembly itself.</param>
    private sealed record TypeEntry(AssemblyEntry Assembly, string FullName, string? BaseAssembly, string? BaseName);

    private sealed record AssemblyEntry(string Name, string Path, bool Trusted)
    {
        public Dictionary<string, TypeEntry> Types { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Keeps the types of unchanged files, because every reload in the app rebuilds the index.</summary>
    private sealed class AssemblyCache
    {
        private readonly Dictionary<(string Path, bool Trusted), (DateTime Written, long Length, AssemblyEntry Assembly)> _entries = [];

        public AssemblyEntry? Read(string path, bool trusted)
        {
            var file = new FileInfo(path);
            if (!file.Exists) return null;
            var (written, length) = (file.LastWriteTimeUtc, file.Length);
            if (_entries.TryGetValue((path, trusted), out var entry) && entry.Written == written && entry.Length == length) return entry.Assembly;
            // Unreadable files are tried again, since a build may still be writing them.
            if (MetadataIndex.Read(path, trusted) is not { } assembly) return null;
            _entries[(path, trusted)] = (written, length, assembly);
            return assembly;
        }
    }

    private sealed class MetadataIndex
    {
        private readonly AssemblyCache _cache;
        private readonly Dictionary<string, string> _gamePaths = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AssemblyEntry?> _gameAssemblies = new(StringComparer.OrdinalIgnoreCase);
        private readonly ILookup<string, AssemblyEntry> _modAssemblies;
        private readonly ILookup<string, TypeEntry> _modTypes;
        private readonly Dictionary<string, CodeWidgetBase?> _results = new(StringComparer.Ordinal);

        public BannerlordInstallationSnapshot Installation { get; }

        public MetadataIndex(BannerlordInstallationSnapshot installation, AssemblyCache cache)
        {
            _cache = cache;
            using var timing = PreviewDiagnostics.MeasureCurrentPhase("CodeWidgetBaseResolver.BuildIndex.Total");
            Installation = installation;
            var mods = new List<AssemblyEntry>();
            foreach (var path in installation.AssemblyFiles)
            {
                // Game assemblies are read only when a mod type refers to them.
                if (BannerlordWidgetMetadataTrust.IsTrustedAssemblyPath(installation.InstallRoot, path))
                    _gamePaths.TryAdd(Path.GetFileNameWithoutExtension(path), path);
                else if (cache.Read(path, false) is { } assembly) mods.Add(assembly);
            }
            _modAssemblies = mods.ToLookup(a => a.Name, StringComparer.OrdinalIgnoreCase);
            _modTypes = mods.SelectMany(a => a.Types.Values).ToLookup(t => SimpleName(t.FullName), StringComparer.Ordinal);
        }

        public CodeWidgetBase? Resolve(string name)
        {
            if (_results.TryGetValue(name, out var cached)) return cached;
            CodeWidgetBase? result = null;
            foreach (var candidate in _modTypes[name].Select(Walk).OfType<CodeWidgetBase>())
            {
                // Which mod's class the game would use depends on the active mods, so a disagreement stays unresolved.
                if (result is not null && (result.RenderBase != candidate.RenderBase || result.GameType != candidate.GameType))
                {
                    result = null;
                    break;
                }
                result ??= candidate;
            }
            return _results[name] = result;
        }

        private CodeWidgetBase? Walk(TypeEntry type)
        {
            var ancestors = ImmutableArray.CreateBuilder<string>();
            string? gameType = null, renderBase = null;
            for (var depth = 0; depth < MaximumDepth; depth++)
            {
                if (Base(type) is not { } parent) return null;
                type = parent;
                ancestors.Add(SimpleName(type.FullName));
                if (!type.Assembly.Trusted) continue;
                gameType ??= SimpleName(type.FullName);
                renderBase ??= RenderableBases.GetValueOrDefault(type.FullName);
                if (type.FullName == RootWidget) return new(renderBase, gameType, ancestors.ToImmutable());
            }
            return null;
        }

        private TypeEntry? Base(TypeEntry type)
        {
            if (type.BaseName is null) return null;
            if (type.BaseAssembly is null) return type.Assembly.Types.GetValueOrDefault(type.BaseName);
            // Mods sometimes ship copies of game assemblies; the game's own copy wins.
            if (GameAssembly(type.BaseAssembly) is { } game) return game.Types.GetValueOrDefault(type.BaseName);
            if (type.Assembly.Trusted) return null;
            var directory = Path.GetDirectoryName(type.Assembly.Path);
            return _modAssemblies[type.BaseAssembly]
                .OrderByDescending(a => string.Equals(Path.GetDirectoryName(a.Path), directory, StringComparison.OrdinalIgnoreCase))
                .Select(a => a.Types.GetValueOrDefault(type.BaseName)).FirstOrDefault(t => t is not null);
        }

        private AssemblyEntry? GameAssembly(string name)
        {
            if (_gameAssemblies.TryGetValue(name, out var assembly)) return assembly;
            return _gameAssemblies[name] = _gamePaths.TryGetValue(name, out var path) ? _cache.Read(path, true) : null;
        }

        internal static AssemblyEntry? Read(string path, bool trusted)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var image = new PEReader(stream, PEStreamOptions.PrefetchMetadata);
                if (!image.HasMetadata) return null;
                var reader = image.GetMetadataReader();
                if (!reader.IsAssembly) return null;
                var assembly = new AssemblyEntry(reader.GetString(reader.GetAssemblyDefinition().Name), path, trusted);
                foreach (var handle in reader.TypeDefinitions)
                {
                    var definition = reader.GetTypeDefinition(handle);
                    var fullName = FullName(reader, handle);
                    var (baseAssembly, baseName) = BaseOf(reader, definition.BaseType);
                    assembly.Types.TryAdd(fullName, new(assembly, fullName, baseAssembly, baseName));
                }
                return assembly;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or BadImageFormatException or InvalidOperationException)
            {
                // Native, damaged or locked files define no known widget; their classes keep the placeholder.
                return null;
            }
        }

        private static (string? Assembly, string? Name) BaseOf(MetadataReader reader, EntityHandle handle)
        {
            if (handle.IsNil) return default;
            if (handle.Kind == HandleKind.TypeDefinition) return (null, FullName(reader, (TypeDefinitionHandle)handle));
            // A constructed generic base (TypeSpecification) is never a standard widget and stays unresolved.
            if (handle.Kind != HandleKind.TypeReference) return default;
            var reference = reader.GetTypeReference((TypeReferenceHandle)handle);
            var name = Qualified(reader, reference.Namespace, reference.Name);
            for (var depth = 0; reference.ResolutionScope.Kind == HandleKind.TypeReference && depth < MaximumDepth; depth++)
            {
                reference = reader.GetTypeReference((TypeReferenceHandle)reference.ResolutionScope);
                name = Qualified(reader, reference.Namespace, reference.Name) + "+" + name;
            }
            return reference.ResolutionScope.Kind == HandleKind.AssemblyReference
                ? (reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope).Name), name)
                : default;
        }

        private static string FullName(MetadataReader reader, TypeDefinitionHandle handle)
        {
            var definition = reader.GetTypeDefinition(handle);
            var name = Qualified(reader, definition.Namespace, definition.Name);
            for (var depth = 0; !definition.GetDeclaringType().IsNil && depth < MaximumDepth; depth++)
            {
                definition = reader.GetTypeDefinition(definition.GetDeclaringType());
                name = Qualified(reader, definition.Namespace, definition.Name) + "+" + name;
            }
            return name;
        }

        private static string Qualified(MetadataReader reader, StringHandle space, StringHandle name) =>
            space.IsNil ? reader.GetString(name) : reader.GetString(space) + "." + reader.GetString(name);
    }
}
