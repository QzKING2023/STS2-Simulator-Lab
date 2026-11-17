using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// The only game build accepted by the active compatibility preflight route.
/// These values are metadata pins; this seam never reads or rewrites an
/// assembly and never makes a flow or content gate decision.
/// </summary>
public static class AssemblyProfileTargetV1
{
    public const string GameVersion = "0.113.1";
    public const string GameCommit = "d09d48e5";
    public const long MainAssemblyHash = 358281912;

    public static List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        errors.AddRange(profile.Validate());
        if (!string.Equals(profile.TargetGameVersion, GameVersion, StringComparison.Ordinal))
            errors.Add("ASM-PROFILE-001: canonical target game version is not 0.113.1.");
        if (!string.Equals(profile.GameCommit, GameCommit, StringComparison.OrdinalIgnoreCase))
            errors.Add("ASM-PROFILE-002: canonical game commit is not d09d48e5.");
        if (profile.MainAssemblyHash != MainAssemblyHash)
            errors.Add("ASM-PROFILE-003: canonical main assembly hash is not 358281912.");
        return errors;
    }
}

public sealed record AssemblyProfileBindingV1(
    string ProfileId,
    string ProfileDigest,
    string TargetGameVersion,
    string GameCommit,
    long MainAssemblyHash)
{
    public static AssemblyProfileBindingV1 FromProfile(CanonicalInputProfileV1 profile)
    {
        var errors = AssemblyProfileTargetV1.Validate(profile);
        if (errors.Count != 0)
            throw new ArgumentException(string.Join("; ", errors), nameof(profile));
        return new(profile.ProfileId, profile.ProfileDigest, profile.TargetGameVersion, profile.GameCommit, profile.MainAssemblyHash);
    }

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = AssemblyProfileTargetV1.Validate(profile);
        if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal))
            errors.Add("ASM-PROFILE-004: assembly binding profile ID does not match canonical profile.");
        if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase))
            errors.Add("ASM-PROFILE-005: assembly binding profile digest does not match canonical profile.");
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
            errors.Add("ASM-PROFILE-006: assembly binding target version does not match canonical profile.");
        if (!string.Equals(GameCommit, profile.GameCommit, StringComparison.OrdinalIgnoreCase))
            errors.Add("ASM-PROFILE-007: assembly binding game commit does not match canonical profile.");
        if (MainAssemblyHash != profile.MainAssemblyHash)
            errors.Add("ASM-PROFILE-008: assembly binding main assembly hash does not match canonical profile.");
        return errors;
    }
}

public sealed record AssemblyVersionPairV1(string SourceGameVersion, string TargetGameVersion)
{
    private static readonly Regex VersionPattern = new("^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

    public List<string> Validate(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (!VersionPattern.IsMatch(SourceGameVersion ?? ""))
            errors.Add("ASM-VERSION-001: source game version is missing or malformed.");
        if (!VersionPattern.IsMatch(TargetGameVersion ?? ""))
            errors.Add("ASM-VERSION-002: target game version is missing or malformed.");
        var profileErrors = AssemblyProfileTargetV1.Validate(profile);
        if (profileErrors.Count != 0) errors.AddRange(profileErrors);
        if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
            errors.Add("ASM-VERSION-003: target game version does not match canonical profile.");
        if (!string.Equals(TargetGameVersion, AssemblyProfileTargetV1.GameVersion, StringComparison.Ordinal))
            errors.Add("ASM-VERSION-004: target game version is outside the active 0.113.1 route.");
        return errors;
    }
}

/// <summary>
/// A deterministic, metadata-only rule set. Rules are sorted by stable rule
/// identity before the digest is computed, so equivalent input order cannot
/// alter a preflight report.
/// </summary>
public sealed record ModCompatibilityRuleSetV1
{
    public const string SchemaName = "mod-compatibility-rule-set/v1";

    public string Schema { get; init; } = SchemaName;
    public string SourceGameVersion { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public IReadOnlyList<ModCompatibilityRuleV1> Rules { get; init; } = [];
    public string RuleSetDigest { get; init; } = "";

    public ModCompatibilityRuleSetV1 Normalize() => this with
    {
        Rules = (Rules ?? [])
            .OrderBy(x => x.RuleId, StringComparer.Ordinal)
            .ThenBy(x => x.SourceMember, StringComparer.Ordinal)
            .ThenBy(x => x.TargetMember, StringComparer.Ordinal)
            .ToArray(),
    };

    public ModCompatibilityRuleSetV1 WithComputedDigest()
    {
        var normalized = Normalize();
        return normalized with { RuleSetDigest = StateDigest.Compute(normalized with { RuleSetDigest = "" }) };
    }

    public List<string> Validate(CanonicalInputProfileV1 profile, bool requireDigest = true)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var errors = new List<string>();
        if (!string.Equals(Schema, SchemaName, StringComparison.Ordinal))
            errors.Add("ASM-RULE-001: unsupported compatibility rule schema.");
        var pair = new AssemblyVersionPairV1(SourceGameVersion, TargetGameVersion);
        errors.AddRange(pair.Validate(profile));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var rules = Rules ?? [];
        foreach (var rule in rules)
        {
            errors.AddRange(rule.Validate().Select(error => $"ASM-RULE-009: {error}"));
            if (!ids.Add(rule.RuleId)) errors.Add($"ASM-RULE-002: duplicate compatibility rule ID {rule.RuleId}.");
            if (!string.Equals(rule.SourceGameVersion, SourceGameVersion, StringComparison.Ordinal))
                errors.Add($"ASM-RULE-003: rule {rule.RuleId} source version does not match its rule set.");
            if (!string.Equals(rule.TargetGameVersion, TargetGameVersion, StringComparison.Ordinal))
                errors.Add($"ASM-RULE-004: rule {rule.RuleId} target version does not match its rule set.");
        }
        var normalized = Normalize();
        if (!rules.SequenceEqual(normalized.Rules))
            errors.Add("ASM-RULE-005: compatibility rules are not in deterministic order.");
        if (requireDigest)
        {
            if (!CanonicalInputProfileV1.IsSha256(RuleSetDigest))
                errors.Add("ASM-RULE-006: compatibility rule-set digest is missing or malformed.");
            else if (!string.Equals(RuleSetDigest,
                StateDigest.Compute(normalized with { RuleSetDigest = "" }),
                StringComparison.OrdinalIgnoreCase))
                errors.Add("ASM-RULE-007: compatibility rule-set digest does not match its content.");
        }
        return errors;
    }

    public static ModCompatibilityRuleSetV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var options = new JsonSerializerOptions(ProtocolJson.Options);
        options.Converters.Add(new JsonStringEnumConverter());
        return JsonSerializer.Deserialize<ModCompatibilityRuleSetV1>(json, options)
            ?? throw new InvalidDataException("Compatibility rule-set JSON is empty.");
    }

    public static ModCompatibilityRuleSetV1 Load(string json, AssemblyVersionPairV1 pair, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(pair);
        ArgumentNullException.ThrowIfNull(profile);
        var document = FromJson(json);
        if (!string.Equals(document.SourceGameVersion, pair.SourceGameVersion, StringComparison.Ordinal) ||
            !string.Equals(document.TargetGameVersion, pair.TargetGameVersion, StringComparison.Ordinal))
            throw new InvalidDataException("ASM-RULE-008: rule-set version pair does not match the requested pair.");
        var normalized = document.Normalize();
        var errors = normalized.Validate(profile, requireDigest: false);
        if (errors.Count != 0) throw new InvalidDataException(string.Join("; ", errors));
        return normalized.WithComputedDigest();
    }
}
