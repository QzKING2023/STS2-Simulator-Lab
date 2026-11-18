using System.Text.Json;

namespace SimulatorLab.Core;

public enum FoundationRollupStatus
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
}

public enum FoundationRollupLineage
{
    Current,
    Historical,
    Regression,
}

public sealed record FoundationCapabilityEvidenceV1(
    string Capability,
    string ModId,
    FoundationRollupLineage Lineage,
    FoundationRollupStatus Status,
    string StableCode,
    string EvidencePath,
    string ReproductionCommand,
    bool RequiredForCurrentGate,
    bool HasUnrunContent,
    string InputSummary);

public sealed record FoundationFailureDenominatorV1(
    int CurrentRequired,
    int CurrentPass,
    int CurrentPartial,
    int CurrentUnsupported,
    int CurrentRuntimeFailure,
    int Historical,
    int Regression,
    int Unrun,
    int Blocked)
{
    public int CurrentFailures => CurrentPartial + CurrentUnsupported + CurrentRuntimeFailure;
}

/// <summary>
/// Profile-bound S5D aggregation for the shared foundation. Historical and
/// regression observations remain visible without being promoted into the
/// current 0.113.1 gate.
/// </summary>
public sealed record FoundationGateRollupV1
{
    public const string SchemaName = "foundation-gate-rollup/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public IReadOnlyList<FoundationCapabilityEvidenceV1> Capabilities { get; init; } = [];
    public FoundationFailureDenominatorV1 FailureDenominator { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0);
    public FoundationRollupStatus GateStatus { get; init; }
    public string StableErrorCode { get; init; } = "";
    public string EvidenceDigest { get; init; } = "";

    public FoundationGateRollupV1 WithComputedDigest() => this with { EvidenceDigest = ComputeDigest() };

    public string ComputeDigest() => StateDigest.Compute(this with { EvidenceDigest = "" });

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(this, new JsonSerializerOptions(ProtocolJson.Options) { WriteIndented = indented });

    public static FoundationGateRollupV1 FromJson(string json) =>
        JsonSerializer.Deserialize<FoundationGateRollupV1>(json, ProtocolJson.Options)
        ?? throw new InvalidDataException("Foundation gate rollup JSON is null.");

    public IReadOnlyList<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported foundation gate rollup schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Foundation gate rollup profile ID is required.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("Foundation gate rollup profile digest is malformed.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("Foundation gate rollup target game version is required.");
        if (Capabilities.Count == 0) errors.Add("Foundation gate rollup requires at least one capability.");
        if (Capabilities.Any(x => string.IsNullOrWhiteSpace(x.Capability) || string.IsNullOrWhiteSpace(x.ModId)))
            errors.Add("Foundation gate capabilities require capability and Mod identities.");
        if (Capabilities.Any(x => string.IsNullOrWhiteSpace(x.StableCode) || string.IsNullOrWhiteSpace(x.EvidencePath) || string.IsNullOrWhiteSpace(x.ReproductionCommand)))
            errors.Add("Foundation gate capabilities require stable code, evidence path, and reproduction command.");
        if (Capabilities.GroupBy(x => (x.Lineage, x.Capability, x.ModId)).Any(x => x.Count() > 1))
            errors.Add("Foundation gate capabilities must be unique within each lineage.");
        if (Capabilities.Any(x => x.Lineage == FoundationRollupLineage.Current && !x.RequiredForCurrentGate))
            errors.Add("Current foundation capabilities must be marked as required for the current gate.");
        if (Capabilities.Any(x => x.Lineage != FoundationRollupLineage.Current && x.RequiredForCurrentGate))
            errors.Add("Historical and regression capabilities cannot be counted in the current gate.");
        if (Capabilities.Any(x => x.HasUnrunContent)) errors.Add("Foundation gate rollup contains unrun content.");
        if (FailureDenominator.Unrun != 0 || FailureDenominator.Blocked != 0)
            errors.Add("Foundation gate failure denominator contains unresolved Unrun or Blocked entries.");
        if (GateStatus == FoundationRollupStatus.Pass && FailureDenominator.CurrentFailures != 0)
            errors.Add("Passing foundation gate cannot contain current failures.");
        if (string.IsNullOrWhiteSpace(StableErrorCode)) errors.Add("Foundation gate stable error code is required.");
        if (!string.Equals(EvidenceDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("Foundation gate rollup digest does not match its content.");
        if (profile is not null)
        {
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal) ||
                !string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
                errors.Add("Foundation gate rollup is bound to a different canonical profile.");
        }
        return errors;
    }

    public static FoundationGateRollupV1 Evaluate(
        CanonicalInputProfileV1 profile,
        IEnumerable<FoundationCapabilityEvidenceV1> capabilities)
    {
        var ordered = capabilities
            .OrderBy(x => x.Lineage)
            .ThenBy(x => x.ModId, StringComparer.Ordinal)
            .ThenBy(x => x.Capability, StringComparer.Ordinal)
            .ToArray();
        var current = ordered.Where(x => x.Lineage == FoundationRollupLineage.Current && x.RequiredForCurrentGate).ToArray();
        var failures = new FoundationFailureDenominatorV1(
            current.Length,
            current.Count(x => x.Status == FoundationRollupStatus.Pass),
            current.Count(x => x.Status == FoundationRollupStatus.Partial),
            current.Count(x => x.Status == FoundationRollupStatus.Unsupported),
            current.Count(x => x.Status == FoundationRollupStatus.RuntimeFailure),
            ordered.Count(x => x.Lineage == FoundationRollupLineage.Historical),
            ordered.Count(x => x.Lineage == FoundationRollupLineage.Regression),
            ordered.Count(x => x.HasUnrunContent),
            0);
        var status = failures.CurrentFailures == 0 ? FoundationRollupStatus.Pass : FoundationRollupStatus.Partial;
        var code = status == FoundationRollupStatus.Pass ? "FOUNDATION-GATE-PASS" : "FOUNDATION-GATE-PARTIAL";
        return new FoundationGateRollupV1
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            TargetGameVersion = profile.TargetGameVersion,
            Capabilities = ordered,
            FailureDenominator = failures,
            GateStatus = status,
            StableErrorCode = code,
        }.WithComputedDigest();
    }
}
