using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// A target-profile observation made by the real game process.  It is kept
/// separate from a package's declared compatibility directories because a
/// package can run on a patch that it does not name in its directory layout.
/// </summary>
public sealed record ModRuntimeCompatibilityObservation(
    string ModId,
    string Status,
    bool Loaded,
    bool ParticipatedInCompletedRun,
    string? SelectedVariantTargetGameVersion,
    string? SelectedVariantDirectory,
    string EvidenceId,
    string EvidencePath,
    string Notes)
{
    public const string ObservedCompatible = "observed-compatible";
    public const string LoadObserved = "load-observed";

    public bool IsAuthorizable =>
        Loaded &&
        string.Equals(Status, ObservedCompatible, StringComparison.Ordinal) &&
        !string.IsNullOrWhiteSpace(EvidenceId) &&
        string.Equals(EvidenceId, EvidenceId.Trim(), StringComparison.Ordinal) &&
        !string.IsNullOrWhiteSpace(EvidencePath);
}

public sealed record ModRuntimeCompatibilityEvidenceV1(
    string Schema,
    string ProfileId,
    string ProfileDigest,
    string TargetGameVersion,
    string RuntimeFamilyId,
    string DataProfileId,
    string SnapshotId,
    string SnapshotContentSha256,
    string SnapshotManifestSha256,
    string ObservationId,
    string Collector,
    string Terminal,
    IReadOnlyList<ModRuntimeCompatibilityObservation> Observations)
{
    public const string SchemaName = "mod-runtime-compatibility-evidence/v1";

    public bool TryGet(string modId, CanonicalInputProfileV1 profile, out ModRuntimeCompatibilityObservation observation)
    {
        observation = (Observations ?? []).FirstOrDefault(x =>
            string.Equals(x.ModId, modId, StringComparison.Ordinal) &&
            x.IsAuthorizable)!;
        return observation is not null && Validate(profile).Count == 0;
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (!string.Equals(Schema, SchemaName, StringComparison.Ordinal)) errors.Add("runtime evidence schema is invalid.");
        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("runtime evidence profile ID does not match.");
        if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("runtime evidence profile digest does not match.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("runtime evidence target game version does not match.");
        if (!string.Equals(RuntimeFamilyId, profile.RuntimeFamilyId, StringComparison.Ordinal)) errors.Add("runtime evidence runtime family does not match.");
        if (!string.Equals(DataProfileId, profile.DataProfileId, StringComparison.Ordinal)) errors.Add("runtime evidence data profile does not match.");
        if (!string.Equals(SnapshotId, profile.SnapshotId, StringComparison.Ordinal)) errors.Add("runtime evidence snapshot ID does not match.");
        if (!string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("runtime evidence snapshot digest does not match.");
        if (!string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("runtime evidence snapshot manifest digest does not match.");
        if (string.IsNullOrWhiteSpace(ObservationId)) errors.Add("runtime evidence observation ID is missing.");
        if (string.IsNullOrWhiteSpace(Collector)) errors.Add("runtime evidence collector is missing.");
        if (string.IsNullOrWhiteSpace(Terminal)) errors.Add("runtime evidence terminal is missing.");
        if (Terminal is not ("RunVictory" or "Death")) errors.Add("runtime evidence terminal must be RunVictory or Death.");
        var rows = Observations ?? [];
        var duplicate = rows.GroupBy(x => x.ModId, StringComparer.Ordinal).Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        if (duplicate.Length > 0) errors.Add($"runtime evidence contains duplicate Mod IDs: {string.Join(", ", duplicate)}");
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.ModId)) errors.Add("runtime evidence contains an empty Mod ID.");
            if (!row.Loaded) errors.Add($"runtime evidence row '{row.ModId}' is not marked loaded.");
            if (row.Status is not (ModRuntimeCompatibilityObservation.ObservedCompatible or ModRuntimeCompatibilityObservation.LoadObserved))
                errors.Add($"runtime evidence row '{row.ModId}' has an invalid status.");
            if (row.Status == ModRuntimeCompatibilityObservation.ObservedCompatible && !row.ParticipatedInCompletedRun)
                errors.Add($"runtime evidence row '{row.ModId}' claims observed compatibility without a completed run.");
            if (string.IsNullOrWhiteSpace(row.EvidenceId) || string.IsNullOrWhiteSpace(row.EvidencePath))
                errors.Add($"runtime evidence row '{row.ModId}' has no evidence reference.");
            if (row.SelectedVariantTargetGameVersion is not null && string.IsNullOrWhiteSpace(row.SelectedVariantDirectory))
                errors.Add($"runtime evidence row '{row.ModId}' names a variant version without a directory.");
        }
        return errors;
    }

    public List<string> ValidateAgainstCatalog(ModCatalog catalog, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var errors = Validate(profile);
        var catalogIds = catalog.Manifests.Select(x => x.ModId).ToHashSet(StringComparer.Ordinal);
        var observedIds = (Observations ?? []).Select(x => x.ModId).ToHashSet(StringComparer.Ordinal);
        foreach (var missing in catalogIds.Except(observedIds, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            errors.Add($"runtime evidence has no observation for catalog Mod '{missing}'.");
        foreach (var extra in observedIds.Except(catalogIds, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
            errors.Add($"runtime evidence contains Mod '{extra}' outside the catalog.");
        foreach (var row in (Observations ?? []).Where(x => x.SelectedVariantDirectory is not null))
        {
            var manifest = catalog.Manifests.FirstOrDefault(x => x.ModId == row.ModId);
            if (manifest is null) continue;
            if (!manifest.CompatibilityVariants.Any(v =>
                string.Equals(v.TargetGameVersion, row.SelectedVariantTargetGameVersion, StringComparison.Ordinal) &&
                string.Equals(v.RelativeDirectory, row.SelectedVariantDirectory, StringComparison.Ordinal)))
                errors.Add($"runtime evidence row '{row.ModId}' names a variant absent from the catalog.");
        }
        return errors.Distinct(StringComparer.Ordinal).ToList();
    }

    public static ModRuntimeCompatibilityEvidenceV1 Load(string path)
    {
        var json = File.ReadAllText(path);
        var value = JsonSerializer.Deserialize<ModRuntimeCompatibilityEvidenceV1>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return value ?? throw new InvalidDataException("runtime compatibility evidence is empty");
    }

    public string Digest() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, new JsonSerializerOptions(JsonSerializerDefaults.Web))))).ToLowerInvariant();
}
