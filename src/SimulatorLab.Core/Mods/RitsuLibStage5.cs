using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// Profile-bound observations for the reusable RitsuLib foundation. The
/// evidence seam carries hashes and lifecycle observations only. It does not
/// load a Mod assembly or retain native objects.
/// </summary>
public enum RitsuLibFoundationStatus
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
}

public sealed record RitsuLibVariantEvidence(
    string TargetGameVersion,
    string RelativeDirectory,
    string RuntimeAssemblySha256,
    string CoreAssemblySha256,
    bool Selected,
    string EvidenceRef);

public sealed record RitsuLibHookEvidence(
    string HookId,
    string TargetType,
    string RegistrationMethod,
    bool Registered,
    bool Invoked,
    string EvidenceRef);

public sealed record RitsuLibRegistrationEvidence(
    string RegistrationId,
    string AssemblyName,
    string TypeName,
    bool Registered,
    bool Resolved,
    string EvidenceRef);

public sealed record RitsuLibPersistenceEvidence(
    string Key,
    string Scope,
    bool SaveObserved,
    bool LoadObserved,
    bool RoundTripEqual,
    bool ProfileIsolated,
    string EvidenceRef);

public sealed record RitsuLibCleanupEvidence(
    bool HooksDetached,
    bool RegistryCleared,
    bool RuntimeLoadContextTornDown,
    bool HostReferencesCleared,
    int ResidualPatchOwners);

public sealed record RitsuLibFoundationEvidence
{
    public const string SchemaName = "ritsulib-stage5-foundation/v1";
    public const string CanonicalTargetGameVersion = "0.113.1";
    public const string RitsuLibId = "STS2-RitsuLib";
    public const string HistoricalTargetGameVersion = "0.111.0";
    public const string RequiredUnsupportedCode = "SNAPSHOT-VARIANT-UNSUPPORTED";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string ModId { get; init; } = RitsuLibId;
    public string ModVersion { get; init; } = "";
    public string TargetVariantDirectory { get; init; } = "compat/0.113.1";
    public IReadOnlyList<RitsuLibVariantEvidence> Variants { get; init; } = [];
    public IReadOnlyList<RitsuLibHookEvidence> Hooks { get; init; } = [];
    public IReadOnlyList<RitsuLibRegistrationEvidence> Registrations { get; init; } = [];
    public IReadOnlyList<RitsuLibPersistenceEvidence> Persistence { get; init; } = [];
    public RitsuLibCleanupEvidence Cleanup { get; init; } = new(false, false, false, false, -1);
    public RitsuLibFoundationStatus Status { get; init; }
    public string? StableErrorCode { get; init; }
    public string? ReproductionInput { get; init; }
    public string? FollowUpScope { get; init; }
    public string EvidencePath { get; init; } = "";
    public string InputDigest { get; init; } = "";
    public string EvidenceDigest { get; init; } = "";

    public RitsuLibFoundationEvidence WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest()
    {
        var normalized = this with { EvidenceDigest = "" };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static RitsuLibFoundationEvidence FromJson(string json) =>
        JsonSerializer.Deserialize<RitsuLibFoundationEvidence>(json, JsonOptions)
        ?? throw new InvalidDataException("RitsuLib foundation evidence JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported RitsuLib foundation evidence schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("RitsuLib foundation profile ID is required.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("RitsuLib foundation profile digest is malformed.");
        if (TargetGameVersion != CanonicalTargetGameVersion) errors.Add("RitsuLib foundation target must be exactly 0.113.1.");
        if (string.IsNullOrWhiteSpace(GameCommit) || MainAssemblyHash <= 0) errors.Add("RitsuLib foundation game identity is incomplete.");
        if (string.IsNullOrWhiteSpace(SnapshotId) || !CanonicalInputProfileV1.IsSha256(SnapshotContentSha256) || !CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256))
            errors.Add("RitsuLib foundation snapshot identity is incomplete.");
        if (ModId != RitsuLibId || string.IsNullOrWhiteSpace(ModVersion)) errors.Add("RitsuLib identity is incomplete.");
        if (string.IsNullOrWhiteSpace(TargetVariantDirectory)) errors.Add("RitsuLib target variant directory is required.");
        if (!CanonicalInputProfileV1.IsSha256(InputDigest)) errors.Add("RitsuLib foundation input digest is malformed.");
        if (string.IsNullOrWhiteSpace(EvidencePath)) errors.Add("RitsuLib foundation evidence path is required.");
        if (!string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("RitsuLib foundation evidence digest does not match its content.");

        if (Variants.Count == 0) errors.Add("RitsuLib variant observations are required.");
        if (Variants.Select(x => x.TargetGameVersion).Distinct(StringComparer.Ordinal).Count() != Variants.Count)
            errors.Add("RitsuLib variant observations must have unique target versions.");
        foreach (var variant in Variants)
        {
            if (string.IsNullOrWhiteSpace(variant.TargetGameVersion) || string.IsNullOrWhiteSpace(variant.RelativeDirectory) || string.IsNullOrWhiteSpace(variant.EvidenceRef))
                errors.Add("RitsuLib variant observation is incomplete.");
            if (!CanonicalInputProfileV1.IsSha256(variant.RuntimeAssemblySha256) || !CanonicalInputProfileV1.IsSha256(variant.CoreAssemblySha256))
                errors.Add($"RitsuLib variant {variant.TargetGameVersion} assembly hashes are malformed.");
            if (variant.Selected && !string.Equals(variant.TargetGameVersion, TargetGameVersion, StringComparison.Ordinal))
                errors.Add("RitsuLib selected variant does not match the canonical target.");
        }
        var historical = Variants.Where(x => x.TargetGameVersion == HistoricalTargetGameVersion).ToArray();
        if (historical.Length != 1) errors.Add("Historical 0.111.0 RitsuLib lineage must be retained exactly once.");
        if (Variants.Count(x => x.TargetGameVersion == TargetGameVersion) > 1) errors.Add("RitsuLib exact target variant is duplicated.");

        foreach (var hook in Hooks)
        {
            if (string.IsNullOrWhiteSpace(hook.HookId) || string.IsNullOrWhiteSpace(hook.TargetType) || string.IsNullOrWhiteSpace(hook.RegistrationMethod) || string.IsNullOrWhiteSpace(hook.EvidenceRef))
                errors.Add("RitsuLib hook observation is incomplete.");
        }
        foreach (var registration in Registrations)
        {
            if (string.IsNullOrWhiteSpace(registration.RegistrationId) || string.IsNullOrWhiteSpace(registration.AssemblyName) || string.IsNullOrWhiteSpace(registration.TypeName) || string.IsNullOrWhiteSpace(registration.EvidenceRef))
                errors.Add("RitsuLib registration observation is incomplete.");
        }
        foreach (var persistence in Persistence)
        {
            if (string.IsNullOrWhiteSpace(persistence.Key) || string.IsNullOrWhiteSpace(persistence.Scope) || string.IsNullOrWhiteSpace(persistence.EvidenceRef))
                errors.Add("RitsuLib persistence observation is incomplete.");
        }
        if (Cleanup.ResidualPatchOwners < 0) errors.Add("RitsuLib residual patch owner count is invalid.");

        var hasExactVariant = Variants.Any(x => x.TargetGameVersion == TargetGameVersion);
        if (Status == RitsuLibFoundationStatus.Pass && !hasExactVariant)
            errors.Add("Passing RitsuLib foundation evidence requires an exact 0.113.1 variant.");
        if (Status == RitsuLibFoundationStatus.Pass && Variants.Count(x => x is { Selected: true, TargetGameVersion: CanonicalTargetGameVersion }) != 1)
            errors.Add("Passing RitsuLib foundation evidence requires one selected exact variant.");
        if (Status == RitsuLibFoundationStatus.Pass && (Hooks.Count == 0 || Hooks.Any(x => !x.Registered || !x.Invoked)))
            errors.Add("Passing RitsuLib foundation evidence requires registered and invoked hooks.");
        if (Status == RitsuLibFoundationStatus.Pass && (Registrations.Count == 0 || Registrations.Any(x => !x.Registered || !x.Resolved)))
            errors.Add("Passing RitsuLib foundation evidence requires resolved registrations.");
        if (Status == RitsuLibFoundationStatus.Pass && (Persistence.Count == 0 || Persistence.Any(x => !x.SaveObserved || !x.LoadObserved || !x.RoundTripEqual || !x.ProfileIsolated)))
            errors.Add("Passing RitsuLib foundation evidence requires profile-isolated persistence round trips.");
        if (Status == RitsuLibFoundationStatus.Pass && (!Cleanup.HooksDetached || !Cleanup.RegistryCleared || !Cleanup.RuntimeLoadContextTornDown || !Cleanup.HostReferencesCleared || Cleanup.ResidualPatchOwners != 0))
            errors.Add("Passing RitsuLib foundation evidence requires complete cleanup.");
        if (Status == RitsuLibFoundationStatus.Unsupported && hasExactVariant)
            errors.Add("Unsupported RitsuLib foundation evidence cannot claim an observed exact target variant.");
        if (Status is not RitsuLibFoundationStatus.Pass)
        {
            if (string.IsNullOrWhiteSpace(StableErrorCode)) errors.Add("Non-pass RitsuLib foundation evidence requires a stable error code.");
            if (string.IsNullOrWhiteSpace(ReproductionInput)) errors.Add("Non-pass RitsuLib foundation evidence requires reproduction input.");
            if (string.IsNullOrWhiteSpace(FollowUpScope)) errors.Add("Non-pass RitsuLib foundation evidence requires follow-up scope.");
        }
        if (profile is not null)
        {
            if (ProfileId != profile.ProfileId) errors.Add("RitsuLib foundation profile ID does not match canonical profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("RitsuLib foundation profile digest does not match canonical profile.");
            if (TargetGameVersion != profile.TargetGameVersion || GameCommit != profile.GameCommit || MainAssemblyHash != profile.MainAssemblyHash)
                errors.Add("RitsuLib foundation game identity does not match canonical profile.");
            if (SnapshotId != profile.SnapshotId || !string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase) || !string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
                errors.Add("RitsuLib foundation snapshot identity does not match canonical profile.");
        }
        return errors;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    static RitsuLibFoundationEvidence()
    {
        JsonOptions.Converters.Add(new JsonStringEnumConverter());
    }
}

public sealed record RitsuLibFoundationAssessment(
    RitsuLibFoundationStatus Status,
    string? StableErrorCode,
    string? Message,
    IReadOnlyList<string> Gaps)
{
    public bool IsPass => Status == RitsuLibFoundationStatus.Pass;
}

public static class RitsuLibFoundationEvaluator
{
    public static RitsuLibFoundationAssessment Evaluate(RitsuLibFoundationEvidence evidence, CanonicalInputProfileV1? profile = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        var validation = evidence.Validate(profile);
        if (validation.Count > 0)
            return new(RitsuLibFoundationStatus.RuntimeFailure, "RITSULIB-EVIDENCE-INVALID", string.Join("; ", validation), validation);

        var gaps = new List<string>();
        var exact = evidence.Variants.SingleOrDefault(x => x.TargetGameVersion == evidence.TargetGameVersion);
        if (exact is null)
            gaps.Add("exact compat/0.113.1 variant is absent");
        if (evidence.Hooks.Any(x => !x.Registered || !x.Invoked)) gaps.Add("one or more required hooks were not registered and invoked");
        if (evidence.Registrations.Any(x => !x.Registered || !x.Resolved)) gaps.Add("one or more required registrations were not resolved");
        if (evidence.Persistence.Any(x => !x.SaveObserved || !x.LoadObserved || !x.RoundTripEqual || !x.ProfileIsolated)) gaps.Add("one or more persistence round trips are incomplete");
        if (!evidence.Cleanup.HooksDetached || !evidence.Cleanup.RegistryCleared || !evidence.Cleanup.RuntimeLoadContextTornDown || !evidence.Cleanup.HostReferencesCleared || evidence.Cleanup.ResidualPatchOwners != 0)
            gaps.Add("cleanup boundary is incomplete");

        if (exact is null)
            return new(RitsuLibFoundationStatus.Unsupported, global::SimulatorLab.Core.Mods.RitsuLibFoundationEvidence.RequiredUnsupportedCode, "Current profile has no exact RitsuLib compat/0.113.1 variant.", gaps);
        if (gaps.Count == 0)
            return new(RitsuLibFoundationStatus.Pass, null, null, gaps);
        return new(RitsuLibFoundationStatus.Partial, "RITSULIB-CAPABILITY-INCOMPLETE", string.Join("; ", gaps), gaps);
    }
}
