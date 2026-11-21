using System.Text.Json;
using System.Text.Json.Serialization;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core;

/// <summary>
/// Evidence-shaped input for the isolated Mod-worker community projection.
/// The adapter consumes protocol records only; it never loads a Mod assembly
/// or copies bytes from the worker output directory.
/// </summary>
public sealed record ModWorkerDiagnosticInputV1
{
    public ModWorkerRunManifest Manifest { get; init; } = null!;
    public string? ModVersion { get; init; }
    public string? Scenario { get; init; }
    public string? Configuration { get; init; }
    public string? CollectorSchema { get; init; }
    public string? StableErrorCode { get; init; }
    public IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> EvidenceReferences { get; init; } = [];
    public IReadOnlyList<CommunityDiagnosticTraceEventV1> Trace { get; init; } = [];

    [JsonIgnore]
    public string? SourceRunDirectory { get; init; }

    [JsonIgnore]
    public IReadOnlyList<string> RawArtifactReferences { get; init; } = [];

    [JsonIgnore]
    public IReadOnlyDictionary<string, string> UnapprovedFields { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>
/// Translates the existing Mod-worker discovery/preflight/resolution/failure
/// manifest into the shared community diagnostic vocabulary.
/// </summary>
public static class ModWorkerDiagnosticBundleAdapter
{
    private static readonly JsonSerializerOptions ReadOptions = CreateReadOptions();
    private static readonly HashSet<string> EvidenceFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "profile.json", "run-manifest.json", "summary.json", "trace.jsonl", "final-state.json",
        "result.json", "reproduction.json", "failure.json", "discovery.json", "preflight.json",
        "resolution.json", "isolation.json", "evidence.json",
    };

    public static CommunityDiagnosticBundleV1 Project(ModWorkerDiagnosticInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var manifest = input.Manifest ?? throw new ArgumentException("Mod-worker run manifest is required.", nameof(input));
        var lineage = RequireProfileLineage(manifest);
        var errors = manifest.Errors ?? [];
        var classification = ResolveClassification(manifest, errors);
        var stopReason = StopReasonFor(classification);
        var stableErrorCode = ResolveStableErrorCode(input, manifest, errors, classification);
        var discovery = manifest.Discovery;
        var resolution = manifest.ResolutionLineage;
        var preflight = manifest.PreflightLineage;
        var isolation = manifest.Isolation;
        var closure = ResolveDependencyClosure(manifest, lineage, discovery);

        var trace = BuildTrace(input, manifest, errors, classification, stableErrorCode, discovery, preflight, resolution, isolation);
        var references = BuildEvidenceReferences(input.EvidenceReferences, manifest, errors, discovery, preflight, resolution, isolation);
        var projection = new CommunityDiagnosticProjectionInputV1
        {
            Profile = ToProfile(manifest, lineage),
            Lineage = new CommunityDiagnosticLineageV1
            {
                GameInput = "mod-worker-input/v1",
                Snapshot = "mod-worker-snapshot/v1",
                Worker = FirstNonEmpty(manifest.WorkerIdentity, lineage.Worker, "mod-worker-run/v1"),
                Adapter = FirstNonEmpty(manifest.AdapterIdentity, lineage.Adapter, "mod-worker-adapter/v1"),
                Collector = FirstNonEmpty(manifest.CollectorIdentity, lineage.Collector, "mod-worker-discovery/v1"),
                CollectorSchema = FirstNonEmpty(input.CollectorSchema, manifest.CollectorLineage?.DiscoverySchema, discovery?.Schema),
            },
            Mod = new CommunityDiagnosticModMetadataV1
            {
                ModId = FirstNonEmpty(manifest.ModId, "redacted-mod"),
                ModVersion = FirstNonEmpty(input.ModVersion, "unknown"),
                DependencyClosure = closure,
                RuntimeCompatibility = manifest.RuntimeCompatibilityEvidenceId,
            },
            Reproduction = new CommunityDiagnosticReproductionV1
            {
                RunId = FirstNonEmpty(manifest.RunId, "mod-worker-run"),
                Seed = FirstNonEmpty(manifest.Seed, "mod-worker-seed"),
                Scenario = FirstNonEmpty(input.Scenario, "mod-worker"),
                Configuration = FirstNonEmpty(input.Configuration, "offline;mod-worker"),
                InputDigest = manifest.InputDigest,
            },
            RunKind = ResolveRunKind(manifest, classification),
            Classification = classification,
            StopReason = stopReason,
            NativeTerminal = CommunityDiagnosticTerminalV1.None,
            StableErrorCode = stableErrorCode,
            EvidenceReferences = references,
            Trace = trace,
            SourceRunDirectory = input.SourceRunDirectory,
            RawArtifactReferences = input.RawArtifactReferences,
            UnapprovedFields = input.UnapprovedFields,
        };

        var bundle = CommunityDiagnosticBundleProjector.Project(projection);
        if (classification is CommunityDiagnosticClassificationV1.Unsupported
                or CommunityDiagnosticClassificationV1.RuntimeFailure
                or CommunityDiagnosticClassificationV1.EnvironmentBlocked
            && string.IsNullOrWhiteSpace(bundle.StableErrorCode))
        {
            bundle = CommunityDiagnosticBundleProjector.Project(projection with
            {
                StableErrorCode = FallbackErrorCode(classification),
            });
        }
        return bundle;
    }

    /// <summary>
    /// Reads the producer-shaped run manifest and filenames from a worker
    /// directory. File contents other than the manifest are never copied into
    /// the bundle; non-allowlisted files are counted as excluded artifacts.
    /// </summary>
    public static CommunityDiagnosticBundleV1 ExportDirectory(string runDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runDirectory);
        var root = Path.GetFullPath(runDirectory);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);

        var manifestPath = Path.Combine(root, "run-manifest.json");
        if (!File.Exists(manifestPath)) throw new FileNotFoundException("Mod-worker run manifest is missing.", manifestPath);
        var manifest = JsonSerializer.Deserialize<ModWorkerRunManifest>(File.ReadAllText(manifestPath), ReadOptions)
            ?? throw new InvalidOperationException("Mod-worker run manifest is empty.");

        var selected = Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetFileName(path))
            .Where(name => EvidenceFiles.Contains(name))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var references = selected.Select(name => new CommunityDiagnosticEvidenceReferenceV1(EvidenceKindFor(name), name)).ToArray();
        var artifacts = Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(path => !EvidenceFiles.Contains(path))
            .ToArray();

        var summaryPath = Path.Combine(root, "input-summary.json");
        var summary = File.Exists(summaryPath) ? File.ReadAllText(summaryPath) : null;
        return Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = manifest,
            Scenario = ReadStringProperty(summary, "scenario"),
            Configuration = ReadStringProperty(summary, "configuration"),
            ModVersion = ReadStringProperty(summary, "modVersion"),
            EvidenceReferences = references,
            SourceRunDirectory = root,
            RawArtifactReferences = artifacts,
        });
    }

    private static ModWorkerProfileLineageV1 RequireProfileLineage(ModWorkerRunManifest manifest)
    {
        var lineage = manifest.ProfileLineage;
        if (lineage is null
            || string.IsNullOrWhiteSpace(lineage.ProfileId)
            || string.IsNullOrWhiteSpace(lineage.TargetGameVersion)
            || string.IsNullOrWhiteSpace(lineage.SnapshotId)
            || string.IsNullOrWhiteSpace(lineage.Worker)
            || string.IsNullOrWhiteSpace(lineage.Adapter)
            || string.IsNullOrWhiteSpace(lineage.Collector))
            throw new ArgumentException("A profile-bound Mod-worker run with producer lineage is required.", nameof(manifest));

        if (!string.IsNullOrWhiteSpace(manifest.ProfileId)
            && !string.Equals(manifest.ProfileId, lineage.ProfileId, StringComparison.Ordinal))
            throw new ArgumentException("Mod-worker manifest and profile lineage IDs disagree.", nameof(manifest));
        if (!string.IsNullOrWhiteSpace(manifest.TargetGameVersion)
            && !string.Equals(manifest.TargetGameVersion, lineage.TargetGameVersion, StringComparison.Ordinal))
            throw new ArgumentException("Mod-worker manifest and profile lineage target versions disagree.", nameof(manifest));
        if (!string.IsNullOrWhiteSpace(manifest.SnapshotId)
            && !string.Equals(manifest.SnapshotId, lineage.SnapshotId, StringComparison.Ordinal))
            throw new ArgumentException("Mod-worker manifest and profile lineage snapshots disagree.", nameof(manifest));
        return lineage;
    }

    private static CommunityDiagnosticProfileV1 ToProfile(ModWorkerRunManifest manifest, ModWorkerProfileLineageV1 lineage) => new()
    {
        ProfileId = lineage.ProfileId,
        ProfileDigest = FirstNonEmpty(manifest.ProfileDigest, lineage.ProfileDigest),
        TargetGameVersion = lineage.TargetGameVersion,
        GameCommit = lineage.GameCommit,
        MainAssemblyHash = lineage.MainAssemblyHash,
        SnapshotId = lineage.SnapshotId,
        SnapshotContentSha256 = lineage.SnapshotContentSha256,
        SnapshotManifestSha256 = FirstNonEmpty(manifest.SnapshotManifestSha256, lineage.SnapshotManifestSha256),
        AdapterVersion = manifest.AdapterIdentity,
    };

    private static IReadOnlyList<string> ResolveDependencyClosure(
        ModWorkerRunManifest manifest,
        ModWorkerProfileLineageV1 lineage,
        ModWorkerDiscoverySummary? discovery)
    {
        var closure = manifest.DependencyClosure is { Count: > 0 }
            ? manifest.DependencyClosure
            : lineage.DependencyClosure is { Count: > 0 }
                ? lineage.DependencyClosure
                : discovery?.DependencyClosure ?? [];
        return closure.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToArray();
    }

    private static CommunityDiagnosticClassificationV1 ResolveClassification(
        ModWorkerRunManifest manifest,
        IReadOnlyList<ModWorkerError> errors)
    {
        var outcome = manifest.Outcome?.Trim() ?? "";
        if (errors.Count == 0 && (outcome.Equals("PASS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(manifest.Status, "succeeded", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(outcome)))
            return CommunityDiagnosticClassificationV1.Pass;
        if (outcome.Equals("Unsupported", StringComparison.OrdinalIgnoreCase)
            || outcome.Equals("UNSUPPORTED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(manifest.PreflightLineage?.Outcome, "Unsupported", StringComparison.OrdinalIgnoreCase)
            || string.Equals(manifest.PreflightLineage?.Outcome, "Blocked", StringComparison.OrdinalIgnoreCase)
            || errors.Any(x => x.Code is ModWorkerErrorCode.UnsupportedVersion or ModWorkerErrorCode.DependencyMissing))
            return CommunityDiagnosticClassificationV1.Unsupported;
        if (outcome.Equals("EnvironmentBlocked", StringComparison.OrdinalIgnoreCase)
            || string.Equals(manifest.Status, "blocked", StringComparison.OrdinalIgnoreCase)
            || errors.Any(x => x.Code is ModWorkerErrorCode.AccessBlocked or ModWorkerErrorCode.WriteBlocked or ModWorkerErrorCode.EnvironmentBlocked))
            return CommunityDiagnosticClassificationV1.EnvironmentBlocked;
        if (outcome.Equals("Partial", StringComparison.OrdinalIgnoreCase)) return CommunityDiagnosticClassificationV1.Partial;
        if (outcome.Equals("Unrun", StringComparison.OrdinalIgnoreCase)) return CommunityDiagnosticClassificationV1.Unrun;
        if (outcome.Equals("RuntimeFailure", StringComparison.OrdinalIgnoreCase)
            || string.Equals(manifest.Status, "failed", StringComparison.OrdinalIgnoreCase)
            || errors.Count > 0)
            return CommunityDiagnosticClassificationV1.RuntimeFailure;
        return CommunityDiagnosticClassificationV1.Unrun;
    }

    private static CommunityDiagnosticStopReasonV1 StopReasonFor(CommunityDiagnosticClassificationV1 classification) => classification switch
    {
        CommunityDiagnosticClassificationV1.Pass => CommunityDiagnosticStopReasonV1.Completed,
        CommunityDiagnosticClassificationV1.Unsupported => CommunityDiagnosticStopReasonV1.Unsupported,
        CommunityDiagnosticClassificationV1.EnvironmentBlocked => CommunityDiagnosticStopReasonV1.EnvironmentBlocked,
        CommunityDiagnosticClassificationV1.RuntimeFailure => CommunityDiagnosticStopReasonV1.RuntimeFailure,
        CommunityDiagnosticClassificationV1.Unrun => CommunityDiagnosticStopReasonV1.Unrun,
        _ => CommunityDiagnosticStopReasonV1.None,
    };

    private static CommunityDiagnosticRunKindV1 ResolveRunKind(
        ModWorkerRunManifest manifest,
        CommunityDiagnosticClassificationV1 classification) =>
        !string.IsNullOrWhiteSpace(manifest.ReplayPath)
            ? CommunityDiagnosticRunKindV1.Replay
            : classification is not CommunityDiagnosticClassificationV1.Pass
                ? CommunityDiagnosticRunKindV1.Failure
                : CommunityDiagnosticRunKindV1.Primary;

    private static string? ResolveStableErrorCode(
        ModWorkerDiagnosticInputV1 input,
        ModWorkerRunManifest manifest,
        IReadOnlyList<ModWorkerError> errors,
        CommunityDiagnosticClassificationV1 classification)
    {
        var candidate = FirstNonEmpty(
            input.StableErrorCode,
            manifest.StableErrorCode,
            classification == CommunityDiagnosticClassificationV1.Unsupported ? manifest.PreflightLineage?.StableCode : null,
            errors.OrderBy(x => x.StableCode, StringComparer.Ordinal).ThenBy(x => x.Path, StringComparer.Ordinal).Select(x => x.StableCode).FirstOrDefault());
        return string.IsNullOrWhiteSpace(candidate) && classification is CommunityDiagnosticClassificationV1.Unsupported
                or CommunityDiagnosticClassificationV1.RuntimeFailure
                or CommunityDiagnosticClassificationV1.EnvironmentBlocked
            ? FallbackErrorCode(classification)
            : candidate;
    }

    private static IReadOnlyList<CommunityDiagnosticTraceEventV1> BuildTrace(
        ModWorkerDiagnosticInputV1 input,
        ModWorkerRunManifest manifest,
        IReadOnlyList<ModWorkerError> errors,
        CommunityDiagnosticClassificationV1 classification,
        string? stableErrorCode,
        ModWorkerDiscoverySummary? discovery,
        ModWorkerPreflightLineageV1? preflight,
        ModWorkerResolutionLineageV1? resolution,
        ModWorkerIsolationEvidence isolation)
    {
        var trace = (input.Trace ?? []).Where(x => x is not null).ToList();
        var sequence = trace.Count == 0 ? 0 : trace.Max(x => x.Sequence) + 1;
        if (discovery is not null)
            trace.Add(new(sequence++, "discovery", "mod-worker-discovery", SafeOptional(discovery.Digest),
                $"files={discovery.Files?.Count ?? 0};assemblies={discovery.Assemblies?.Count ?? 0};pck={discovery.PckFiles?.Count ?? 0};dependencies={discovery.DependencyClosure?.Count ?? 0}"));
        if (preflight is not null)
            trace.Add(new(sequence++, "preflight", "mod-worker-preflight", SafeOptional(preflight.StableCode),
                $"outcome={preflight.Outcome};reportDigest={preflight.ReportDigest};originalBytesPreserved={preflight.OriginalBytesPreserved};repaired={(preflight.RepairedAssemblySha256 is not null)}"));
        if (resolution is not null)
            trace.Add(new(sequence++, "resolution", "mod-worker-resolution", SafeOptional(resolution.ResolutionDigest),
                $"dependencies={resolution.DependencyClosure?.Count ?? 0};loadOrder={resolution.LoadOrder?.Count ?? 0};variants={resolution.SelectedVariants?.Count ?? 0}"));

        var isolationCode = isolation.BlockedWriteAttempts > 0
            ? "MOD-W007"
            : isolation.BlockedAccessAttempts > 0 ? "MOD-W006" : null;
        trace.Add(new(sequence++, "boundary", "mod-worker-isolation", isolationCode,
            $"workerProcess={isolation.WorkerProcess};coreLoadedModAssembly={isolation.CoreLoadedModAssembly};workshopEnumerationAllowed={isolation.WorkshopEnumerationAllowed};formalStoreAccess={isolation.FormalSaveAccessAllowed};formalSettingsAccess={isolation.FormalSettingsAccessAllowed};formalGameDataAccess={isolation.FormalGameDataAccessAllowed};blockedAccessAttempts={isolation.BlockedAccessAttempts};blockedWriteAttempts={isolation.BlockedWriteAttempts};registrations={isolation.ModRegistrationCount};harmonyPatches={isolation.HarmonyPatchCount};temporaryFiles={isolation.TemporaryFileCount};assemblyLoadContextUnloaded={isolation.AssemblyLoadContextUnloaded}"));

        foreach (var error in errors.OrderBy(x => x.StableCode, StringComparer.Ordinal).ThenBy(x => x.Path, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal))
        {
            var kind = error.Code switch
            {
                ModWorkerErrorCode.UnsupportedVersion or ModWorkerErrorCode.DependencyMissing => "unsupported",
                ModWorkerErrorCode.AccessBlocked or ModWorkerErrorCode.WriteBlocked or ModWorkerErrorCode.EnvironmentBlocked => "environment",
                _ => "failure",
            };
            var summary = $"{error.Code}: {error.Message}";
            if (!CommunityDiagnosticBundleSafety.IsSafeScalar(summary)) summary = $"{error.Code} worker error";
            trace.Add(new(sequence++, kind, "mod-worker-error", error.StableCode, summary));
        }
        if (trace.Count == 0 && classification is CommunityDiagnosticClassificationV1.Unsupported
                or CommunityDiagnosticClassificationV1.RuntimeFailure
                or CommunityDiagnosticClassificationV1.EnvironmentBlocked)
            trace.Add(new(sequence, TraceKindFor(classification), "mod-worker", stableErrorCode, "worker outcome"));
        return trace;
    }

    private static IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> BuildEvidenceReferences(
        IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1>? supplied,
        ModWorkerRunManifest manifest,
        IReadOnlyList<ModWorkerError> errors,
        ModWorkerDiscoverySummary? discovery,
        ModWorkerPreflightLineageV1? preflight,
        ModWorkerResolutionLineageV1? resolution,
        ModWorkerIsolationEvidence isolation)
    {
        var references = (supplied ?? []).ToList();
        references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json"));
        if (discovery is not null) references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json#discovery"));
        if (preflight is not null) references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json#preflight"));
        if (resolution is not null) references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json#resolution"));
        references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json#isolation"));
        if (errors.Count > 0 || manifest.FailureEvidence is not null)
            references.Add(new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json#failure"));
        return references;
    }

    private static CommunityDiagnosticEvidenceKindV1 EvidenceKindFor(string name) => name switch
    {
        "profile.json" => CommunityDiagnosticEvidenceKindV1.Profile,
        "run-manifest.json" => CommunityDiagnosticEvidenceKindV1.Manifest,
        "summary.json" => CommunityDiagnosticEvidenceKindV1.Summary,
        "trace.jsonl" => CommunityDiagnosticEvidenceKindV1.Trace,
        "final-state.json" => CommunityDiagnosticEvidenceKindV1.State,
        "result.json" => CommunityDiagnosticEvidenceKindV1.Result,
        "reproduction.json" => CommunityDiagnosticEvidenceKindV1.Reproduction,
        _ => CommunityDiagnosticEvidenceKindV1.Manifest,
    };

    private static string TraceKindFor(CommunityDiagnosticClassificationV1 classification) => classification switch
    {
        CommunityDiagnosticClassificationV1.Unsupported => "unsupported",
        CommunityDiagnosticClassificationV1.EnvironmentBlocked => "environment",
        _ => "failure",
    };

    private static string FallbackErrorCode(CommunityDiagnosticClassificationV1 classification) => classification switch
    {
        CommunityDiagnosticClassificationV1.Unsupported => "MOD-W003",
        CommunityDiagnosticClassificationV1.EnvironmentBlocked => "MOD-W009",
        _ => "MOD-W008",
    };

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";

    private static string? SafeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) || !CommunityDiagnosticBundleSafety.IsSafeScalar(value) ? null : value.Trim();

    private static string? ReadStringProperty(string? json, string name)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonSerializerOptions CreateReadOptions() => new(CommunityDiagnosticBundleJson.Options)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };
}
