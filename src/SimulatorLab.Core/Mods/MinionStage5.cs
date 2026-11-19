using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// S5C scalar contract for the MinionLib foundation.  A native collector may
/// supply observations from a fresh process, but no Mod or Godot object crosses
/// this boundary.  The contract is profile-bound to the active 0.113.1 input.
/// </summary>
public static class MinionStage5Constants
{
    public const string Schema = "minion-stage5/v1";
    public const string ProbeSchema = "minion-stage5-runtime-probe/v1";
    public const string TargetGameVersion = "0.113.1";
    public const string GameCommit = "d09d48e5";
    public const long MainAssemblyHash = 358281912;
    public const string SnapshotId = "workshop-snapshot-20261116-135113";
    public const string SnapshotContentSha256 = "9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2";
    public const string SnapshotManifestSha256 = "5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65";
    public const string ModId = "MinionLib";
    public const string WorkshopId = "3747595039";
    public const string Version = "0.7.0";
    public const string Collector = "isolated NativeRun/GameProbe; minion-stage5/v1";
}

public enum MinionStage5Status
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
    Blocked,
}

public enum MinionStage5CapabilityStatus
{
    Covered,
    Unsupported,
    RuntimeFailure,
    Unrun,
}

public sealed record MinionStage5CrossRoomObservation(
    bool EnteredRoom,
    bool LeftRoom,
    bool StatePersisted,
    bool Rehydrated,
    bool DuplicateRegistrationBlocked,
    string RegistrationIdentity,
    string EvidenceRef);

public sealed record MinionStage5IsolationObservation(
    bool FreshProcess,
    int ProcessId,
    bool WorkerProcess,
    bool AssemblyLoadContextUnloaded,
    bool SnapshotWritesBlocked,
    bool FormalSaveAccessBlocked,
    bool FormalSettingsAccessBlocked,
    bool FormalGameDataAccessBlocked,
    int BlockedWriteAttempts,
    string EvidenceRef);

public sealed record MinionStage5RuntimeProbe(
    string Schema,
    bool NativeRuntimeAvailable,
    string? TargetGameVersion,
    string? ProfileId,
    string? ProfileDigest,
    string? SnapshotId,
    string? SnapshotContentSha256,
    string? Seed,
    string? NativeBuildId,
    string? BuildContentKey,
    string? MinionLibVersion,
    bool MinionLibInitialized,
    bool NativeGameplayObserved,
    IReadOnlyList<string> DependencyClosure,
    IReadOnlyList<string> LoadOrder,
    IReadOnlyList<string> Events,
    MinionLifecycleObservation? Minion,
    MinionComponentObservation? Component,
    MinionStage5CrossRoomObservation? CrossRoom,
    MinionStage5IsolationObservation? Isolation,
    string? PrimaryDigest,
    string? RepeatDigest,
    string? ReplayDigest,
    string? FailureCode,
    string? FailureMessage,
    string? Terminal);

public sealed record MinionStage5Capability(
    string Kind,
    string Id,
    MinionStage5CapabilityStatus Status,
    string EvidenceRef,
    string? Reason = null);

public sealed record MinionStage5FailureDenominator(
    int Total,
    int Covered,
    int Unsupported,
    int RuntimeFailure,
    int Unrun,
    int ErrorCount)
{
    public bool IsBalanced => Total == Covered + Unsupported + RuntimeFailure + Unrun;
}

public sealed record MinionStage5Evidence
{
    public const string SchemaName = MinionStage5Constants.Schema;

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string ModId { get; init; } = MinionStage5Constants.ModId;
    public string WorkshopId { get; init; } = MinionStage5Constants.WorkshopId;
    public string ModVersion { get; init; } = MinionStage5Constants.Version;
    public string Seed { get; init; } = "";
    public string Collector { get; init; } = MinionStage5Constants.Collector;
    public MinionStage5Status Status { get; init; } = MinionStage5Status.Partial;
    public string StableCode { get; init; } = "";
    public string StopMessage { get; init; } = "";
    public string EvidencePath { get; init; } = "";
    public string ReproductionInput { get; init; } = "";
    public string? FollowUpScope { get; init; }
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public IReadOnlyList<string> LoadOrder { get; init; } = [];
    public IReadOnlyList<string> Events { get; init; } = [];
    public MinionLifecycleObservation? Minion { get; init; }
    public MinionComponentObservation? Component { get; init; }
    public MinionStage5CrossRoomObservation? CrossRoom { get; init; }
    public MinionStage5IsolationObservation? Isolation { get; init; }
    public IReadOnlyList<MinionStage5Capability> Capabilities { get; init; } = [];
    public MinionStage5FailureDenominator FailureDenominator { get; init; } = new(0, 0, 0, 0, 0, 0);
    public string? PrimaryDigest { get; init; }
    public string? RepeatDigest { get; init; }
    public string? ReplayDigest { get; init; }
    public string? FailureDigest { get; init; }
    public string InputDigest { get; init; } = "";
    public string EvidenceDigest { get; init; } = "";

    public MinionStage5Evidence WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest() => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this with { EvidenceDigest = "" }, JsonOptions)))).ToLowerInvariant();

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static MinionStage5Evidence FromJson(string json) =>
        JsonSerializer.Deserialize<MinionStage5Evidence>(json, JsonOptions)
        ?? throw new InvalidDataException("Minion stage 5 evidence JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Minion stage 5 evidence schema is unsupported.");
        if (string.IsNullOrWhiteSpace(ProfileId) || !Sha256(ProfileDigest)) errors.Add("Minion stage 5 profile identity is incomplete.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion) || string.IsNullOrWhiteSpace(GameCommit) || MainAssemblyHash <= 0)
            errors.Add("Minion stage 5 game identity is incomplete.");
        if (string.IsNullOrWhiteSpace(SnapshotId) || !Sha256(SnapshotContentSha256) || !Sha256(SnapshotManifestSha256))
            errors.Add("Minion stage 5 snapshot identity is incomplete.");
        if (profile is null && (TargetGameVersion != MinionStage5Constants.TargetGameVersion || GameCommit != MinionStage5Constants.GameCommit || MainAssemblyHash != MinionStage5Constants.MainAssemblyHash ||
            SnapshotId != MinionStage5Constants.SnapshotId || SnapshotContentSha256 != MinionStage5Constants.SnapshotContentSha256 || SnapshotManifestSha256 != MinionStage5Constants.SnapshotManifestSha256))
            errors.Add("Minion stage 5 snapshot or game identity does not match the legacy profile.");
        if (ModId != MinionStage5Constants.ModId || WorkshopId != MinionStage5Constants.WorkshopId || ModVersion != MinionStage5Constants.Version)
            errors.Add("MinionLib identity does not match the active snapshot.");
        if (string.IsNullOrWhiteSpace(Seed) || string.IsNullOrWhiteSpace(EvidencePath) || string.IsNullOrWhiteSpace(ReproductionInput))
            errors.Add("Minion stage 5 evidence path, reproduction input, and seed are required.");
        if (string.IsNullOrWhiteSpace(Collector)) errors.Add("Minion stage 5 collector identity is missing.");
        if (profile is null && Collector != MinionStage5Constants.Collector) errors.Add("Minion stage 5 collector identity is not canonical for the legacy profile.");
        if (!Sha256(EvidenceDigest) || !string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase))
            errors.Add("Minion stage 5 evidence digest does not match its content.");
        if (!FailureDenominator.IsBalanced || FailureDenominator.Total != Capabilities.Count)
            errors.Add("Minion stage 5 failure denominator does not balance the capability inventory.");
        if (Capabilities.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != Capabilities.Count)
            errors.Add("Minion stage 5 capability identities must be unique.");
        if (Status != MinionStage5Status.Pass && (string.IsNullOrWhiteSpace(StableCode) || string.IsNullOrWhiteSpace(FollowUpScope)))
            errors.Add("Non-pass Minion stage 5 evidence requires stable stop and follow-up fields.");
        if (profile is not null)
        {
            if (ProfileId != profile.ProfileId || !string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("Minion stage 5 profile lineage does not match canonical profile.");
            if (TargetGameVersion != profile.TargetGameVersion || GameCommit != profile.GameCommit || MainAssemblyHash != profile.MainAssemblyHash) errors.Add("Minion stage 5 game lineage does not match canonical profile.");
            if (SnapshotId != profile.SnapshotId || SnapshotContentSha256 != profile.SnapshotContentSha256 || SnapshotManifestSha256 != profile.SnapshotManifestSha256) errors.Add("Minion stage 5 snapshot lineage does not match canonical profile.");
            if (!string.Equals(Collector, profile.Producers.Collector, StringComparison.Ordinal)) errors.Add("Minion stage 5 collector lineage does not match canonical profile.");
        }
        return errors;
    }

    private static bool Sha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };
}

public sealed record MinionStage5Evaluation(
    MinionStage5Evidence Evidence,
    IReadOnlyList<string> Gaps,
    IReadOnlyList<string> ValidationErrors)
{
    public bool IsPass => Evidence.Status == MinionStage5Status.Pass;
}

public static class MinionStage5Evaluator
{
    private static readonly string[] RequiredEvents =
    [
        "native-loader", "minion-register", "minion-summon", "component-result",
        "cross-room-enter", "cross-room-exit", "cross-room-persist", "combat-end", "cleanup"
    ];

    /// <summary>Bind scalar probes from independent fresh processes to the current profile.</summary>
    public static MinionStage5Evidence BindProbes(
        MinionStage5RuntimeProbe? primary,
        MinionStage5RuntimeProbe? repeat,
        MinionStage5RuntimeProbe? replay,
        MinionStage5RuntimeProbe? failure,
        string seed,
        string evidencePath,
        string reproductionInput,
        CanonicalInputProfileV1? profile = null)
    {
        var capabilities = new List<MinionStage5Capability>();
        var evidence = primary is null ? ".build/evidence/phase5c/native-probe" : "s5c/native-probe";
        var statusFor = (bool covered, string reason, string kind, string id) =>
            new MinionStage5Capability(kind, id,
                primary is null ? MinionStage5CapabilityStatus.Unsupported :
                covered ? MinionStage5CapabilityStatus.Covered : MinionStage5CapabilityStatus.RuntimeFailure,
                evidence, covered ? null : reason);
        var minionCovered = primary?.Minion is { Registered: true, Summoned: true, ComponentApplied: true, CombatEnded: true, CleanedUp: true };
        var componentCovered = primary?.Component is { Amount: > 0 };
        var crossRoomCovered = primary?.CrossRoom is { EnteredRoom: true, LeftRoom: true, StatePersisted: true, Rehydrated: true, DuplicateRegistrationBlocked: true };
        var isolationCovered = primary?.Isolation is { FreshProcess: true, WorkerProcess: true, AssemblyLoadContextUnloaded: true, SnapshotWritesBlocked: true, FormalSaveAccessBlocked: true, FormalSettingsAccessBlocked: true, FormalGameDataAccessBlocked: true, BlockedWriteAttempts: >= 0 };
        capabilities.Add(statusFor(minionCovered, "minion registration/summon lifecycle is incomplete", "Minion", primary?.Minion?.Id ?? "minion"));
        capabilities.Add(statusFor(componentCovered, "component result is incomplete", "Component", primary?.Component?.CardId ?? "component"));
        capabilities.Add(statusFor(crossRoomCovered, "cross-room persistence is incomplete", "CrossRoom", primary?.CrossRoom?.RegistrationIdentity ?? "cross-room"));
        capabilities.Add(statusFor(minionCovered, "combat-end cleanup is incomplete", "Cleanup", "combat-end"));
        capabilities.Add(statusFor(isolationCovered, "fresh-process isolation is incomplete", "Isolation", "fresh-process"));
        var denominator = new MinionStage5FailureDenominator(
            capabilities.Count,
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Covered),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Unsupported),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.RuntimeFailure),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Unrun), 0);
        var bound = new MinionStage5Evidence
        {
            ProfileId = profile?.ProfileId ?? primary?.ProfileId ?? "",
            ProfileDigest = profile?.ProfileDigest ?? primary?.ProfileDigest ?? "",
            TargetGameVersion = profile?.TargetGameVersion ?? primary?.TargetGameVersion ?? MinionStage5Constants.TargetGameVersion,
            GameCommit = profile?.GameCommit ?? MinionStage5Constants.GameCommit,
            MainAssemblyHash = profile?.MainAssemblyHash ?? MinionStage5Constants.MainAssemblyHash,
            SnapshotId = profile?.SnapshotId ?? primary?.SnapshotId ?? MinionStage5Constants.SnapshotId,
            SnapshotContentSha256 = profile?.SnapshotContentSha256 ?? primary?.SnapshotContentSha256 ?? MinionStage5Constants.SnapshotContentSha256,
            SnapshotManifestSha256 = profile?.SnapshotManifestSha256 ?? MinionStage5Constants.SnapshotManifestSha256,
            Seed = seed,
            Status = MinionStage5Status.Partial,
            StableCode = primary?.FailureCode ?? "MINION-S5C-LIFECYCLE-INCOMPLETE",
            StopMessage = primary?.FailureMessage ?? "native lifecycle evidence is incomplete",
            EvidencePath = evidencePath,
            ReproductionInput = reproductionInput,
            FollowUpScope = "repeat the profile-bound MinionLib native lifecycle probe",
            DependencyClosure = primary?.DependencyClosure ?? [],
            LoadOrder = primary?.LoadOrder ?? [],
            Events = primary?.Events ?? [],
            Minion = primary?.Minion,
            Component = primary?.Component,
            CrossRoom = primary?.CrossRoom,
            Isolation = primary?.Isolation,
            Capabilities = capabilities,
            FailureDenominator = denominator,
            PrimaryDigest = primary?.PrimaryDigest,
            RepeatDigest = repeat?.PrimaryDigest ?? primary?.RepeatDigest,
            ReplayDigest = replay?.PrimaryDigest ?? primary?.ReplayDigest,
            FailureDigest = failure?.PrimaryDigest,
            Collector = profile?.Producers.Collector ?? MinionStage5Constants.Collector,
        };
        return bound.WithComputedDigest();
    }

    public static MinionStage5Evaluation Evaluate(
        MinionStage5RuntimeProbe? primary,
        MinionStage5RuntimeProbe? repeat,
        MinionStage5RuntimeProbe? replay,
        MinionStage5RuntimeProbe? failure,
        string seed,
        string evidencePath,
        string reproductionInput,
        CanonicalInputProfileV1? profile = null) =>
        Evaluate(BindProbes(primary, repeat, replay, failure, seed, evidencePath, reproductionInput, profile), profile);

    public static MinionStage5Evaluation Evaluate(MinionStage5Evidence evidence, CanonicalInputProfileV1? profile = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        var validation = evidence.Validate(profile);
        if (validation.Count > 0)
            return new(evidence with { Status = MinionStage5Status.RuntimeFailure, StableCode = "MINION-S5C-EVIDENCE-INVALID", StopMessage = string.Join("; ", validation) }, [], validation);

        var gaps = new List<string>();
        var nativeLifecycleMissing = evidence.Minion is null && evidence.Component is null && evidence.CrossRoom is null;
        if (nativeLifecycleMissing) gaps.Add("fresh-process native lifecycle probe is absent");
        foreach (var required in RequiredEvents)
            if (!evidence.Events.Contains(required, StringComparer.Ordinal)) gaps.Add($"missing event: {required}");

        var native = evidence.Isolation is not null && evidence.Minion is not null && evidence.Component is not null && evidence.CrossRoom is not null;
        var lifecycle = evidence.Minion is { Registered: true, Summoned: true, ComponentApplied: true, CombatEnded: true, CleanedUp: true };
        var component = evidence.Component is { Amount: > 0 };
        var crossRoom = evidence.CrossRoom is { EnteredRoom: true, LeftRoom: true, StatePersisted: true, Rehydrated: true, DuplicateRegistrationBlocked: true };
        var isolated = evidence.Isolation is { FreshProcess: true, WorkerProcess: true, AssemblyLoadContextUnloaded: true, SnapshotWritesBlocked: true, FormalSaveAccessBlocked: true, FormalSettingsAccessBlocked: true, FormalGameDataAccessBlocked: true, BlockedWriteAttempts: >= 0 };
        var stable = !string.IsNullOrWhiteSpace(evidence.PrimaryDigest) && evidence.PrimaryDigest == evidence.RepeatDigest && evidence.PrimaryDigest == evidence.ReplayDigest;
        if (!stable) gaps.Add("primary/repeat/replay digest is incomplete or mismatched");

        var capabilities = evidence.Capabilities
            .Select(x => nativeLifecycleMissing && x.Status == MinionStage5CapabilityStatus.Unrun
                ? x with { Status = MinionStage5CapabilityStatus.Unsupported, Reason = x.Reason ?? "native probe is unavailable" }
                : x)
            .ToArray();
        var hasRuntimeFailure = evidence.Status == MinionStage5Status.RuntimeFailure;
        var status = hasRuntimeFailure ? MinionStage5Status.RuntimeFailure :
            nativeLifecycleMissing ? MinionStage5Status.Unsupported :
            native && lifecycle && component && crossRoom && isolated && stable && gaps.Count == 0 ? MinionStage5Status.Pass :
            MinionStage5Status.Partial;
        var code = status switch
        {
            MinionStage5Status.Pass => "",
            MinionStage5Status.Unsupported => "MINION-S5C-NATIVE-UNOBSERVED",
            MinionStage5Status.RuntimeFailure => evidence.StableCode is { Length: > 0 } stableCode && stableCode != "MINION-S5C-EVIDENCE-INVALID" ? stableCode : "MINION-S5C-NATIVE-RUNTIME",
            _ => "MINION-S5C-LIFECYCLE-INCOMPLETE",
        };
        var rebuilt = evidence with
        {
            Status = status,
            StableCode = code,
            StopMessage = gaps.Count == 0 ? "MinionLib S5C lifecycle and isolation completed." : string.Join("; ", gaps),
            FailureDenominator = BuildDenominator(capabilities, hasRuntimeFailure ? 1 : 0),
        };
        return new(rebuilt.WithComputedDigest(), gaps, []);
    }

    private static MinionStage5FailureDenominator BuildDenominator(IReadOnlyList<MinionStage5Capability> capabilities, int evaluatorErrors)
    {
        return new(
            capabilities.Count,
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Covered),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Unsupported),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.RuntimeFailure),
            capabilities.Count(x => x.Status == MinionStage5CapabilityStatus.Unrun),
            evaluatorErrors);
    }
}
