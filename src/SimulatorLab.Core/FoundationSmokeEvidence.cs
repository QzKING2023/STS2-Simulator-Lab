using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core;

public enum FoundationSmokeStatus
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
}

public sealed record FoundationAssemblyOwnershipV1(
    string AssemblyName,
    string ModId,
    string LoadContext,
    string RelativePath);

public sealed record FoundationCleanupEvidenceV1(
    bool ObserverDetached,
    bool RegistryCleared,
    bool RuntimeLoadContextTornDown,
    bool HostReferencesCleared,
    int ResidualPatchOwners);

/// <summary>
/// Public evidence seam for a fresh-process shared-foundation smoke run.
/// It records observations made by the isolated runner without carrying any
/// Mod assembly or native object into Core.
/// </summary>
public sealed record FoundationSmokeEvidenceV1
{
    public const string SchemaName = "foundation-smoke-evidence/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string ModId { get; init; } = "";
    public string TargetAssembly { get; init; } = "";
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public IReadOnlyList<string> LoadOrder { get; init; } = [];
    public IReadOnlyList<FoundationAssemblyOwnershipV1> AssemblyOwnership { get; init; } = [];
    public string MinimalAction { get; init; } = "";
    public FoundationCleanupEvidenceV1 Cleanup { get; init; } = new(false, false, false, false, -1);
    public FoundationSmokeStatus Status { get; init; }
    public string? StableErrorCode { get; init; }
    public string? ReproductionInput { get; init; }
    public string EvidencePath { get; init; } = "";
    public string? FollowUpScope { get; init; }
    public string InputDigest { get; init; } = "";
    public string EvidenceDigest { get; init; } = "";

    public FoundationSmokeEvidenceV1 WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest()
    {
        var normalized = this with { EvidenceDigest = "" };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static FoundationSmokeEvidenceV1 FromJson(string json) =>
        JsonSerializer.Deserialize<FoundationSmokeEvidenceV1>(json, JsonOptions)
        ?? throw new InvalidDataException("Foundation smoke evidence JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported foundation smoke evidence schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Foundation smoke evidence profile ID is required.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("Foundation smoke evidence profile digest is malformed.");
        if (!CanonicalInputProfileV1.IsSha256(InputDigest)) errors.Add("Foundation smoke evidence input digest is malformed.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion) || string.IsNullOrWhiteSpace(GameCommit) || MainAssemblyHash <= 0)
            errors.Add("Foundation smoke evidence game identity is incomplete.");
        if (string.IsNullOrWhiteSpace(ModId) || string.IsNullOrWhiteSpace(TargetAssembly))
            errors.Add("Foundation smoke evidence Mod and target assembly are required.");
        if (DependencyClosure.Count == 0 || DependencyClosure.Distinct(StringComparer.Ordinal).Count() != DependencyClosure.Count)
            errors.Add("Foundation smoke evidence dependency closure must be non-empty and unique.");
        if (!DependencyClosure.Contains(ModId, StringComparer.Ordinal)) errors.Add("Foundation smoke evidence dependency closure must contain the target Mod.");
        if (LoadOrder.Count == 0 && Status is FoundationSmokeStatus.Pass)
            errors.Add("Passing foundation smoke evidence requires a non-empty load order.");
        if (LoadOrder.Distinct(StringComparer.Ordinal).Count() != LoadOrder.Count)
            errors.Add("Foundation smoke evidence load order must be unique.");
        if (LoadOrder.Count > 0 && (!LoadOrder.All(DependencyClosure.Contains) || !DependencyClosure.All(LoadOrder.Contains)))
            errors.Add("Foundation smoke evidence load order must cover exactly the dependency closure.");
        if (AssemblyOwnership.Count == 0 && Status is FoundationSmokeStatus.Pass)
            errors.Add("Passing foundation smoke evidence requires assembly ownership evidence.");
        foreach (var owner in AssemblyOwnership)
        {
            if (string.IsNullOrWhiteSpace(owner.AssemblyName) || string.IsNullOrWhiteSpace(owner.ModId) ||
                string.IsNullOrWhiteSpace(owner.LoadContext) || string.IsNullOrWhiteSpace(owner.RelativePath))
                errors.Add("Foundation smoke evidence assembly ownership is incomplete.");
        }
        var ownedAssemblies = AssemblyOwnership.Select(x => x.AssemblyName).ToHashSet(StringComparer.Ordinal);
        if (LoadOrder.Count > 0 && LoadOrder.Any(x => !ownedAssemblies.Contains(x)))
            errors.Add("Foundation smoke evidence ownership must cover every loaded assembly.");
        if (Status is FoundationSmokeStatus.Pass &&
            (!ownedAssemblies.Contains(TargetAssembly) || !AssemblyOwnership.Any(x =>
                x.AssemblyName == TargetAssembly && x.ModId == ModId)))
            errors.Add("Foundation smoke evidence ownership must include the target assembly.");
        if (string.IsNullOrWhiteSpace(MinimalAction)) errors.Add("Foundation smoke evidence minimal action is required.");
        if (Cleanup.ResidualPatchOwners < 0) errors.Add("Foundation smoke evidence residual patch owner count is invalid.");
        if (string.IsNullOrWhiteSpace(EvidencePath)) errors.Add("Foundation smoke evidence path is required.");
        if (!string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("Foundation smoke evidence digest does not match its content.");
        if (profile is not null)
        {
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("Foundation smoke evidence profile ID does not match canonical profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("Foundation smoke evidence profile digest does not match canonical profile.");
            if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("Foundation smoke evidence target game version does not match canonical profile.");
            if (!string.Equals(GameCommit, profile.GameCommit, StringComparison.Ordinal)) errors.Add("Foundation smoke evidence game commit does not match canonical profile.");
            if (MainAssemblyHash != profile.MainAssemblyHash) errors.Add("Foundation smoke evidence main assembly hash does not match canonical profile.");
            if (!DependencyClosure.All(profile.DependencyClosure.Contains)) errors.Add("Foundation smoke evidence dependency closure exceeds canonical profile closure.");
        }
        if (Status is FoundationSmokeStatus.Pass &&
            (!Cleanup.ObserverDetached || !Cleanup.RegistryCleared || !Cleanup.RuntimeLoadContextTornDown || !Cleanup.HostReferencesCleared || Cleanup.ResidualPatchOwners != 0))
            errors.Add("Passing foundation smoke evidence requires complete cleanup.");
        if (Status is not FoundationSmokeStatus.Pass)
        {
            if (string.IsNullOrWhiteSpace(StableErrorCode)) errors.Add("Non-pass foundation smoke evidence requires a stable error code.");
            if (string.IsNullOrWhiteSpace(ReproductionInput)) errors.Add("Non-pass foundation smoke evidence requires reproduction input.");
            if (string.IsNullOrWhiteSpace(FollowUpScope)) errors.Add("Non-pass foundation smoke evidence requires follow-up scope.");
        }
        return errors;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    static FoundationSmokeEvidenceV1()
    {
        JsonOptions.Converters.Add(new JsonStringEnumConverter());
    }
}
