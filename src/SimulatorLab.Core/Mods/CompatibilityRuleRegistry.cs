using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// The kinds of declarative changes that a compatibility rule may describe.
/// Rules outside this vocabulary must be rejected instead of becoming an
/// implicit catch-all adapter.
/// </summary>
public enum CompatibilityRuleKindV1
{
    Unspecified,
    Api,
    Metadata,
    LoadingPath,
    HarmonyTarget,
    ResourceMapping,
}

/// <summary>Risk attached to one rule revision.</summary>
public enum CompatibilityRuleRiskV1
{
    Unspecified,
    Low,
    Medium,
    High,
    Critical,
}

public enum CompatibilityConditionOperatorV1
{
    Unspecified,
    Equals,
    Exists,
    Contains,
}

/// <summary>
/// A named, deterministic precondition.  The registry intentionally keeps
/// conditions declarative; it never evaluates arbitrary code from JSON.
/// </summary>
public sealed record CompatibilityRuleConditionV1(
    string Key,
    CompatibilityConditionOperatorV1 Operator,
    string Value = "")
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Key)) errors.Add("compatibility condition key is missing.");
        if (Operator == CompatibilityConditionOperatorV1.Unspecified)
            errors.Add($"compatibility condition '{Key}' has no operator.");
        if (Operator != CompatibilityConditionOperatorV1.Exists && string.IsNullOrWhiteSpace(Value))
            errors.Add($"compatibility condition '{Key}' requires a value.");
        return errors;
    }
}

/// <summary>
/// Conditions under which a rule is eligible.  Source/target family are
/// carried on the rule itself; this object narrows the rule to explicit patch,
/// capability and manifest evidence without embedding Mod-specific code.
/// </summary>
public sealed record CompatibilityRuleApplicabilityV1
{
    public IReadOnlyList<string> SourceVersions { get; init; } = [];
    public IReadOnlyList<string> TargetVersions { get; init; } = [];
    public IReadOnlyList<string> RequiredCapabilities { get; init; } = [];
    public IReadOnlyList<string> RequiredManifestFields { get; init; } = [];
    public string? RequiredSourceEvidenceKind { get; init; }
    public IReadOnlyList<CompatibilityRuleConditionV1> Conditions { get; init; } = [];

    public CompatibilityRuleApplicabilityV1 Normalize() => this with
    {
        SourceVersions = (SourceVersions ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        TargetVersions = (TargetVersions ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        RequiredCapabilities = (RequiredCapabilities ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        RequiredManifestFields = (RequiredManifestFields ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        Conditions = (Conditions ?? [])
            .OrderBy(x => x.Key, StringComparer.Ordinal)
            .ThenBy(x => x.Operator)
            .ThenBy(x => x.Value, StringComparer.Ordinal)
            .ToArray(),
    };

    public List<string> Validate(string ruleId)
    {
        var errors = new List<string>();
        var sourceVersions = SourceVersions ?? [];
        var targetVersions = TargetVersions ?? [];
        var requiredCapabilities = RequiredCapabilities ?? [];
        var requiredManifestFields = RequiredManifestFields ?? [];
        var conditions = Conditions ?? [];
        if (sourceVersions.Count == 0) errors.Add($"rule {ruleId} must declare at least one source version.");
        if (targetVersions.Count == 0) errors.Add($"rule {ruleId} must declare at least one target version.");
        ValidateUniqueNonBlank(errors, sourceVersions, $"rule {ruleId} source versions");
        ValidateUniqueNonBlank(errors, targetVersions, $"rule {ruleId} target versions");
        ValidateUniqueNonBlank(errors, requiredCapabilities, $"rule {ruleId} required capabilities");
        ValidateUniqueNonBlank(errors, requiredManifestFields, $"rule {ruleId} required manifest fields");
        if (string.IsNullOrWhiteSpace(RequiredSourceEvidenceKind))
            errors.Add($"rule {ruleId} must declare source evidence kind (manifest, compat-target, or assembly).");
        else if (!new[] { "manifest", "compat-target", "assembly" }.Contains(RequiredSourceEvidenceKind, StringComparer.Ordinal))
            errors.Add($"rule {ruleId} source evidence kind is unsupported.");
        foreach (var version in sourceVersions.Concat(targetVersions))
            if (!Regex.IsMatch(version ?? "", "^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant))
                errors.Add($"rule {ruleId} applicability version '{version}' is malformed.");
        var duplicateConditions = conditions
            .GroupBy(x => x.Key + "\u001f" + x.Operator + "\u001f" + x.Value, StringComparer.Ordinal)
            .Any(x => x.Count() > 1);
        if (duplicateConditions) errors.Add($"rule {ruleId} applicability conditions contain duplicates.");
        foreach (var condition in conditions) errors.AddRange(condition.Validate());
        return errors;
    }

    public bool Matches(CompatibilityRuleContextV1 context)
    {
        var sourceVersions = SourceVersions ?? [];
        var targetVersions = TargetVersions ?? [];
        var requiredCapabilities = RequiredCapabilities ?? [];
        var requiredManifestFields = RequiredManifestFields ?? [];
        var conditions = Conditions ?? [];
        var capabilities = context.Capabilities ?? [];
        var manifestFields = context.ManifestFields ?? [];
        var values = context.Values ?? new Dictionary<string, string>(StringComparer.Ordinal);
        if (context.SourceVersion is null || !sourceVersions.Contains(context.SourceVersion, StringComparer.Ordinal)) return false;
        if (context.TargetVersion is null || !targetVersions.Contains(context.TargetVersion, StringComparer.Ordinal)) return false;
        if (string.IsNullOrWhiteSpace(context.SourceEvidenceKind) ||
            !string.Equals(RequiredSourceEvidenceKind, context.SourceEvidenceKind, StringComparison.Ordinal)) return false;
        if (requiredCapabilities.Any(x => !capabilities.Contains(x, StringComparer.Ordinal))) return false;
        if (requiredManifestFields.Any(x => !manifestFields.Contains(x, StringComparer.Ordinal))) return false;
        foreach (var condition in conditions)
        {
            var hasValue = values.TryGetValue(condition.Key, out var actual);
            if (condition.Operator == CompatibilityConditionOperatorV1.Exists && !hasValue) return false;
            if (condition.Operator == CompatibilityConditionOperatorV1.Equals &&
                (!hasValue || !string.Equals(actual, condition.Value, StringComparison.Ordinal))) return false;
            if (condition.Operator == CompatibilityConditionOperatorV1.Contains &&
                (!hasValue || actual is null || !actual.Contains(condition.Value, StringComparison.Ordinal))) return false;
        }
        return true;
    }

    private static void ValidateUniqueNonBlank(List<string> errors, IReadOnlyList<string> values, string label)
    {
        if (values.Any(string.IsNullOrWhiteSpace) || values.Distinct(StringComparer.Ordinal).Count() != values.Count)
            errors.Add($"{label} contain missing or duplicate values.");
    }
}

/// <summary>Facts supplied by a preflight caller when selecting rules.</summary>
public sealed record CompatibilityRuleContextV1
{
    public string SourceFamily { get; init; } = "";
    public string TargetFamily { get; init; } = "";
    public string? SourceVersion { get; init; }
    public string? TargetVersion { get; init; }
    public string? SourceEvidenceKind { get; init; }
    public IReadOnlyList<string> Capabilities { get; init; } = [];
    public IReadOnlyList<string> ManifestFields { get; init; } = [];
    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.Ordinal));
}

/// <summary>One immutable, versioned rule in the registry.</summary>
public sealed record CompatibilityRuleDefinitionV1
{
    private static readonly Regex IdentityPattern = new("^[A-Za-z0-9][A-Za-z0-9._:-]*$", RegexOptions.CultureInvariant);
    private static readonly Regex VersionPattern = new("^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

    public string RuleId { get; init; } = "";
    public string RuleVersion { get; init; } = "";
    public string SourceFamily { get; init; } = "";
    public string TargetFamily { get; init; } = "";
    public CompatibilityRuleKindV1 Kind { get; init; }
    public CompatibilityRuleApplicabilityV1 Applicability { get; init; } = new();
    public CompatibilityRuleRiskV1 Risk { get; init; }
    public string InputDigest { get; init; } = "";
    public string OutputDigest { get; init; } = "";
    public string ChangeSummary { get; init; } = "";
    public IReadOnlyList<string> EvidenceRefs { get; init; } = [];

    public CompatibilityRuleDefinitionV1 Normalize() => this with
    {
        Applicability = (Applicability ?? new()).Normalize(),
        EvidenceRefs = (EvidenceRefs ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
    };

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(RuleId) || !IdentityPattern.IsMatch(RuleId))
            errors.Add("compatibility rule ID is missing or malformed.");
        if (string.IsNullOrWhiteSpace(RuleVersion) || !VersionPattern.IsMatch(RuleVersion))
            errors.Add($"compatibility rule {RuleId} version is missing or malformed.");
        if (string.IsNullOrWhiteSpace(SourceFamily) || !IdentityPattern.IsMatch(SourceFamily))
            errors.Add($"compatibility rule {RuleId} source family is missing or malformed.");
        if (string.IsNullOrWhiteSpace(TargetFamily) || !IdentityPattern.IsMatch(TargetFamily))
            errors.Add($"compatibility rule {RuleId} target family is missing or malformed.");
        if (string.Equals(SourceFamily, TargetFamily, StringComparison.Ordinal))
            errors.Add($"compatibility rule {RuleId} must cross distinct source and target families.");
        if (Kind == CompatibilityRuleKindV1.Unspecified)
            errors.Add($"compatibility rule {RuleId} kind is missing.");
        if (Risk == CompatibilityRuleRiskV1.Unspecified)
            errors.Add($"compatibility rule {RuleId} risk is missing.");
        RequireDigest(errors, InputDigest, $"compatibility rule {RuleId} input digest");
        RequireDigest(errors, OutputDigest, $"compatibility rule {RuleId} output digest");
        if (string.IsNullOrWhiteSpace(ChangeSummary)) errors.Add($"compatibility rule {RuleId} change summary is missing.");
        var evidenceRefs = EvidenceRefs ?? [];
        if (evidenceRefs.Any(string.IsNullOrWhiteSpace) || evidenceRefs.Distinct(StringComparer.Ordinal).Count() != evidenceRefs.Count)
            errors.Add($"compatibility rule {RuleId} evidence references are missing or duplicated.");
        errors.AddRange((Applicability ?? new()).Validate(RuleId));
        return errors;
    }

    public bool AppliesTo(CompatibilityRuleContextV1 context) =>
        string.Equals(SourceFamily, context.SourceFamily, StringComparison.Ordinal) &&
        string.Equals(TargetFamily, context.TargetFamily, StringComparison.Ordinal) &&
        (Applicability ?? new()).Matches(context);

    private static void RequireDigest(List<string> errors, string value, string label)
    {
        if (!CanonicalInputProfileV1.IsSha256(value)) errors.Add($"{label} is missing or malformed.");
    }
}

/// <summary>
/// Versioned source-family to target-family registry.  The digest covers all
/// fields except RegistryDigest itself, and rule order is canonicalized before
/// hashing so equivalent documents have one identity.
/// </summary>
public sealed record CompatibilityRuleRegistryV1
{
    public const string SchemaName = "compatibility-rule-registry/v1";
    private static readonly Regex IdentityPattern = new("^[A-Za-z0-9][A-Za-z0-9._:-]*$", RegexOptions.CultureInvariant);
    private static readonly Regex VersionPattern = new("^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

    public string Schema { get; init; } = SchemaName;
    public string RegistryId { get; init; } = "";
    public string RegistryVersion { get; init; } = "";
    /// <summary>Canonical profile that authorized this rule set.</summary>
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string RegistryDigest { get; init; } = "";
    public IReadOnlyList<CompatibilityRuleDefinitionV1> Rules { get; init; } = [];

    private static JsonSerializerOptions JsonOptions => new(ProtocolJson.Options)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public CompatibilityRuleRegistryV1 Normalize() => this with
    {
        Rules = (Rules ?? [])
            .Select(x => x.Normalize())
            .OrderBy(x => x.SourceFamily, StringComparer.Ordinal)
            .ThenBy(x => x.TargetFamily, StringComparer.Ordinal)
            .ThenBy(x => x.RuleId, StringComparer.Ordinal)
            .ThenBy(x => x.RuleVersion, StringComparer.Ordinal)
            .ToArray(),
    };

    public CompatibilityRuleRegistryV1 WithComputedDigest()
    {
        var normalized = Normalize();
        return normalized with { RegistryDigest = normalized.ComputeDigest() };
    }

    public string ComputeDigest() => StateDigest.Compute(Normalize() with { RegistryDigest = "" });

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(
        Normalize(), new JsonSerializerOptions(JsonOptions) { WriteIndented = indented });

    public static CompatibilityRuleRegistryV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var registry = JsonSerializer.Deserialize<CompatibilityRuleRegistryV1>(json, JsonOptions)
            ?? throw new InvalidDataException("Compatibility rule registry JSON is empty.");
        return registry.Normalize();
    }

    public static CompatibilityRuleRegistryV1 Load(string json, CanonicalInputProfileV1? profile = null, bool requireDigest = true)
    {
        var registry = FromJson(json);
        var errors = registry.Validate(profile, requireDigest);
        if (errors.Count > 0) throw new InvalidDataException(string.Join(" ", errors));
        return registry;
    }

    public List<string> Validate(CanonicalInputProfileV1? profile = null, bool requireDigest = true)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported compatibility rule registry schema.");
        if (string.IsNullOrWhiteSpace(RegistryId) || !IdentityPattern.IsMatch(RegistryId))
            errors.Add("compatibility rule registry ID is missing or malformed.");
        if (string.IsNullOrWhiteSpace(RegistryVersion) || !VersionPattern.IsMatch(RegistryVersion))
            errors.Add("compatibility rule registry version is missing or malformed.");
        var rules = Rules ?? [];
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("compatibility rule registry profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("compatibility rule registry profile digest is missing or malformed.");
        if (profile is not null)
        {
            errors.AddRange(profile.Validate());
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal))
                errors.Add("compatibility rule registry profile ID does not match the supplied profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase))
                errors.Add("compatibility rule registry profile digest does not match the supplied profile.");
            if (profile.RuntimeFamily is null)
                errors.Add("compatibility rule registry profile has no runtime family.");
            else
            {
                foreach (var rule in rules.Where(x => !string.Equals(x.TargetFamily, profile.RuntimeFamily.FamilyId, StringComparison.Ordinal)))
                    errors.Add($"compatibility rule {rule.RuleId} target family does not match the profile runtime family.");
                foreach (var family in rules.SelectMany(x => new[] { x.SourceFamily, x.TargetFamily }).Distinct(StringComparer.Ordinal))
                    if (!string.Equals(family, profile.RuntimeFamily.FamilyId, StringComparison.Ordinal) &&
                        string.Equals(family, profile.RuntimeFamily.FamilyId, StringComparison.OrdinalIgnoreCase))
                        errors.Add($"compatibility rule registry family '{family}' differs in case from the profile family.");
                foreach (var rule in rules.Where(x => string.Equals(x.TargetFamily, profile.RuntimeFamily.FamilyId, StringComparison.Ordinal)))
                    if (!profile.RuntimeFamily.TargetGameVersions.Any(v => (rule.Applicability?.TargetVersions ?? []).Contains(v, StringComparer.Ordinal)))
                        errors.Add($"compatibility rule {rule.RuleId} has no target patch in the profile runtime family.");
            }
        }
        if (rules.Count == 0) errors.Add("compatibility rule registry has no rules.");
        var duplicateIds = rules.GroupBy(x => x.RuleId, StringComparer.Ordinal).Any(x => x.Count() > 1);
        if (duplicateIds) errors.Add("compatibility rule IDs are duplicated; RuleId must be stable and unique.");
        var normalized = Normalize().Rules;
        if (!string.Equals(StateDigest.Compute(rules), StateDigest.Compute(normalized), StringComparison.Ordinal))
            errors.Add("compatibility rules are not in deterministic order.");
        foreach (var rule in rules) errors.AddRange(rule.Validate());
        if (requireDigest)
        {
            if (!CanonicalInputProfileV1.IsSha256(RegistryDigest)) errors.Add("compatibility rule registry digest is missing or malformed.");
            else if (!string.Equals(RegistryDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase))
                errors.Add("compatibility rule registry digest does not match the registry content.");
        }
        return errors;
    }

    public IReadOnlyList<CompatibilityRuleDefinitionV1> FindApplicable(CompatibilityRuleContextV1 context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new ReadOnlyCollection<CompatibilityRuleDefinitionV1>(
            (Rules ?? []).Where(x => x.AppliesTo(context))
                .OrderBy(x => x.RuleId, StringComparer.Ordinal)
                .ThenBy(x => x.RuleVersion, StringComparer.Ordinal)
                .ToArray());
    }

    public CompatibilityRuleDefinitionV1? FindById(string ruleId)
    {
        if (string.IsNullOrWhiteSpace(ruleId)) return null;
        return (Rules ?? []).SingleOrDefault(x => string.Equals(x.RuleId, ruleId, StringComparison.Ordinal));
    }
}
