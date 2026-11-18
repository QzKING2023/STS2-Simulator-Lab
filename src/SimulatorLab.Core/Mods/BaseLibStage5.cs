using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core.Mods;

public enum BaseLibStage5Status
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
}

public enum BaseLibLifecycleStatus
{
    Pass,
    Partial,
    Unobserved,
    Unsupported,
    RuntimeFailure,
}

public sealed record BaseLibAssemblyEvidenceV1(
    string ModId,
    string RelativePath,
    string AssemblyName,
    string AssemblyVersion,
    string Sha256);

public sealed record BaseLibRegistrationEvidenceV1(
    bool ManifestRegistrationObserved,
    bool NativeRegistrationObserved,
    bool DependencyDeclared,
    bool HelperManifestObserved,
    bool AssemblyCandidatesSelected,
    string RegistrationIdentity,
    IReadOnlyList<BaseLibAssemblyEvidenceV1> Assemblies);

public sealed record BaseLibLifecycleEvidenceV1(
    BaseLibLifecycleStatus Registration,
    BaseLibLifecycleStatus Initialization,
    BaseLibLifecycleStatus MinimalAction,
    BaseLibLifecycleStatus Cleanup,
    BaseLibLifecycleStatus Failure);

/// <summary>
/// Profile-bound S5A evidence for BaseLib and BaseLibCompatibilityHelper.
/// Static registration and native lifecycle observations are kept separate so
/// a native crash cannot be promoted to an action or cleanup success.
/// </summary>
public sealed record BaseLibStage5EvidenceV1
{
    public const string SchemaName = "phase5a-baselib-evidence/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public string InputDigest { get; init; } = "";
    public string BuildId { get; init; } = "";
    public string RegistrationIdentity { get; init; } = "";
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public IReadOnlyList<string> ObservedLoadOrder { get; init; } = [];
    public BaseLibRegistrationEvidenceV1 Registration { get; init; } = new(false, false, false, false, false, "", []);
    public BaseLibLifecycleEvidenceV1 Lifecycle { get; init; } = new(BaseLibLifecycleStatus.Unobserved, BaseLibLifecycleStatus.Unobserved, BaseLibLifecycleStatus.Unobserved, BaseLibLifecycleStatus.Unobserved, BaseLibLifecycleStatus.Unobserved);
    public bool InitializationEntered { get; init; }
    public bool InitializationCompleted { get; init; }
    public bool MinimalActionObserved { get; init; }
    public bool CleanupObserved { get; init; }
    public bool FailureObserved { get; init; }
    public bool FalseTerminalEmitted { get; init; }
    public int RawExitCode { get; init; }
    public string NativeStop { get; init; } = "";
    public string StableErrorCode { get; init; } = "";
    public string FailureReason { get; init; } = "";
    public string WorkerEvidencePath { get; init; } = "";
    public string NativeRunEvidencePath { get; init; } = "";
    public string ProcessEvidencePath { get; init; } = "";
    public string FailureEvidencePath { get; init; } = "";
    public string Reproduction { get; init; } = "";
    public string FollowUpScope { get; init; } = "";
    public BaseLibStage5Status Status { get; init; }
    public string EvidenceDigest { get; init; } = "";

    public BaseLibStage5EvidenceV1 WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest()
    {
        var normalized = this with { EvidenceDigest = "" };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static BaseLibStage5EvidenceV1 FromJson(string json) =>
        JsonSerializer.Deserialize<BaseLibStage5EvidenceV1>(json, JsonOptions)
        ?? throw new InvalidDataException("BaseLib S5A evidence JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported BaseLib S5A evidence schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("BaseLib S5A profile ID is required.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("BaseLib S5A profile digest is malformed.");
        if (!CanonicalInputProfileV1.IsSha256(InputDigest)) errors.Add("BaseLib S5A input digest is malformed.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion) || string.IsNullOrWhiteSpace(GameCommit) || MainAssemblyHash <= 0)
            errors.Add("BaseLib S5A game identity is incomplete.");
        if (TargetGameVersion != "0.113.1") errors.Add("BaseLib S5A target must be canonical 0.113.1.");
        if (string.IsNullOrWhiteSpace(SnapshotId) || !CanonicalInputProfileV1.IsSha256(SnapshotContentSha256) || !CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256))
            errors.Add("BaseLib S5A snapshot identity is incomplete.");
        if (!string.Equals(RegistrationIdentity, "REG.BaseLib.v3.4.8#1@0.113.1", StringComparison.Ordinal))
            errors.Add("BaseLib S5A registration identity is not the canonical 0.113.1 identity.");
        if (!DependencyClosure.SequenceEqual(["BaseLib", "BaseLibCompatibilityHelper"]))
            errors.Add("BaseLib S5A dependency closure must contain BaseLib and its helper in canonical order.");
        if (ObservedLoadOrder.Count == 0 || ObservedLoadOrder.Distinct(StringComparer.Ordinal).Count() != ObservedLoadOrder.Count)
            errors.Add("BaseLib S5A observed load order must be non-empty and unique.");
        if (!Registration.ManifestRegistrationObserved || !Registration.NativeRegistrationObserved || !Registration.DependencyDeclared || !Registration.HelperManifestObserved || !Registration.AssemblyCandidatesSelected)
            errors.Add("BaseLib S5A registration evidence is incomplete.");
        if (Registration.RegistrationIdentity != RegistrationIdentity || Registration.Assemblies.Count != 2)
            errors.Add("BaseLib S5A registration identity or assembly evidence is incomplete.");
        if (Lifecycle.Registration != BaseLibLifecycleStatus.Pass)
            errors.Add("BaseLib S5A registration lifecycle must be PASS.");
        if (Lifecycle.Initialization == BaseLibLifecycleStatus.Pass && !InitializationCompleted)
            errors.Add("BaseLib S5A cannot pass initialization without completion evidence.");
        if (MinimalActionObserved && Lifecycle.MinimalAction != BaseLibLifecycleStatus.Pass)
            errors.Add("BaseLib S5A action evidence is internally inconsistent.");
        if (CleanupObserved && Lifecycle.Cleanup != BaseLibLifecycleStatus.Pass)
            errors.Add("BaseLib S5A cleanup evidence is internally inconsistent.");
        if (FailureObserved && Lifecycle.Failure == BaseLibLifecycleStatus.Unobserved)
            errors.Add("BaseLib S5A observed failure must have a failure lifecycle status.");
        if (Status is not BaseLibStage5Status.Pass)
        {
            if (string.IsNullOrWhiteSpace(StableErrorCode)) errors.Add("BaseLib S5A non-pass status requires a stable error code.");
            if (string.IsNullOrWhiteSpace(Reproduction)) errors.Add("BaseLib S5A non-pass status requires reproduction input.");
            if (string.IsNullOrWhiteSpace(FollowUpScope)) errors.Add("BaseLib S5A non-pass status requires follow-up scope.");
            if (string.IsNullOrWhiteSpace(FailureEvidencePath)) errors.Add("BaseLib S5A non-pass status requires failure evidence.");
        }
        if (FailureObserved && FalseTerminalEmitted) errors.Add("BaseLib S5A failure evidence must not emit a false terminal.");
        if (!string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("BaseLib S5A evidence digest does not match content.");
        if (profile is not null)
        {
            if (ProfileId != profile.ProfileId) errors.Add("BaseLib S5A profile ID does not match canonical profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("BaseLib S5A profile digest does not match canonical profile.");
            if (TargetGameVersion != profile.TargetGameVersion || GameCommit != profile.GameCommit || MainAssemblyHash != profile.MainAssemblyHash)
                errors.Add("BaseLib S5A game identity does not match canonical profile.");
            if (SnapshotId != profile.SnapshotId || SnapshotContentSha256 != profile.SnapshotContentSha256 || SnapshotManifestSha256 != profile.SnapshotManifestSha256)
                errors.Add("BaseLib S5A snapshot identity does not match canonical profile.");
            if (!DependencyClosure.All(profile.DependencyClosure.Contains)) errors.Add("BaseLib S5A dependency closure exceeds canonical profile closure.");
        }
        return errors;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    static BaseLibStage5EvidenceV1()
    {
        JsonOptions.Converters.Add(new JsonStringEnumConverter());
    }
}
