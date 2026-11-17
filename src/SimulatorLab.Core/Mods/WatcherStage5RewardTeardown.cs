using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// Public seam for the reward/leave-combat/teardown half of the Watcher
/// vertical slice.  The seam carries observations only; it does not contain
/// Godot objects or a Mod assembly reference.
/// </summary>
public enum WatcherStage5GateStatus
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
}

public sealed record WatcherStage5RewardObservation(
    string RewardId,
    string Kind,
    IReadOnlyList<string> OfferedChoiceIds,
    string? SelectedChoiceId,
    string EvidenceRef);

public sealed record WatcherStage5CardCostObservation(
    string CardId,
    int CanonicalCost,
    bool IsGeneratedToken,
    string EvidenceRef);

public sealed record WatcherStage5TeardownObservation(
    bool LeaveCombatObserved,
    bool CleanupObserved,
    bool RuntimeLoadContextTornDown,
    bool AssemblyReferencesCleared,
    bool RegistryCleared,
    int ResidualPatchOwners);

public sealed record WatcherStage5Evidence
{
    public const string SchemaName = "watcher-stage5-reward-teardown/v1";
    public const string CanonicalTargetGameVersion = "0.113.1";
    public const string CanonicalGameCommit = "d09d48e5";
    public const long CanonicalMainAssemblyHash = 358281912;

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string ModId { get; init; } = "Watcher";
    public string ModVersion { get; init; } = "";
    public string Terminal { get; init; } = "";
    public int ContentUnitCount { get; init; }
    public int CoveredContentUnitCount { get; init; }
    public string Seed { get; init; } = "";
    public string NativeBuildId { get; init; } = "";
    public string BuildContentKey { get; init; } = "";
    public IReadOnlyList<string> Events { get; init; } = [];
    public IReadOnlyList<WatcherStage5RewardObservation> Rewards { get; init; } = [];
    public IReadOnlyList<WatcherStage5CardCostObservation> CardCosts { get; init; } = [];
    public WatcherStage5TeardownObservation Teardown { get; init; } = new(false, false, false, false, false, -1);
    public string? PrimaryDigest { get; init; }
    public string? RepeatDigest { get; init; }
    public string? ReplayDigest { get; init; }
    public string EvidencePath { get; init; } = "";
    public string? FailureCode { get; init; }
    public string? FailureMessage { get; init; }
    public string? FailureDigest { get; init; }
    public string? FailureEvidencePath { get; init; }
    public string? ReproductionInput { get; init; }
    public string? FollowUpScope { get; init; }
    public string InputDigest { get; init; } = "";
    public string EvidenceDigest { get; init; } = "";

    public WatcherStage5Evidence WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest()
    {
        var normalized = this with { EvidenceDigest = "" };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static WatcherStage5Evidence FromJson(string json) =>
        JsonSerializer.Deserialize<WatcherStage5Evidence>(json, JsonOptions)
        ?? throw new InvalidDataException("Watcher stage 5 evidence JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported Watcher stage 5 evidence schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Watcher stage 5 profile ID is required.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("Watcher stage 5 profile digest is malformed.");
        if (TargetGameVersion != CanonicalTargetGameVersion || GameCommit != CanonicalGameCommit || MainAssemblyHash != CanonicalMainAssemblyHash)
            errors.Add("Watcher stage 5 game identity does not match canonical v0.113.1 build.");
        if (string.IsNullOrWhiteSpace(SnapshotId) || !CanonicalInputProfileV1.IsSha256(SnapshotContentSha256) ||
            !CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256))
            errors.Add("Watcher stage 5 snapshot identity is incomplete.");
        if (ModId != "Watcher" || string.IsNullOrWhiteSpace(ModVersion)) errors.Add("Watcher Mod identity is incomplete.");
        if (TargetGameVersion != WatcherStage6Constants.TargetGameVersion || GameCommit != WatcherStage6Constants.GameCommit || MainAssemblyHash != WatcherStage6Constants.MainAssemblyHash)
            errors.Add("Watcher stage 5 game identity is not the active canonical profile.");
        if (SnapshotId != WatcherStage6Constants.SnapshotId || !string.Equals(SnapshotContentSha256, WatcherStage6Constants.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase) || !string.Equals(SnapshotManifestSha256, WatcherStage6Constants.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add("Watcher stage 5 snapshot identity is not the active canonical profile.");
        if (string.IsNullOrWhiteSpace(Seed)) errors.Add("Watcher stage 5 seed is required.");
        if (string.IsNullOrWhiteSpace(NativeBuildId) || string.IsNullOrWhiteSpace(BuildContentKey))
            errors.Add("Watcher stage 5 native build identity is required.");
        if (string.IsNullOrWhiteSpace(EvidencePath) || string.IsNullOrWhiteSpace(InputDigest) || !CanonicalInputProfileV1.IsSha256(InputDigest))
            errors.Add("Watcher stage 5 evidence path or input digest is missing.");
        if (!string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase))
            errors.Add("Watcher stage 5 evidence digest does not match its content.");
        if (Events.Distinct(StringComparer.Ordinal).Count() != Events.Count)
            errors.Add("Watcher stage 5 events must be unique.");
        foreach (var reward in Rewards)
        {
            if (string.IsNullOrWhiteSpace(reward.RewardId) || string.IsNullOrWhiteSpace(reward.Kind) || string.IsNullOrWhiteSpace(reward.EvidenceRef))
                errors.Add("Watcher stage 5 reward evidence is incomplete.");
            if (reward.OfferedChoiceIds.Any(string.IsNullOrWhiteSpace) || reward.OfferedChoiceIds.Distinct(StringComparer.Ordinal).Count() != reward.OfferedChoiceIds.Count)
                errors.Add($"Watcher reward {reward.RewardId} has invalid choices.");
            if (reward.SelectedChoiceId is not null && !reward.OfferedChoiceIds.Contains(reward.SelectedChoiceId, StringComparer.Ordinal))
                errors.Add($"Watcher reward {reward.RewardId} selected an unoffered choice.");
        }
        foreach (var card in CardCosts)
        {
            if (string.IsNullOrWhiteSpace(card.CardId) || string.IsNullOrWhiteSpace(card.EvidenceRef)) errors.Add("Watcher card cost evidence is incomplete.");
            if (card.CanonicalCost < 0 && card.CanonicalCost != -1) errors.Add($"Watcher card {card.CardId} has an invalid negative canonical cost.");
            if (card.CanonicalCost == -1 && !card.IsGeneratedToken) errors.Add($"Watcher card {card.CardId} uses -1 without token classification.");
        }
        if (Teardown.ResidualPatchOwners < 0) errors.Add("Watcher stage 5 residual patch owner count is invalid.");
        if (FailureCode is not null && (string.IsNullOrWhiteSpace(FailureDigest) || string.IsNullOrWhiteSpace(FailureEvidencePath)))
            errors.Add("Watcher failure evidence requires a digest and evidence path.");
        if (profile is not null)
        {
            if (ProfileId != profile.ProfileId) errors.Add("Watcher stage 5 profile ID does not match canonical profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("Watcher stage 5 profile digest does not match canonical profile.");
            if (TargetGameVersion != profile.TargetGameVersion || GameCommit != profile.GameCommit || MainAssemblyHash != profile.MainAssemblyHash)
                errors.Add("Watcher stage 5 game identity does not match canonical profile.");
            if (SnapshotId != profile.SnapshotId || !string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
                errors.Add("Watcher stage 5 snapshot identity does not match canonical profile.");
        }
        return errors;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };
}

public sealed record WatcherStage5GateReport(
    WatcherStage5GateStatus FlowGate,
    WatcherStage5GateStatus ContentGate,
    WatcherStage5GateStatus StabilityGate,
    WatcherStage5GateStatus Overall,
    string? StableErrorCode,
    string? ErrorMessage,
    IReadOnlyList<string> EvidenceGaps)
{
    public bool IsPass => Overall == WatcherStage5GateStatus.Pass;
}

public static class WatcherStage5Evaluator
{
    private static readonly string[] RequiredEvents =
    ["character-selected", "initial-state", "battle-victory", "reward-boundary", "leave-combat", "cleanup", "teardown", "replay"];

    public static WatcherStage5GateReport Evaluate(WatcherStage5Evidence evidence, CanonicalInputProfileV1? profile = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        var gaps = new List<string>();
        var validation = evidence.Validate(profile);
        if (validation.Count > 0)
            return new(WatcherStage5GateStatus.RuntimeFailure, WatcherStage5GateStatus.RuntimeFailure, WatcherStage5GateStatus.RuntimeFailure,
                WatcherStage5GateStatus.RuntimeFailure, "WATCHER-EVIDENCE-INVALID", string.Join("; ", validation), validation);

        var missingEvents = RequiredEvents.Where(x => !evidence.Events.Contains(x, StringComparer.Ordinal)).ToArray();
        if (missingEvents.Length > 0) gaps.AddRange(missingEvents.Select(x => $"missing event: {x}"));
        var flow = missingEvents.Length == 0 && (evidence.Terminal is "RunVictory" or "Death") &&
                   evidence.Teardown.LeaveCombatObserved && evidence.Teardown.CleanupObserved &&
                   evidence.Teardown.RuntimeLoadContextTornDown && evidence.Teardown.AssemblyReferencesCleared &&
                   evidence.Teardown.RegistryCleared && evidence.Teardown.ResidualPatchOwners == 0
            ? WatcherStage5GateStatus.Pass : WatcherStage5GateStatus.Partial;
        if (evidence.FailureCode is not null) flow = WatcherStage5GateStatus.RuntimeFailure;

        var tokenCards = evidence.CardCosts.Where(x => x.CanonicalCost == -1 && x.IsGeneratedToken).ToArray();
        var content = tokenCards.Length == 0 && evidence.ContentUnitCount > 0 &&
                      evidence.ContentUnitCount == evidence.CoveredContentUnitCount && evidence.Rewards.Count > 0
            ? WatcherStage5GateStatus.Pass : WatcherStage5GateStatus.Partial;
        if (tokenCards.Length > 0)
        {
            gaps.AddRange(tokenCards.Select(x => $"negative canonical-cost token unsupported: {x.CardId}"));
            content = WatcherStage5GateStatus.Unsupported;
        }

        var stable = !string.IsNullOrWhiteSpace(evidence.PrimaryDigest) &&
                     evidence.PrimaryDigest == evidence.RepeatDigest && evidence.PrimaryDigest == evidence.ReplayDigest
            ? WatcherStage5GateStatus.Pass : WatcherStage5GateStatus.Partial;
        if (string.IsNullOrWhiteSpace(evidence.PrimaryDigest) || string.IsNullOrWhiteSpace(evidence.ReplayDigest)) gaps.Add("primary/repeat/replay digest is incomplete");

        var overall = flow == WatcherStage5GateStatus.RuntimeFailure ? flow :
            content == WatcherStage5GateStatus.Unsupported ? content :
            flow == WatcherStage5GateStatus.Pass && content == WatcherStage5GateStatus.Pass && stable == WatcherStage5GateStatus.Pass
                ? WatcherStage5GateStatus.Pass : WatcherStage5GateStatus.Partial;
        var code = overall == WatcherStage5GateStatus.Unsupported ? "WATCHER-TOKEN-COST-UNSUPPORTED" :
            overall == WatcherStage5GateStatus.RuntimeFailure ? evidence.FailureCode ?? "WATCHER-RUNTIME-FAILURE" : null;
        return new(flow, content, stable, overall, code, gaps.Count == 0 ? null : string.Join("; ", gaps), gaps);
    }
}
