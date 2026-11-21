using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// JSON-only protocol records shared by the isolated Mod worker and callers.
/// These records deliberately contain paths and scalar evidence only; they do
/// not expose an assembly, Godot object, or Mod implementation type to the
/// simulator core.
/// </summary>
public sealed record ModWorkerInput(
    string? SnapshotDirectory = null,
    string? SnapshotManifestPath = null,
    string? ModId = null,
    string? TargetGameVersion = null,
    string? Seed = null,
    string? BuildManifestPath = null,
    string? ReplayPath = null,
    IReadOnlyList<string>? RequestedPaths = null,
    IReadOnlyList<ModWorkerAccessAttempt>? AccessAttempts = null,
    IReadOnlyList<ModWorkerWriteAttempt>? WriteAttempts = null,
    string? RequestedDllPath = null,
    string? RequestedPckPath = null,
    string? CanonicalProfilePath = null,
    string? ProfileId = null,
    string? ProfileDigest = null,
    string? SnapshotManifestSha256 = null,
    IReadOnlyList<string>? DependencyClosure = null,
    string? WorkerIdentity = null,
    string? AdapterIdentity = null,
    string? CollectorIdentity = null,
    string? RuntimeCompatibilityEvidencePath = null,
    string? WriteRoot = null,
    string? PreflightReportPath = null,
    string? RepairedCopyReportPath = null,
    string? RepairedCopyPath = null,
    bool RequirePreflight = false,
    string? ModVersion = null,
    string? Scenario = null,
    string? Configuration = null);

public sealed record ModWorkerAccessAttempt(string? Operation = null, string? Path = null);
public sealed record ModWorkerWriteAttempt(string? Operation = null, string? Path = null);

public enum ModWorkerErrorCode
{
    MissingFile,
    InvalidFormat,
    UnsupportedVersion,
    DependencyMissing,
    PathEscape,
    AccessBlocked,
    WriteBlocked,
    RuntimeFailure,
    EnvironmentBlocked
}

public sealed record ModWorkerError(
    ModWorkerErrorCode Code,
    string Path,
    string Message,
    bool BlocksContinuation = true)
{
    public string StableCode => Code switch
    {
        ModWorkerErrorCode.MissingFile => "MOD-W001",
        ModWorkerErrorCode.InvalidFormat => "MOD-W002",
        ModWorkerErrorCode.UnsupportedVersion => "MOD-W003",
        ModWorkerErrorCode.DependencyMissing => "MOD-W004",
        ModWorkerErrorCode.PathEscape => "MOD-W005",
        ModWorkerErrorCode.AccessBlocked => "MOD-W006",
        ModWorkerErrorCode.WriteBlocked => "MOD-W007",
        ModWorkerErrorCode.RuntimeFailure => "MOD-W008",
        ModWorkerErrorCode.EnvironmentBlocked => "MOD-W009",
        _ => "MOD-W999"
    };

    public string StableSummary => string.Join('|', StableCode, Path, BlocksContinuation ? "blocking" : "non-blocking", Message);
}

public sealed record ModWorkerFileEvidence(
    string ModId,
    string RelativePath,
    string Kind,
    long Length,
    string Sha256);

public sealed record ModWorkerAssemblyEvidence(
    string ModId,
    string RelativePath,
    string AssemblyName,
    string? AssemblyVersion,
    string ModuleVersionId);

public sealed record ModWorkerAssemblyCandidateEvidence(
    string ModId,
    string RelativePath,
    string AssemblyName,
    string? AssemblyVersion,
    string ModuleVersionId,
    string? DeclaredGameVersion,
    string Selection,
    string SelectionReason);

public sealed record ModWorkerDiscoverySummary(
    string Schema,
    string TargetGameVersion,
    string ModId,
    IReadOnlyList<string> DependencyClosure,
    IReadOnlyList<ModWorkerFileEvidence> Files,
    IReadOnlyList<ModWorkerAssemblyEvidence> Assemblies,
    IReadOnlyList<ModWorkerAssemblyCandidateEvidence> AssemblyCandidates,
    IReadOnlyList<string> PckFiles,
    IReadOnlyList<string> Errors,
    string Digest,
    GodotNativeApiDependencyPredictionV1? GodotApiDependencies = null);

public sealed record ModWorkerIsolationEvidence(
    bool WorkerProcess,
    bool CoreLoadedModAssembly,
    bool WorkshopEnumerationAllowed,
    bool FormalSaveAccessAllowed,
    bool FormalSettingsAccessAllowed,
    bool FormalGameDataAccessAllowed,
    int BlockedAccessAttempts,
    int BlockedWriteAttempts,
    int ModRegistrationCount,
    int HarmonyPatchCount,
    int TemporaryFileCount,
    bool AssemblyLoadContextUnloaded);

public sealed record ModWorkerProfileLineageV1(
    string ProfileId,
    string ProfileDigest,
    string TargetGameVersion,
    string GameCommit,
    long MainAssemblyHash,
    string SnapshotId,
    string SnapshotContentSha256,
    string SnapshotManifestSha256,
    IReadOnlyList<string> DependencyClosure,
    string Worker,
    string Adapter,
    string Collector)
{
    public string Schema { get; init; } = "canonical-profile-lineage/v1";
}

public sealed record ModWorkerFailureEvidenceV1(
    string Status,
    string StableErrorCode,
    string InputDigest,
    string InputPath,
    string RunManifestPath,
    string InputSummaryPath);

/// <summary>Profile-bound preflight evidence handed to the isolated worker.</summary>
public sealed record ModWorkerPreflightLineageV1(
    string Schema,
    string Outcome,
    string StableCode,
    string ReportDigest,
    string ProfileId,
    string ProfileDigest,
    string ModId,
    string SourceAssemblySha256,
    string? RepairedAssemblySha256,
    string? RecoveryPointer,
    bool OriginalBytesPreserved)
{
    public const string SchemaName = "mod-worker-preflight-lineage/v1";
}

/// <summary>Deterministic dependency resolution evidence for a worker run.</summary>
public sealed record ModWorkerResolutionLineageV1(
    string Schema,
    string ProfileId,
    string ProfileDigest,
    string ModId,
    IReadOnlyList<string> DependencyClosure,
    IReadOnlyList<string> LoadOrder,
    IReadOnlyList<string> SelectedVariants,
    string ResolutionDigest)
{
    public const string SchemaName = "mod-worker-resolution-lineage/v1";
}

/// <summary>Collector identity and observed discovery digest for one run.</summary>
public sealed record ModWorkerCollectorLineageV1(
    string Schema,
    string ProfileId,
    string ProfileDigest,
    string Worker,
    string Adapter,
    string Collector,
    string DiscoverySchema,
    string? DiscoveryDigest,
    string InputDigest)
{
    public const string SchemaName = "mod-worker-collector-lineage/v1";
}

public sealed record ModWorkerRunManifest(
    string Schema,
    string RunId,
    int ProcessId,
    string StartedUtc,
    string FinishedUtc,
    string Status,
    int ExitCode,
    string TargetGameVersion,
    string? Seed,
    string SnapshotId,
    string SnapshotContentSha256,
    string ModId,
    string? BuildId,
    string? BuildContentKey,
    string? ReplayPath,
    string? ReplaySha256,
    string InputDigest,
    ModWorkerDiscoverySummary? Discovery,
    ModWorkerIsolationEvidence Isolation,
    IReadOnlyList<ModWorkerError> Errors,
    IReadOnlyList<string> Outputs)
{
    public string? ProfileId { get; init; }
    public string? ProfileDigest { get; init; }
    public string? SnapshotManifestSha256 { get; init; }
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public string WorkerIdentity { get; init; } = "mod-worker-run/v1";
    public string AdapterIdentity { get; init; } = "native-run/v1";
    public string CollectorIdentity { get; init; } = "mod-worker-discovery/v1";
    public string Outcome { get; init; } = "RuntimeFailure";
    public string? StableErrorCode { get; init; }
    public ModWorkerProfileLineageV1? ProfileLineage { get; init; }
    public string InputPath { get; init; } = "";
    public ModWorkerFailureEvidenceV1? FailureEvidence { get; init; }
    public ModWorkerPreflightLineageV1? PreflightLineage { get; init; }
    public ModWorkerResolutionLineageV1? ResolutionLineage { get; init; }
    public ModWorkerCollectorLineageV1? CollectorLineage { get; init; }
    public string? RuntimeCompatibilityEvidencePath { get; init; }
    public string? RuntimeCompatibilityEvidenceId { get; init; }
    public string? ModVersion { get; init; }
    public string? Scenario { get; init; }
    public string? Configuration { get; init; }
}

public static class ModWorkerJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    static ModWorkerJson()
    {
        Options.Converters.Add(new JsonStringEnumConverter());
    }
}
