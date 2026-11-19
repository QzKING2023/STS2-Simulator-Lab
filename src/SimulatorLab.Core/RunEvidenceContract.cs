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
    public const string GodotNativeUnavailable = "RUN-E-GODOT-NATIVE";
    public const string EnvironmentBlocked = "RUN-E-ENVIRONMENT";
    public const string StrategyStopped = "RUN-E-STRATEGY";
    public const string ProcessCrashed = "RUN-E-PROCESS";
    public const string Interrupted = "RUN-E-INTERRUPTED";
    public const string DataError = "RUN-E-DATA";

    public static string For(NativeRunStop stop, Exception? exception) =>
        stop == NativeRunStop.RuntimeFailure && GodotNativeUnavailableException.Find(exception) is not null
            ? GodotNativeUnavailable
            : For(stop);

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
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("Run evidence target game version is missing.");
        if (!string.Equals(ProfileId, input.ProfileId, StringComparison.Ordinal)) errors.Add("Run evidence profile ID does not match canonical input.");
        if (!string.Equals(TargetGameVersion, input.TargetGameVersion, StringComparison.Ordinal)) errors.Add("Run evidence target game version does not match canonical input.");
        return errors;
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported run evidence lineage schema.");
        errors.AddRange(profile.Validate());
        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("Run evidence profile ID does not match canonical profile.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("Run evidence target game version does not match canonical profile.");
        return errors;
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
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("Target game version is missing.");
        if (string.IsNullOrWhiteSpace(ModId) || string.IsNullOrWhiteSpace(ModVersion)) errors.Add("Mod identity is missing.");
        if (string.IsNullOrWhiteSpace(Seed)) errors.Add("Run seed is missing.");
        if (DependencyClosure.Any(string.IsNullOrWhiteSpace) || DependencyClosure.Distinct(StringComparer.Ordinal).Count() != DependencyClosure.Count)
            errors.Add("Dependency closure contains missing or duplicate identities.");
        return errors;
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = Validate();
        errors.AddRange(profile.Validate());
        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal))
            errors.Add("Canonical input profile ID does not match the supplied profile.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
            errors.Add("Canonical input target game version does not match the supplied profile.");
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
        if (ProfileLineage is not null) errors.AddRange(ProfileLineage.Validate(CanonicalInput));
        if (Stop == NativeRunStop.Completed && Terminal is not (NativeRunTerminal.RunVictory or NativeRunTerminal.Death))
            errors.Add("Completed manifest requires actual RunVictory or Death.");
        if (Terminal is NativeRunTerminal.RunVictory or NativeRunTerminal.Death && Stop != NativeRunStop.Completed)
            errors.Add("A native terminal cannot be paired with a non-completed stop.");
        if (Stop is not (NativeRunStop.Completed or NativeRunStop.SliceBoundary) && string.IsNullOrWhiteSpace(Error))
            errors.Add("Non-terminal stop must retain its original reason.");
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
        if (ProfileLineage is not null) errors.AddRange(ProfileLineage.Validate(profile));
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
