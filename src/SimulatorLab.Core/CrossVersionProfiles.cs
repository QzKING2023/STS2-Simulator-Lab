using System.Text.Json.Serialization;

namespace SimulatorLab.Core;

/// <summary>
/// Shared loader/adapter identity for a set of patch versions. Family
/// membership says which runtime rules may be reused; it does not make the
/// patches data-equivalent.
/// </summary>
public sealed record RuntimeCompatibilityFamilyV1
{
    public const string SchemaName = "runtime-compatibility-family/v1";

    public string Schema { get; init; } = SchemaName;
    public string FamilyId { get; init; } = "";
    public string AdapterVersion { get; init; } = "";
    public IReadOnlyList<string> TargetGameVersions { get; init; } = [];

    public List<string> Validate(string? targetGameVersion = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported runtime compatibility family schema.");
        if (string.IsNullOrWhiteSpace(FamilyId)) errors.Add("Runtime compatibility family ID is missing.");
        if (string.IsNullOrWhiteSpace(AdapterVersion)) errors.Add("Runtime compatibility family adapter version is missing.");
        if (TargetGameVersions.Count == 0 || TargetGameVersions.Any(string.IsNullOrWhiteSpace) ||
            TargetGameVersions.Distinct(StringComparer.Ordinal).Count() != TargetGameVersions.Count)
            errors.Add("Runtime compatibility family target versions are missing or duplicated.");
        if (targetGameVersion is not null && !TargetGameVersions.Contains(targetGameVersion, StringComparer.Ordinal))
            errors.Add($"Runtime compatibility family does not include target game version '{targetGameVersion}'.");
        return errors;
    }
}

/// <summary>
/// Patch-specific gameplay data identity. A data profile is deliberately
/// separate from the runtime family so a loader PASS cannot imply numerical
/// or content correctness for another patch.
/// </summary>
public sealed record DataProfileV1
{
    public const string SchemaName = "data-profile/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string ContentDigest { get; init; } = "";
    public string? DifferenceDigest { get; init; }
    public IReadOnlyList<string> EvidenceRefs { get; init; } = [];

    [JsonIgnore]
    public string DataDigest => ContentDigest;

    public List<string> Validate(string? targetGameVersion = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported data profile schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Data profile ID is missing.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("Data profile target game version is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ContentDigest)) errors.Add("Data profile content digest is missing or malformed.");
        if (DifferenceDigest is not null && !CanonicalInputProfileV1.IsSha256(DifferenceDigest))
            errors.Add("Data profile difference digest is malformed.");
        if (EvidenceRefs.Count == 0 || EvidenceRefs.Any(string.IsNullOrWhiteSpace) || EvidenceRefs.Distinct(StringComparer.Ordinal).Count() != EvidenceRefs.Count)
            errors.Add("Data profile evidence references are missing or duplicated.");
        if (targetGameVersion is not null && !string.Equals(TargetGameVersion, targetGameVersion, StringComparison.Ordinal))
            errors.Add($"Data profile target game version does not match '{targetGameVersion}'.");
        return errors;
    }
}
