using System.Text.Json;

namespace SimulatorLab.Core;

/// <summary>
/// One observed patch-level data value. The value is represented as text so
/// cards, numeric values, and content metadata can share one report format.
/// </summary>
public sealed record PatchDataObservationV1
{
    public string ObservationId { get; init; } = "";
    public string Category { get; init; } = "";
    public string SubjectId { get; init; } = "";
    public string Field { get; init; } = "";
    public string Value { get; init; } = "";
    public string EvidenceRef { get; init; } = "";

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(ObservationId)) errors.Add("Patch data observation ID is missing.");
        if (Category is not ("card" or "value" or "content")) errors.Add($"Patch data observation '{ObservationId}' has an unsupported category.");
        if (string.IsNullOrWhiteSpace(SubjectId)) errors.Add($"Patch data observation '{ObservationId}' subject is missing.");
        if (string.IsNullOrWhiteSpace(Field)) errors.Add($"Patch data observation '{ObservationId}' field is missing.");
        if (string.IsNullOrWhiteSpace(EvidenceRef)) errors.Add($"Patch data observation '{ObservationId}' evidence reference is missing.");
        return errors;
    }
}

/// <summary>
/// Patch-specific data identity within a shared runtime compatibility family.
/// ContentDigest is an auxiliary input identity supplied by the producer. It
/// is never treated as a self-verifying rejection gate.
/// </summary>
public sealed record PatchDataProfileV1
{
    public const string SchemaName = "patch-data-profile/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public string RuntimeFamilyId { get; init; } = "";
    public string ContentDigest { get; init; } = "";
    public IReadOnlyList<PatchDataObservationV1> Observations { get; init; } = [];
    public IReadOnlyList<string> EvidenceRefs { get; init; } = [];

    public List<string> Validate(string? runtimeFamilyId = null)
    {
        var errors = new List<string>();
        var observations = Observations ?? [];
        var evidenceRefs = EvidenceRefs ?? [];
        if (Schema != SchemaName) errors.Add("Unsupported patch data profile schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Patch data profile ID is missing.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add($"Patch data profile '{ProfileId}' target version is missing.");
        if (string.IsNullOrWhiteSpace(RuntimeFamilyId)) errors.Add($"Patch data profile '{ProfileId}' runtime family is missing.");
        if (runtimeFamilyId is not null && !string.Equals(RuntimeFamilyId, runtimeFamilyId, StringComparison.Ordinal))
            errors.Add($"Patch data profile '{ProfileId}' runtime family does not match the catalog.");
        if (observations.Count == 0) errors.Add($"Patch data profile '{ProfileId}' has no observations.");
        if (observations.Select(x => x?.ObservationId ?? "").Distinct(StringComparer.Ordinal).Count() != observations.Count)
            errors.Add($"Patch data profile '{ProfileId}' has duplicate observation IDs.");
        foreach (var observation in observations) errors.AddRange(observation?.Validate() ?? ["Patch data profile contains a null observation."]);
        if (evidenceRefs.Count == 0 || evidenceRefs.Any(string.IsNullOrWhiteSpace)) errors.Add($"Patch data profile '{ProfileId}' has a missing or empty evidence reference.");
        return errors;
    }
}

/// <summary>
/// The independent inventory of a value that differs between two patch data
/// profiles. Values are keyed by profile ID and remain separate from family
/// loader evidence.
/// </summary>
public sealed record PatchDataDifferenceV1
{
    public string DifferenceId { get; init; } = "";
    public string Category { get; init; } = "";
    public string SubjectId { get; init; } = "";
    public string Field { get; init; } = "";
    public IReadOnlyDictionary<string, string> ProfileObservationIds { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, string> ProfileValues { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
    public string EvidenceRef { get; init; } = "";

    public List<string> Validate(IReadOnlyList<PatchDataProfileV1> profiles)
    {
        var errors = new List<string>();
        var profileObservationIds = ProfileObservationIds ?? new Dictionary<string, string>(StringComparer.Ordinal);
        var profileValues = ProfileValues ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(DifferenceId)) errors.Add("Patch data difference ID is missing.");
        if (Category is not ("card" or "value" or "content")) errors.Add($"Patch data difference '{DifferenceId}' has an unsupported category.");
        if (string.IsNullOrWhiteSpace(SubjectId) || string.IsNullOrWhiteSpace(Field)) errors.Add($"Patch data difference '{DifferenceId}' subject or field is missing.");
        if (string.IsNullOrWhiteSpace(EvidenceRef)) errors.Add($"Patch data difference '{DifferenceId}' evidence reference is missing.");

        var profileIds = profiles.Where(x => x is not null).Select(x => x.ProfileId).ToHashSet(StringComparer.Ordinal);
        if (!profileValues.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(profileIds))
            errors.Add($"Patch data difference '{DifferenceId}' does not cover every profile.");
        if (!profileObservationIds.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(profileIds))
            errors.Add($"Patch data difference '{DifferenceId}' does not identify every profile observation.");
        if (profileValues.Values.Distinct(StringComparer.Ordinal).Count() < 2)
            errors.Add($"Patch data difference '{DifferenceId}' does not contain changed values.");

        foreach (var profile in profiles)
        {
            if (profile is null) continue;
            if (!profileObservationIds.TryGetValue(profile.ProfileId, out var observationId)) continue;
            var observation = (profile.Observations ?? []).FirstOrDefault(x => x?.ObservationId == observationId);
            if (observation is null)
            {
                errors.Add($"Patch data difference '{DifferenceId}' references a missing observation in profile '{profile.ProfileId}'.");
                continue;
            }
            if (observation.Category != Category || observation.SubjectId != SubjectId || observation.Field != Field)
                errors.Add($"Patch data difference '{DifferenceId}' observation metadata does not match profile '{profile.ProfileId}'.");
            if (profileValues.TryGetValue(profile.ProfileId, out var value) && observation.Value != value)
                errors.Add($"Patch data difference '{DifferenceId}' value does not match profile '{profile.ProfileId}'.");
        }
        return errors;
    }
}

/// <summary>
/// A minimum independent regression case for one selected data profile.
/// </summary>
public sealed record PatchDataRegressionFixtureV1
{
    public string FixtureId { get; init; } = "";
    public string ProfileId { get; init; } = "";
    public string Category { get; init; } = "";
    public string ObservationId { get; init; } = "";
    public string ExpectedValue { get; init; } = "";
    public string ObservedValue { get; init; } = "";
    public bool Independent { get; init; }
    public string EvidenceRef { get; init; } = "";

    public List<string> Validate(IReadOnlyList<PatchDataProfileV1> profiles)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(FixtureId)) errors.Add("Patch data regression fixture ID is missing.");
        if (string.IsNullOrWhiteSpace(EvidenceRef)) errors.Add($"Patch data regression fixture '{FixtureId}' evidence reference is missing.");
        if (Category is not ("card" or "value" or "content")) errors.Add($"Patch data regression fixture '{FixtureId}' has an unsupported category.");
        if (!Independent) errors.Add($"Patch data regression fixture '{FixtureId}' is not marked independent.");
        if (!string.Equals(ExpectedValue, ObservedValue, StringComparison.Ordinal))
            errors.Add($"Patch data regression fixture '{FixtureId}' observed value differs from its expected value.");

        var profile = profiles.FirstOrDefault(x => x is not null && x.ProfileId == ProfileId);
        var observation = profile is null ? null : (profile.Observations ?? []).FirstOrDefault(x => x?.ObservationId == ObservationId);
        if (profile is null || observation is null)
        {
            errors.Add($"Patch data regression fixture '{FixtureId}' references a missing profile observation.");
            return errors;
        }
        if (observation.Category != Category || observation.Value != ExpectedValue)
            errors.Add($"Patch data regression fixture '{FixtureId}' does not match its profile observation.");
        return errors;
    }
}

public sealed record PatchDataValidationReportV1
{
    public const string SchemaName = "patch-data-validation-report/v1";

    public string Schema { get; init; } = SchemaName;
    public string Status { get; init; } = "PARTIAL";
    public string RuntimeFamilyStatus { get; init; } = "PASS";
    public string DataProfileStatus { get; init; } = "PARTIAL";
    public string RuntimeFamilyId { get; init; } = "";
    public IReadOnlyList<string> Profiles { get; init; } = [];
    public int DifferenceCount { get; init; }
    public int RegressionFixtureCount { get; init; }
    public int IndependentFixtureCount { get; init; }
    public int UnrunFixtureCount { get; init; }
    public IReadOnlyList<string> EvidenceRefs { get; init; } = [];
}

public sealed record PatchDataProfileCatalogV1
{
    public const string SchemaName = "patch-data-profile-catalog/v1";

    public string Schema { get; init; } = SchemaName;
    public string RuntimeFamilyId { get; init; } = "";
    public string DifferenceDigest { get; init; } = "";
    public IReadOnlyList<PatchDataProfileV1> Profiles { get; init; } = [];
    public IReadOnlyList<PatchDataDifferenceV1> Differences { get; init; } = [];
    public IReadOnlyList<PatchDataRegressionFixtureV1> RegressionFixtures { get; init; } = [];
    public PatchDataValidationReportV1 Report { get; init; } = new();

    public static PatchDataProfileCatalogV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<PatchDataProfileCatalogV1>(json, ProtocolJson.Options)
            ?? throw new InvalidOperationException("Patch data profile catalog JSON is empty.");
    }

    public List<string> Validate()
    {
        var errors = new List<string>();
        var profiles = Profiles ?? [];
        var differences = Differences ?? [];
        var regressionFixtures = RegressionFixtures ?? [];
        if (Schema != SchemaName) errors.Add("Unsupported patch data profile catalog schema.");
        if (string.IsNullOrWhiteSpace(RuntimeFamilyId)) errors.Add("Patch data profile catalog runtime family is missing.");
        if (profiles.Count < 2) errors.Add("Patch data profile catalog needs at least two patch profiles.");
        if (profiles.Select(x => x?.ProfileId ?? "").Distinct(StringComparer.Ordinal).Count() != profiles.Count)
            errors.Add("Patch data profile catalog contains duplicate profile IDs.");
        if (profiles.Select(x => x?.TargetGameVersion ?? "").Distinct(StringComparer.Ordinal).Count() != profiles.Count)
            errors.Add("Patch data profile catalog contains duplicate patch targets.");
        foreach (var profile in profiles) errors.AddRange(profile?.Validate(RuntimeFamilyId) ?? ["Patch data catalog contains a null profile."]);
        if (differences.Select(x => x?.DifferenceId ?? "").Distinct(StringComparer.Ordinal).Count() != differences.Count)
            errors.Add("Patch data profile catalog contains duplicate difference IDs.");
        foreach (var difference in differences) errors.AddRange(difference?.Validate(profiles) ?? ["Patch data catalog contains a null difference."]);
        if (regressionFixtures.Select(x => x?.FixtureId ?? "").Distinct(StringComparer.Ordinal).Count() != regressionFixtures.Count)
            errors.Add("Patch data profile catalog contains duplicate regression fixture IDs.");
        foreach (var fixture in regressionFixtures) errors.AddRange(fixture?.Validate(profiles) ?? ["Patch data catalog contains a null regression fixture."]);
        errors.AddRange(ValidateReport());
        return errors;
    }

    public List<string> ValidateSelection(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        errors.AddRange(Validate());
        if (profile.RuntimeFamily is null || !string.Equals(profile.RuntimeFamily.FamilyId, RuntimeFamilyId, StringComparison.Ordinal))
            errors.Add("Selected canonical profile runtime family does not match patch data catalog.");
        if (profile.DataProfile is null)
        {
            errors.Add("Selected canonical profile has no data profile.");
            return errors;
        }
        var selected = (Profiles ?? []).FirstOrDefault(x => x is not null && x.ProfileId == profile.DataProfile.ProfileId);
        if (selected is null)
        {
            errors.Add("Selected canonical data profile is absent from patch data catalog.");
            return errors;
        }
        if (!string.Equals(selected.TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
            errors.Add("Selected canonical data profile target does not match the canonical target.");
        if (!string.Equals(selected.RuntimeFamilyId, profile.RuntimeFamilyId, StringComparison.Ordinal))
            errors.Add("Selected canonical data profile runtime family does not match the canonical profile.");
        if (!string.IsNullOrWhiteSpace(selected.ContentDigest) && !string.IsNullOrWhiteSpace(profile.DataProfile.ContentDigest) &&
            !string.Equals(selected.ContentDigest, profile.DataProfile.ContentDigest, StringComparison.Ordinal))
            errors.Add("Selected canonical data profile content identity does not match the catalog.");
        return errors;
    }

    private List<string> ValidateReport()
    {
        var errors = new List<string>();
        var report = Report ?? new();
        var profiles = Profiles ?? [];
        var differences = Differences ?? [];
        var regressionFixtures = RegressionFixtures ?? [];
        if (report.Schema != PatchDataValidationReportV1.SchemaName) errors.Add("Unsupported patch data validation report schema.");
        if (report.Status is not ("PASS" or "PARTIAL" or "UNSUPPORTED") || report.RuntimeFamilyStatus is not ("PASS" or "PARTIAL" or "UNSUPPORTED") || report.DataProfileStatus is not ("PASS" or "PARTIAL" or "UNSUPPORTED"))
            errors.Add("Patch data report contains an unsupported status.");
        if (report.RuntimeFamilyId != RuntimeFamilyId) errors.Add("Patch data report runtime family does not match catalog.");
        if (!(report.Profiles ?? []).SequenceEqual(profiles.Where(x => x is not null).Select(x => x.ProfileId), StringComparer.Ordinal)) errors.Add("Patch data report profile list does not match catalog.");
        if (report.DifferenceCount != differences.Count) errors.Add("Patch data report difference count does not match catalog.");
        if (report.RegressionFixtureCount != regressionFixtures.Count) errors.Add("Patch data report fixture count does not match catalog.");
        if (report.IndependentFixtureCount != regressionFixtures.Count(x => x is not null && x.Independent)) errors.Add("Patch data report independent fixture count does not match catalog.");
        if (report.UnrunFixtureCount < 0 || report.UnrunFixtureCount > report.RegressionFixtureCount) errors.Add("Patch data report unrun fixture count is invalid.");
        return errors;
    }

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(this, new JsonSerializerOptions(ProtocolJson.Options) { WriteIndented = indented });
}
