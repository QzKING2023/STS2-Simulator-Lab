using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// Inventory of <c>GodotSharp</c> types and members adapted by
/// <c>OfflineSearchHarness</c> (<c>HeadlessGodot</c>) for advisory static
/// dependency prediction.
/// </summary>
public static class HeadlessGodotAdaptationCatalog
{
    public static IReadOnlySet<string> AdaptedTypes { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "Godot.GodotObject",
        "Godot.RefCounted",
        "Godot.StringName",
        "Godot.NodePath",
        "Godot.OS",
        "Godot.ProjectSettings",
        "Godot.FileAccess",
        "Godot.DirAccess",
        "Godot.ResourceLoader",
        "Godot.Time",
        "Godot.Engine",
        "Godot.GD",
        "Godot.StringExtensions",
        "Godot.Bridge.ScriptManagerBridge",
        "Godot.Logger",
        "Godot.Callable",
        "Godot.ResourceFormatLoader",
        "Godot.RandomNumberGenerator",
        "Godot.Timer",
        "Godot.Node",
        "Godot.Resource",
        "Godot.Font",
        "Godot.FontVariation",
        "Godot.FontFile",
    };

    public static IReadOnlySet<string> AdaptedMembers { get; } = BuildAdaptedMembers();

    private static HashSet<string> BuildAdaptedMembers()
    {
        var members = new HashSet<string>(StringComparer.Ordinal);

        void Add(string typeName, params string[] memberNames)
        {
            foreach (var memberName in memberNames)
                members.Add($"{typeName}.{memberName}");
        }

        Add("Godot.GodotObject", ".cctor", ".ctor", "Dispose", "HasMeta", "SetMeta", "RemoveMeta");
        Add("Godot.RefCounted", ".cctor", ".ctor");
        Add("Godot.StringName", ".ctor", "ToString", "get_IsEmpty", "Equals", "op_Equality", "op_Inequality", "op_Implicit", "GetHashCode", "Dispose");
        Add("Godot.NodePath", ".ctor", "ToString", "get_IsEmpty", "Equals", "op_Equality", "op_Inequality", "op_Implicit", "GetHashCode", "Dispose");
        Add("Godot.OS",
            ".cctor", "GetUserDataDir", "GetDataDir", "GetConfigDir", "GetCacheDir", "GetTempDir",
            "GetExecutablePath", "IsDebugBuild", "GetCmdlineArgs", "GetCmdlineUserArgs", "GetName",
            "HasFeature", "AddLogger", "RemoveLogger", "GetKeycodeString", "FindKeycodeFromString",
            "GetProcessId", "IsProcessRunning", "GetMainThreadId", "GetThreadCallerId",
            "ShellOpen", "ShellShowInFileManager");
        Add("Godot.ProjectSettings",
            ".cctor", "GlobalizePath", "LocalizePath", "HasSetting", "GetSetting", "SetSetting", "LoadResourcePack");
        Add("Godot.FileAccess",
            ".cctor", "Open", "GetOpenError", "FileExists", "GetFileAsString", "GetFileAsBytes",
            "GetAsText", "GetLine", "GetBuffer", "GetLength", "GetPosition", "Seek", "SeekEnd",
            "EofReached", "IsOpen", "GetPath", "GetPathAbsolute", "GetError", "StoreString",
            "StoreLine", "StoreBuffer", "Store8", "Get8", "Flush", "Close");
        Add("Godot.DirAccess",
            ".cctor", "Open", "GetOpenError", "DirExistsAbsolute", "MakeDirAbsolute", "MakeDirRecursiveAbsolute",
            "GetFilesAt", "GetDirectoriesAt", "RenameAbsolute", "RemoveAbsolute",
            "ListDirBegin", "GetNext", "CurrentIsDir", "ListDirEnd", "GetFiles", "GetDirectories",
            "GetCurrentDir", "ChangeDir", "MakeDir", "MakeDirRecursive", "FileExists", "DirExists",
            "Rename", "Remove", "GetIncludeNavigational", "SetIncludeNavigational",
            "get_IncludeNavigational", "set_IncludeNavigational",
            "GetIncludeHidden", "SetIncludeHidden", "get_IncludeHidden", "set_IncludeHidden");
        Add("Godot.ResourceLoader",
            ".cctor", "Exists", "Load", "ListDirectory", "AddResourceFormatLoader",
            "RemoveResourceFormatLoader", "LoadThreadedRequest", "LoadThreadedGetStatus", "LoadThreadedGet");
        Add("Godot.Time", ".cctor", "GetTicksMsec", "GetTicksUsec", "GetUnixTimeFromSystem");
        Add("Godot.Engine", ".cctor", "GetMainLoop", "GetProcessFrames", "HasSingleton", "GetSingleton");
        Add("Godot.GD", "Load", "Print", "PrintRich", "PrintRaw", "PrintErr", "PushError", "PushWarning", "PrintS", "PrintT", "RandRange");
        Add("Godot.StringExtensions", "SimplifyPath", "GetFile");
        Add("Godot.Bridge.ScriptManagerBridge", "LookupScriptsInAssembly");
        Add("Godot.Logger", ".cctor", ".ctor");
        Add("Godot.Callable", ".ctor", "From", "get_Target", "get_Method", "CallDeferred");
        Add("Godot.ResourceFormatLoader", ".cctor", ".ctor");
        Add("Godot.RandomNumberGenerator",
            ".cctor", ".ctor", "Randomize", "SetSeed", "GetSeed", "get_Seed", "set_Seed",
            "SetState", "GetState", "get_State", "set_State", "Randi", "Randf", "RandiRange", "RandfRange");
        Add("Godot.Timer",
            ".cctor", ".ctor",
            "SetWaitTime", "GetWaitTime", "get_WaitTime", "set_WaitTime",
            "SetOneShot", "IsOneShot", "get_OneShot", "set_OneShot",
            "SetAutostart", "HasAutostart", "get_Autostart", "set_Autostart",
            "SetPaused", "IsPaused", "get_Paused", "set_Paused",
            "SetIgnoreTimeScale", "IsIgnoringTimeScale", "get_IgnoreTimeScale", "set_IgnoreTimeScale",
            "IsStopped", "GetTimeLeft", "get_TimeLeft",
            "SetTimerProcessCallback", "GetTimerProcessCallback", "get_ProcessCallback", "set_ProcessCallback",
            "Start", "Stop", "add_Timeout", "remove_Timeout");
        Add("Godot.Node", ".cctor", "AddChild", "QueueFree");
        Add("Godot.Resource", ".cctor", ".ctor", "GetPath", "SetPath", "get_ResourcePath", "set_ResourcePath", "SetPathCache", "TakeOverPath");
        Add("Godot.Font", ".cctor", ".ctor", "SetFallbacks", "set_Fallbacks");
        Add("Godot.FontVariation", ".cctor", ".ctor", "GetBaseFont", "SetBaseFont", "get_BaseFont", "set_BaseFont");
        Add("Godot.FontFile", ".cctor", ".ctor", "LoadDynamicFont", "SetAllowSystemFallback", "IsAllowSystemFallback", "get_AllowSystemFallback", "set_AllowSystemFallback");

        return members;
    }
}

/// <summary>
/// Advisory static prediction of <c>GodotSharp</c> APIs referenced by one or
/// more Mod assemblies compared against <see cref="HeadlessGodotAdaptationCatalog"/>.
/// Intended for diagnostic reporting only and never blocks loading or execution.
/// </summary>
public sealed record GodotNativeApiDependencyPredictionV1
{
    public const string SchemaName = "godot-native-api-prediction/v1";

    public static GodotNativeApiDependencyPredictionV1 Empty { get; } = new();

    public string Schema { get; init; } = SchemaName;
    public bool AdvisoryOnly { get; init; } = true;
    public IReadOnlyList<string> ReferencedTypes { get; init; } = [];
    public IReadOnlyList<string> ReferencedMembers { get; init; } = [];
    public IReadOnlyList<string> AdaptedTypes { get; init; } = [];
    public IReadOnlyList<string> PotentialUnadaptedTypes { get; init; } = [];
    public IReadOnlyList<string> AdaptedMembers { get; init; } = [];
    public IReadOnlyList<string> PotentialUnadaptedApis { get; init; } = [];
}

/// <summary>
/// Scans PE/CLI metadata with <see cref="MetadataReader"/> without loading
/// target Mod assemblies or executing static constructors.
/// </summary>
public static class GodotNativeApiDependencyPredictor
{
    public static GodotNativeApiDependencyPredictionV1 AnalyzeMetadata(
        MetadataReader reader,
        IReadOnlySet<string>? adaptedMembers = null,
        IReadOnlySet<string>? adaptedTypes = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var referencedTypes = new HashSet<string>(StringComparer.Ordinal);
        var referencedMembers = new HashSet<string>(StringComparer.Ordinal);
        CollectReferences(reader, referencedTypes, referencedMembers);
        return BuildPrediction(
            referencedTypes,
            referencedMembers,
            adaptedMembers ?? HeadlessGodotAdaptationCatalog.AdaptedMembers,
            adaptedTypes ?? HeadlessGodotAdaptationCatalog.AdaptedTypes);
    }

    public static GodotNativeApiDependencyPredictionV1 AnalyzeAssembly(
        Stream peStream,
        IReadOnlySet<string>? adaptedMembers = null,
        IReadOnlySet<string>? adaptedTypes = null)
    {
        ArgumentNullException.ThrowIfNull(peStream);
        using var pe = new PEReader(peStream, PEStreamOptions.LeaveOpen);
        if (!pe.HasMetadata)
            throw new BadImageFormatException("Assembly has no CLI metadata.");
        return AnalyzeMetadata(pe.GetMetadataReader(), adaptedMembers, adaptedTypes);
    }

    public static GodotNativeApiDependencyPredictionV1 AnalyzeAssembly(
        string assemblyPath,
        IReadOnlySet<string>? adaptedMembers = null,
        IReadOnlySet<string>? adaptedTypes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);
        using var stream = new FileStream(
            assemblyPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            1024 * 1024,
            FileOptions.SequentialScan);
        return AnalyzeAssembly(stream, adaptedMembers, adaptedTypes);
    }

    public static GodotNativeApiDependencyPredictionV1 AnalyzeAssemblies(
        IEnumerable<string> assemblyPaths,
        IReadOnlySet<string>? adaptedMembers = null,
        IReadOnlySet<string>? adaptedTypes = null)
    {
        ArgumentNullException.ThrowIfNull(assemblyPaths);
        var referencedTypes = new HashSet<string>(StringComparer.Ordinal);
        var referencedMembers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assemblyPath in assemblyPaths)
        {
            if (string.IsNullOrWhiteSpace(assemblyPath))
                continue;
            using var stream = new FileStream(
                assemblyPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                1024 * 1024,
                FileOptions.SequentialScan);
            using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
            if (!pe.HasMetadata)
                throw new BadImageFormatException($"Assembly has no CLI metadata: {assemblyPath}");
            CollectReferences(pe.GetMetadataReader(), referencedTypes, referencedMembers);
        }

        return BuildPrediction(
            referencedTypes,
            referencedMembers,
            adaptedMembers ?? HeadlessGodotAdaptationCatalog.AdaptedMembers,
            adaptedTypes ?? HeadlessGodotAdaptationCatalog.AdaptedTypes);
    }

    private static void CollectReferences(
        MetadataReader reader,
        HashSet<string> referencedTypes,
        HashSet<string> referencedMembers)
    {
        foreach (var memberHandle in reader.MemberReferences)
        {
            var memberRef = reader.GetMemberReference(memberHandle);
            var fullTypeName = ResolveParentGodotTypeName(reader, memberRef.Parent);
            if (fullTypeName is null)
                continue;

            var memberName = reader.GetString(memberRef.Name);
            if (string.IsNullOrEmpty(memberName))
                continue;

            referencedTypes.Add(fullTypeName);
            referencedMembers.Add($"{fullTypeName}.{memberName}");
        }
    }

    private static string? ResolveParentGodotTypeName(MetadataReader reader, EntityHandle parent)
    {
        if (parent.Kind == HandleKind.TypeReference)
            return ResolveTypeReference(reader, (TypeReferenceHandle)parent);

        if (parent.Kind == HandleKind.TypeSpecification)
        {
            var spec = reader.GetTypeSpecification((TypeSpecificationHandle)parent);
            var blob = reader.GetBlobReader(spec.Signature);
            if (blob.RemainingBytes > 0 && blob.ReadByte() == (byte)SignatureTypeCode.GenericTypeInstance)
            {
                if (blob.RemainingBytes > 0)
                {
                    _ = blob.ReadByte();
                    var typeHandle = blob.ReadTypeHandle();
                    if (typeHandle.Kind == HandleKind.TypeReference)
                        return ResolveTypeReference(reader, (TypeReferenceHandle)typeHandle);
                }
            }
        }

        return null;
    }

    private static string? ResolveTypeReference(MetadataReader reader, TypeReferenceHandle handle)
    {
        var typeChain = new Stack<string>();
        var current = reader.GetTypeReference(handle);
        while (true)
        {
            var typeName = StripGenericArity(reader.GetString(current.Name));
            if (!string.IsNullOrEmpty(typeName))
                typeChain.Push(typeName);
            if (current.ResolutionScope.Kind != HandleKind.TypeReference)
                break;
            current = reader.GetTypeReference((TypeReferenceHandle)current.ResolutionScope);
        }

        if (typeChain.Count == 0)
            return null;

        var ns = reader.GetString(current.Namespace);
        var isGodotSharpAssembly = false;
        if (current.ResolutionScope.Kind == HandleKind.AssemblyReference)
        {
            var asmRef = reader.GetAssemblyReference((AssemblyReferenceHandle)current.ResolutionScope);
            var asmName = reader.GetString(asmRef.Name);
            isGodotSharpAssembly = string.Equals(asmName, "GodotSharp", StringComparison.OrdinalIgnoreCase);
        }

        var isGodotNamespace = string.Equals(ns, "Godot", StringComparison.Ordinal)
            || ns.StartsWith("Godot.", StringComparison.Ordinal);

        if (!isGodotSharpAssembly && !isGodotNamespace)
            return null;

        var joinedTypes = string.Join("+", typeChain);
        return string.IsNullOrEmpty(ns) ? joinedTypes : $"{ns}.{joinedTypes}";
    }

    private static string StripGenericArity(string typeName)
    {
        var backtickIndex = typeName.IndexOf('`');
        return backtickIndex >= 0 ? typeName[..backtickIndex] : typeName;
    }

    private static GodotNativeApiDependencyPredictionV1 BuildPrediction(
        HashSet<string> referencedTypes,
        HashSet<string> referencedMembers,
        IReadOnlySet<string> adaptedMembersCatalog,
        IReadOnlySet<string> adaptedTypesCatalog)
    {
        var sortedTypes = referencedTypes.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var sortedMembers = referencedMembers.OrderBy(x => x, StringComparer.Ordinal).ToArray();

        return new GodotNativeApiDependencyPredictionV1
        {
            AdvisoryOnly = true,
            ReferencedTypes = sortedTypes,
            ReferencedMembers = sortedMembers,
            AdaptedTypes = sortedTypes.Where(adaptedTypesCatalog.Contains).ToArray(),
            PotentialUnadaptedTypes = sortedTypes.Where(t => !adaptedTypesCatalog.Contains(t)).ToArray(),
            AdaptedMembers = sortedMembers.Where(adaptedMembersCatalog.Contains).ToArray(),
            PotentialUnadaptedApis = sortedMembers.Where(m => !adaptedMembersCatalog.Contains(m)).ToArray(),
        };
    }
}
