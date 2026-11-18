using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core;

public enum RunEvidenceKindV1 { Primary, Repeat, Replay, Failure }

public static class RunEvidenceErrorCodes
{
    public const string Unsupported = "RUN-E-UNSUPPORTED";
    public const string BudgetExceeded = "RUN-E-BUDGET";
    public const string InvalidAction = "RUN-E-INVALID-ACTION";
    public const string EngineError = "RUN-E-ENGINE";
    public const string RuntimeFailure = "RUN-E-RUNTIME";
    public const string EnvironmentBlocked = "RUN-E-ENVIRONMENT";
    public const string StrategyStopped = "RUN-E-STRATEGY";
    public const string ProcessCrashed = "RUN-E-PROCESS";
    public const string Interrupted = "RUN-E-INTERRUPTED";
    public const string DataError = "RUN-E-DATA";

    public static string For(NativeRunStop stop) => stop switch
    {
        NativeRunStop.Unsupported => Unsupported,
        NativeRunStop.BudgetExceeded => BudgetExceeded,
        NativeRunStop.InvalidAction => InvalidAction,
        NativeRunStop.EngineError => EngineError,
        NativeRunStop.RuntimeFailure => RuntimeFailure,
        NativeRunStop.EnvironmentBlocked => EnvironmentBlocked,
        NativeRunStop.StrategyStopped => StrategyStopped,
        NativeRunStop.ProcessCrashed => ProcessCrashed,
        NativeRunStop.Interrupted => Interrupted,
        NativeRunStop.DataError => DataError,
        _ => "",
    };
}

/// <summary>
/// The profile identity copied into every new-process run manifest. Keeping
/// this as an explicit manifest value lets evidence consumers verify lineage
/// without first interpreting the full run input payload.
/// </summary>
public sealed record RunEvidenceLineageV1
{
    public const string SchemaName = "run-evidence-lineage/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string? RuntimeFamilyId { get; init; }
    public string? DataProfileId { get; init; }
    public string? DataProfileDigest { get; init; }
    public string? AdapterVersion { get; init; }
    public CanonicalInputProducerLineageV1 ProducerLineage { get; init; } = new();

    public static RunEvidenceLineageV1 From(CanonicalRunInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.ProfileId) || input.ProducerLineage is null)
            throw new ArgumentException("A profile-bound canonical input is required.", nameof(input));

        return new()
        {
            ProfileId = input.ProfileId,
            ProfileDigest = input.ProfileDigest ?? "",
            TargetGameVersion = input.TargetGameVersion,
            GameCommit = input.GameCommit,
            MainAssemblyHash = input.MainAssemblyHash,
            SnapshotId = input.SnapshotId,
            SnapshotContentSha256 = input.SnapshotContentSha256,
            SnapshotManifestSha256 = input.SnapshotManifestSha256,
            RuntimeFamilyId = input.RuntimeFamilyId,
            DataProfileId = input.DataProfileId,
            DataProfileDigest = input.DataProfileDigest,
            AdapterVersion = input.AdapterVersion,
            ProducerLineage = input.ProducerLineage,
        };
    }

    public List<string> Validate(CanonicalRunInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported run evidence lineage schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Run evidence profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("Run evidence profile digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("Run evidence target game version is missing.");
        if (string.IsNullOrWhiteSpace(GameCommit)) errors.Add("Run evidence game commit is missing.");
        if (MainAssemblyHash <= 0) errors.Add("Run evidence main assembly hash is missing or invalid.");
        if (string.IsNullOrWhiteSpace(SnapshotId)) errors.Add("Run evidence snapshot ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotContentSha256)) errors.Add("Run evidence snapshot content digest is missing or malformed.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256)) errors.Add("Run evidence snapshot manifest digest is missing or malformed.");
        ValidatePatchLineage(errors, RuntimeFamilyId, DataProfileId, DataProfileDigest, AdapterVersion);
        errors.AddRange(ProducerLineage.Validate());

        if (!string.Equals(ProfileId, input.ProfileId, StringComparison.Ordinal)) errors.Add("Run evidence profile ID does not match canonical input.");
        if (!string.Equals(ProfileDigest, input.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence profile digest does not match canonical input.");
        if (!string.Equals(TargetGameVersion, input.TargetGameVersion, StringComparison.Ordinal)) errors.Add("Run evidence target game version does not match canonical input.");
        if (!string.Equals(GameCommit, input.GameCommit, StringComparison.Ordinal)) errors.Add("Run evidence game commit does not match canonical input.");
        if (MainAssemblyHash != input.MainAssemblyHash) errors.Add("Run evidence main assembly hash does not match canonical input.");
        if (!string.Equals(SnapshotId, input.SnapshotId, StringComparison.Ordinal)) errors.Add("Run evidence snapshot ID does not match canonical input.");
        if (!string.Equals(SnapshotContentSha256, input.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence snapshot content digest does not match canonical input.");
        if (!string.Equals(SnapshotManifestSha256, input.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence snapshot manifest digest does not match canonical input.");
        if (!ProducerLineage.Equals(input.ProducerLineage)) errors.Add("Run evidence producer lineage does not match canonical input.");
        CompareOptional(errors, RuntimeFamilyId, input.RuntimeFamilyId, "runtime family ID");
        CompareOptional(errors, DataProfileId, input.DataProfileId, "data profile ID");
        CompareOptional(errors, DataProfileDigest, input.DataProfileDigest, "data profile digest");
        CompareOptional(errors, AdapterVersion, input.AdapterVersion, "adapter version");
        return errors;
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported run evidence lineage schema.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("Run evidence profile digest is missing or malformed.");
        if (MainAssemblyHash <= 0) errors.Add("Run evidence main assembly hash is missing or invalid.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotContentSha256)) errors.Add("Run evidence snapshot content digest is missing or malformed.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256)) errors.Add("Run evidence snapshot manifest digest is missing or malformed.");
        ValidatePatchLineage(errors, RuntimeFamilyId, DataProfileId, DataProfileDigest, AdapterVersion);
        errors.AddRange(ProducerLineage.Validate());
        errors.AddRange(profile.Validate());
        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("Run evidence profile ID does not match canonical profile.");
        if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence profile digest does not match canonical profile.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("Run evidence target game version does not match canonical profile.");
        if (!string.Equals(GameCommit, profile.GameCommit, StringComparison.Ordinal)) errors.Add("Run evidence game commit does not match canonical profile.");
        if (MainAssemblyHash != profile.MainAssemblyHash) errors.Add("Run evidence main assembly hash does not match canonical profile.");
        if (!string.Equals(SnapshotId, profile.SnapshotId, StringComparison.Ordinal)) errors.Add("Run evidence snapshot ID does not match canonical profile.");
        if (!string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence snapshot content digest does not match canonical profile.");
        if (!string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("Run evidence snapshot manifest digest does not match canonical profile.");
        if (!ProducerLineage.Equals(profile.Producers)) errors.Add("Run evidence producer lineage does not match canonical profile.");
        CompareOptional(errors, RuntimeFamilyId, profile.RuntimeFamilyId, "runtime family ID");
        CompareOptional(errors, DataProfileId, profile.DataProfileId, "data profile ID");
        CompareOptional(errors, DataProfileDigest, profile.DataProfileDigest, "data profile digest");
        CompareOptional(errors, AdapterVersion, profile.AdapterVersion, "adapter version");
        return errors;
    }

    private static void ValidatePatchLineage(List<string> errors, string? familyId, string? dataId, string? dataDigest, string? adapterVersion)
    {
        bool any = familyId is not null || dataId is not null || dataDigest is not null || adapterVersion is not null;
        if (!any) return;
        if (string.IsNullOrWhiteSpace(familyId)) errors.Add("Run evidence runtime family ID is missing.");
        if (string.IsNullOrWhiteSpace(dataId)) errors.Add("Run evidence data profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(dataDigest ?? "")) errors.Add("Run evidence data profile digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(adapterVersion)) errors.Add("Run evidence adapter version is missing.");
    }

    private static void CompareOptional(List<string> errors, string? actual, string? expected, string label)
    {
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            errors.Add($"Run evidence {label} does not match canonical input.");
    }
}

/// <summary>
/// The immutable identity of a native run. Values are intentionally explicit;
/// a missing snapshot, dependency, collector, or adapter identity is not a
/// reproducible input and therefore cannot pass manifest validation.
/// </summary>
public sealed record CanonicalRunInputV1
{
    public string Schema { get; init; } = "canonical-run-input/v1";
    public string? ProfileId { get; init; }
    public string? ProfileDigest { get; init; }
    public CanonicalInputProducerLineageV1? ProducerLineage { get; init; }
    public string TargetGameVersion { get; init; } = "0.111.0";
    public string GameCommit { get; init; } = GameBuildPin.Commit;
    public long MainAssemblyHash { get; init; } = GameBuildPin.MainAssemblyHash;
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string ModId { get; init; } = "vanilla";
    public string ModVersion { get; init; } = "0.111.0";
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public string Seed { get; init; } = "";
    public string WorkerIdentity { get; init; } = "";
    public string Configuration { get; init; } = "";
    public string Adapter { get; init; } = "native-run/v1";
    public string Collector { get; init; } = "";
    public string? RuntimeFamilyId { get; init; }
    public string? DataProfileId { get; init; }
    public string? DataProfileDigest { get; init; }
    public string? AdapterVersion { get; init; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != "canonical-run-input/v1") errors.Add("Unsupported canonical input schema.");
        bool hasProfileLineage = ProfileId is not null || ProfileDigest is not null || ProducerLineage is not null;
        if (!hasProfileLineage && (TargetGameVersion != "0.111.0" || GameCommit != GameBuildPin.Commit))
            errors.Add("Canonical input is not bound to the pinned 0.111.0 game.");
        if (hasProfileLineage && (string.IsNullOrWhiteSpace(TargetGameVersion) || string.IsNullOrWhiteSpace(GameCommit)))
            errors.Add("Profile-bound canonical input is missing game identity.");
        if (hasProfileLineage && MainAssemblyHash <= 0)
            errors.Add("Profile-bound canonical input is missing main assembly hash.");
        if (string.IsNullOrWhiteSpace(SnapshotId)) errors.Add("Snapshot identity is missing.");
        if (!IsSha256(SnapshotContentSha256)) errors.Add("Snapshot content digest is missing or malformed.");
        if (!IsSha256(SnapshotManifestSha256)) errors.Add("Snapshot manifest digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(ModId) || string.IsNullOrWhiteSpace(ModVersion)) errors.Add("Mod identity is missing.");
        if (string.IsNullOrWhiteSpace(Seed)) errors.Add("Run seed is missing.");
        if (string.IsNullOrWhiteSpace(WorkerIdentity) || string.IsNullOrWhiteSpace(Adapter) || string.IsNullOrWhiteSpace(Collector))
            errors.Add("Worker, adapter, and collector identities are required.");
        bool hasPatchLineage = RuntimeFamilyId is not null || DataProfileId is not null || DataProfileDigest is not null || AdapterVersion is not null;
        if (hasPatchLineage)
        {
            if (string.IsNullOrWhiteSpace(RuntimeFamilyId)) errors.Add("Runtime family ID is required when patch lineage is present.");
            if (string.IsNullOrWhiteSpace(DataProfileId)) errors.Add("Data profile ID is required when patch lineage is present.");
            if (!IsSha256(DataProfileDigest ?? "")) errors.Add("Data profile digest is required when patch lineage is present.");
            if (string.IsNullOrWhiteSpace(AdapterVersion)) errors.Add("Adapter version is required when patch lineage is present.");
        }
        if (DependencyClosure.Any(string.IsNullOrWhiteSpace) || DependencyClosure.Distinct(StringComparer.Ordinal).Count() != DependencyClosure.Count)
            errors.Add("Dependency closure contains missing or duplicate identities.");
        if (ProfileId is not null || ProfileDigest is not null || ProducerLineage is not null)
        {
            if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Profile ID is required when profile lineage is present.");
            if (!CanonicalInputProfileV1.IsSha256(ProfileDigest ?? "")) errors.Add("Profile digest is required when profile lineage is present.");
            if (ProducerLineage is null) errors.Add("Producer lineage is required when profile lineage is present.");
            else errors.AddRange(ProducerLineage.Validate());
        }
        return errors;
    }

    /// <summary>
    /// Validates both the run input shape and its binding to the supplied
    /// canonical profile. A profile digest alone proves that a profile-shaped
    /// value is present, so callers that have the profile metadata available
    /// should use this overload to prove the complete lineage.
    /// </summary>
    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = Validate();
        errors.AddRange(profile.Validate());

        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal))
            errors.Add("Canonical input profile ID does not match the supplied profile.");
        if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase))
            errors.Add("Canonical input profile digest does not match the supplied profile.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
            errors.Add("Canonical input target game version does not match the supplied profile.");
        if (!string.Equals(GameCommit, profile.GameCommit, StringComparison.Ordinal))
            errors.Add("Canonical input game commit does not match the supplied profile.");
        if (MainAssemblyHash != profile.MainAssemblyHash)
            errors.Add("Canonical input main assembly hash does not match the supplied profile.");
        if (!string.Equals(SnapshotId, profile.SnapshotId, StringComparison.Ordinal))
            errors.Add("Canonical input snapshot ID does not match the supplied profile.");
        if (!string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add("Canonical input snapshot content digest does not match the supplied profile.");
        if (!string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add("Canonical input snapshot manifest digest does not match the supplied profile.");
        if (!DependencyClosure.SequenceEqual(profile.DependencyClosure, StringComparer.Ordinal))
            errors.Add("Canonical input dependency closure does not match the supplied profile.");
        if (!profile.Seeds.Contains(Seed, StringComparer.Ordinal))
            errors.Add("Canonical input seed is not declared by the supplied profile.");
        if (!string.Equals(Configuration, profile.Configuration, StringComparison.Ordinal))
            errors.Add("Canonical input configuration does not match the supplied profile.");
        if (!string.Equals(RuntimeFamilyId, profile.RuntimeFamilyId, StringComparison.Ordinal))
            errors.Add("Canonical input runtime family does not match the supplied profile.");
        if (!string.Equals(DataProfileId, profile.DataProfileId, StringComparison.Ordinal))
            errors.Add("Canonical input data profile does not match the supplied profile.");
        if (!string.Equals(DataProfileDigest, profile.DataProfileDigest, StringComparison.OrdinalIgnoreCase))
            errors.Add("Canonical input data profile digest does not match the supplied profile.");
        if (!string.Equals(AdapterVersion, profile.AdapterVersion, StringComparison.Ordinal))
            errors.Add("Canonical input adapter version does not match the supplied profile.");
        if (ProducerLineage is null || !ProducerLineage.Equals(profile.Producers))
            errors.Add("Canonical input producer lineage does not match the supplied profile.");

        return errors;
    }

    public static CanonicalRunInputV1 FromProfile(
        CanonicalInputProfileV1 profile,
        string modId,
        string modVersion,
        string seed,
        string workerIdentity,
        string configuration,
        string adapter,
        string collector)
    {
        var profileErrors = profile.Validate();
        if (profileErrors.Count > 0) throw new ArgumentException(string.Join("; ", profileErrors), nameof(profile));
        if (!profile.Seeds.Contains(seed, StringComparer.Ordinal))
            throw new ArgumentException($"Seed '{seed}' is not declared by profile '{profile.ProfileId}'.", nameof(seed));
        if (!string.Equals(configuration, profile.Configuration, StringComparison.Ordinal))
            throw new ArgumentException("Run configuration does not match the canonical input profile.", nameof(configuration));
        if (!string.Equals(adapter, profile.Producers.Adapter, StringComparison.Ordinal))
            throw new ArgumentException("Run adapter does not match the canonical input profile.", nameof(adapter));
        if (!string.Equals(collector, profile.Producers.Collector, StringComparison.Ordinal))
            throw new ArgumentException("Run collector does not match the canonical input profile.", nameof(collector));
        return new()
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            ProducerLineage = profile.Producers,
            TargetGameVersion = profile.TargetGameVersion,
            GameCommit = profile.GameCommit,
            MainAssemblyHash = profile.MainAssemblyHash,
            SnapshotId = profile.SnapshotId,
            SnapshotContentSha256 = profile.SnapshotContentSha256,
            SnapshotManifestSha256 = profile.SnapshotManifestSha256,
            ModId = modId,
            ModVersion = modVersion,
            DependencyClosure = profile.DependencyClosure,
            Seed = seed,
            WorkerIdentity = workerIdentity,
            Configuration = configuration,
            Adapter = adapter,
            Collector = collector,
            RuntimeFamilyId = profile.RuntimeFamilyId,
            DataProfileId = profile.DataProfileId,
            DataProfileDigest = profile.DataProfileDigest,
            AdapterVersion = profile.AdapterVersion,
        };
    }

    internal static bool IsSha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);
}

public sealed record RunManifestV1
{
    public string Schema { get; init; } = "native-run-manifest/v1";
    public string RunId { get; init; } = "";
    public RunEvidenceKindV1 EvidenceKind { get; init; }
    public DateTimeOffset StartedUtc { get; init; }
    public DateTimeOffset FinishedUtc { get; init; }
    public int ProcessId { get; init; }
    public CanonicalRunInputV1 CanonicalInput { get; init; } = new();
    public RunEvidenceLineageV1? ProfileLineage { get; init; }
    public NativeRunTerminal Terminal { get; init; }
    public NativeRunStop Stop { get; init; }
    public string? ErrorCode { get; init; }
    public string? Error { get; init; }
    public string LastBoundary { get; init; } = "";
    public IReadOnlyList<string> LifecycleBoundaries { get; init; } = [];
    public string? StateDigest { get; init; }
    public string? RngDigest { get; init; }
    public string? TraceDigest { get; init; }
    public string? LifecycleDigest { get; init; }
    public string? RouteDigest { get; init; }
    public string? ChoiceDigest { get; init; }
    public bool CompleteStateEvidence { get; init; }
    public bool CompleteRngEvidence { get; init; }
    public bool CompleteTraceEvidence { get; init; }

    public RunManifestV1 WithProfileLineage() => this with
    {
        ProfileLineage = RunEvidenceLineageV1.From(CanonicalInput),
    };

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != "native-run-manifest/v1") errors.Add("Unsupported run manifest schema.");
        if (string.IsNullOrWhiteSpace(RunId) || ProcessId <= 0) errors.Add("Run identity is missing.");
        if (FinishedUtc < StartedUtc) errors.Add("Run timestamps are reversed.");
        errors.AddRange(CanonicalInput.Validate());
        bool profileBound = CanonicalInput.ProfileId is not null || CanonicalInput.ProfileDigest is not null || CanonicalInput.ProducerLineage is not null;
        if (profileBound && ProfileLineage is null) errors.Add("Profile-bound run evidence must carry profile lineage.");
        if (!profileBound && ProfileLineage is not null) errors.Add("Historical run evidence cannot carry profile lineage without a profile-bound canonical input.");
        if (ProfileLineage is not null) errors.AddRange(ProfileLineage.Validate(CanonicalInput));
        if (Stop == NativeRunStop.Completed && Terminal is not (NativeRunTerminal.RunVictory or NativeRunTerminal.Death))
            errors.Add("Completed manifest requires actual RunVictory or Death.");
        if (Terminal is NativeRunTerminal.RunVictory or NativeRunTerminal.Death && Stop != NativeRunStop.Completed)
            errors.Add("A native terminal cannot be paired with a non-completed stop.");
        if (Stop is not (NativeRunStop.Completed or NativeRunStop.SliceBoundary) && string.IsNullOrWhiteSpace(Error))
            errors.Add("Non-terminal stop must retain its original reason.");
        if (CanonicalInput.ProfileId is not null && EvidenceKind == RunEvidenceKindV1.Failure && string.IsNullOrWhiteSpace(ErrorCode))
            errors.Add("Profile-bound failure evidence requires a stable error code.");
        if (Stop is NativeRunStop.Completed or NativeRunStop.SliceBoundary &&
            (!CompleteStateEvidence || !CompleteRngEvidence || !CompleteTraceEvidence))
            errors.Add("Successful boundary is missing complete state/RNG/trace evidence.");
        return errors;
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = Validate();
        errors.AddRange(CanonicalInput.Validate(profile));
        if (ProfileLineage is null) errors.Add("Profile-bound run evidence must carry profile lineage.");
        else errors.AddRange(ProfileLineage.Validate(profile));
        return errors;
    }
}

public sealed record RunComparisonV1
{
    public string Schema { get; init; } = "native-run-comparison/v1";
    public bool CanonicalInputMatch { get; init; }
    public bool TerminalMatch { get; init; }
    public bool BoundaryMatch { get; init; }
    public bool StateMatch { get; init; }
    public bool RngMatch { get; init; }
    public bool TraceMatch { get; init; }
    public bool Exact => CanonicalInputMatch && TerminalMatch && BoundaryMatch && StateMatch && RngMatch && TraceMatch;
    public IReadOnlyList<string> Differences { get; init; } = [];

    public static RunComparisonV1 Compare(RunManifestV1 left, RunManifestV1 right)
    {
        var differences = new List<string>();
        bool input = StateDigest.Compute(left.CanonicalInput) == StateDigest.Compute(right.CanonicalInput);
        bool terminal = left.Terminal == right.Terminal && left.Stop == right.Stop;
        bool boundary = string.Equals(left.LastBoundary, right.LastBoundary, StringComparison.Ordinal) &&
                        left.LifecycleBoundaries.SequenceEqual(right.LifecycleBoundaries, StringComparer.Ordinal);
        bool state = string.Equals(left.StateDigest, right.StateDigest, StringComparison.Ordinal);
        bool rng = string.Equals(left.RngDigest, right.RngDigest, StringComparison.Ordinal);
        bool trace = string.Equals(left.TraceDigest, right.TraceDigest, StringComparison.Ordinal);
        if (!input) differences.Add("canonical-input");
        if (!terminal) differences.Add("terminal");
        if (!boundary) differences.Add("lifecycle-boundary");
        if (!state) differences.Add("state");
        if (!rng) differences.Add("rng");
        if (!trace) differences.Add("trace");
        return new() { CanonicalInputMatch = input, TerminalMatch = terminal, BoundaryMatch = boundary,
            StateMatch = state, RngMatch = rng, TraceMatch = trace, Differences = differences };
    }
}
