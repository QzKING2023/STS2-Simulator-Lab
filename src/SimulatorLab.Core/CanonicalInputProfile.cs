using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SimulatorLab.Core;

/// <summary>
/// Producer identities are part of a canonical input because changing an
/// observer or adapter can change the meaning of otherwise identical bytes.
/// </summary>
public sealed record CanonicalInputProducerLineageV1
{
    public string GameInput { get; init; } = "";
    public string Snapshot { get; init; } = "";
    public string Worker { get; init; } = "";
    public string Adapter { get; init; } = "";
    public string Collector { get; init; } = "";

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(GameInput)) errors.Add("Game input producer is missing.");
        if (string.IsNullOrWhiteSpace(Snapshot)) errors.Add("Snapshot producer is missing.");
        if (string.IsNullOrWhiteSpace(Worker)) errors.Add("Worker producer is missing.");
        if (string.IsNullOrWhiteSpace(Adapter)) errors.Add("Adapter producer is missing.");
        if (string.IsNullOrWhiteSpace(Collector)) errors.Add("Collector producer is missing.");
        return errors;
    }
}

/// <summary>
/// Versioned metadata for one immutable game/Mod input boundary. The profile
/// contains metadata and digests only; proprietary game and Mod bytes remain in
/// local ignored input roots.
/// </summary>
public sealed record CanonicalInputProfileV1
{
    public const string SchemaName = "canonical-input-profile/v1";
    private static readonly Regex VersionPattern = new("^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);
    private static readonly Regex IdPattern = new("^[A-Za-z0-9._:-]+$", RegexOptions.CultureInvariant);

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public long MainAssemblyHash { get; init; }
    public string GameReleaseInfoSha256 { get; init; } = "";
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string SnapshotManifestSha256 { get; init; } = "";
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public string Configuration { get; init; } = "";
    public IReadOnlyList<string> Seeds { get; init; } = [];
    public CanonicalInputProducerLineageV1 Producers { get; init; } = new();
    /// <summary>Optional for retained historical profiles; required together with DataProfile for new cross-version profiles.</summary>
    public RuntimeCompatibilityFamilyV1? RuntimeFamily { get; init; }
    /// <summary>Patch-specific data identity. Runtime family membership never substitutes for this value.</summary>
    public DataProfileV1? DataProfile { get; init; }
    /// <summary>Independent adapter producer version, kept separate from the runtime family ID.</summary>
    public string? AdapterVersion { get; init; }

    [JsonIgnore]
    public string? RuntimeFamilyId => RuntimeFamily?.FamilyId;
    [JsonIgnore]
    public string? DataProfileId => DataProfile?.ProfileId;
    [JsonIgnore]
    public string? DataProfileDigest => DataProfile?.ContentDigest;

    public CanonicalInputProfileV1 WithComputedDigest() => this with { ProfileDigest = ComputeDigest() };

    public string ComputeDigest() => StateDigest.Compute(this with { ProfileDigest = "" });

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(this, new JsonSerializerOptions(ProtocolJson.Options) { WriteIndented = indented });

    public static CanonicalInputProfileV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<CanonicalInputProfileV1>(json, ProtocolJson.Options)
            ?? throw new InvalidOperationException("Canonical input profile JSON is empty.");
    }

    public List<string> Validate(bool requireDigest = true)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported canonical input profile schema.");
        if (string.IsNullOrWhiteSpace(ProfileId) || !IdPattern.IsMatch(ProfileId)) errors.Add("Profile ID is missing or malformed.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion) || !VersionPattern.IsMatch(TargetGameVersion)) errors.Add("Target game version is missing or malformed.");
        if (string.IsNullOrWhiteSpace(GameCommit) || !GameCommit.All(Uri.IsHexDigit) || GameCommit.Length < 7) errors.Add("Game commit is missing or malformed.");
        if (MainAssemblyHash == 0) errors.Add("Main assembly hash is missing.");
        RequireSha(errors, GameReleaseInfoSha256, "game release info digest");
        if (string.IsNullOrWhiteSpace(SnapshotId)) errors.Add("Snapshot ID is missing.");
        RequireSha(errors, SnapshotContentSha256, "snapshot content digest");
        RequireSha(errors, SnapshotManifestSha256, "snapshot manifest digest");
        ValidateUnique(errors, DependencyClosure, "dependency closure");
        ValidateUnique(errors, Seeds, "seed set");
        errors.AddRange(Producers.Validate());
        if (RuntimeFamily is not null)
            errors.AddRange(RuntimeFamily.Validate(TargetGameVersion));
        if (DataProfile is not null)
            errors.AddRange(DataProfile.Validate(TargetGameVersion));
        if ((RuntimeFamily is null) != (DataProfile is null))
            errors.Add("Runtime family and data profile must be supplied together for a cross-version profile.");
        if (RuntimeFamily is not null && !string.Equals(AdapterVersion, RuntimeFamily.AdapterVersion, StringComparison.Ordinal))
            errors.Add("Profile adapter version does not match the runtime family adapter version.");
        if (RuntimeFamily is not null && string.IsNullOrWhiteSpace(AdapterVersion))
            errors.Add("Profile adapter version is missing.");
        if (requireDigest)
        {
            if (!IsSha256(ProfileDigest)) errors.Add("Profile digest is missing or malformed.");
            else if (!string.Equals(ProfileDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("Profile digest does not match the profile content.");
        }
        return errors;
    }

    internal static bool IsSha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);

    private static void RequireSha(List<string> errors, string value, string label)
    {
        if (!IsSha256(value)) errors.Add($"{label} is missing or malformed.");
    }

    private static void ValidateUnique(List<string> errors, IReadOnlyList<string> values, string label)
    {
        if (values.Any(string.IsNullOrWhiteSpace) || values.Distinct(StringComparer.Ordinal).Count() != values.Count)
            errors.Add($"{label} contains missing or duplicate identities.");
    }
}
