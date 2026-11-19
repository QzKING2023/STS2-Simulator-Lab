using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// The preflight layer describes an independently implemented compatibility
/// attempt. It does not contain game or Mod bytes and it never replaces the
/// native flow/content gates.
/// </summary>
public enum ModCompatibilityOutcomeV1
{
    Ready,
    Repaired,
    Unsupported,
    RuntimeFailure,
    Blocked,
}

public enum ModCompatibilityIssueKindV1
{
    RenamedApi,
    MethodSignature,
    Field,
    ReturnType,
    NameLookup,
    HarmonyTarget,
    Override,
    Transpiler,
    Foundation,
    Resource,
    Native,
    Gameplay,
}

public sealed record ModCompatibilityRuleV1(
    string RuleId,
    string SourceGameVersion,
    string TargetGameVersion,
    ModCompatibilityIssueKindV1 Kind,
    string SourceMember,
    string TargetMember,
    string? EvidenceRef = null)
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(RuleId)) errors.Add("compatibility rule ID is missing.");
        if (string.IsNullOrWhiteSpace(SourceGameVersion)) errors.Add($"compatibility rule {RuleId} source game version is missing.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add($"compatibility rule {RuleId} target game version is missing.");
        if (string.IsNullOrWhiteSpace(SourceMember)) errors.Add($"compatibility rule {RuleId} source member is missing.");
        if (string.IsNullOrWhiteSpace(TargetMember)) errors.Add($"compatibility rule {RuleId} target member is missing.");
        return errors;
    }
}

/// <summary>
/// A profile-bound, immutable set of compatibility rules. Rules are loaded in
/// a canonical order so equivalent JSON inputs produce the same report and
/// digest. The table describes an interface repair boundary only.
/// </summary>
public sealed record ModCompatibilityRuleTableV1
{
    public const string SchemaName = "mod-compatibility-rules/v1";

    public string Schema { get; init; } = SchemaName;
    public string TableDigest { get; init; } = "";
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string SourceGameVersion { get; init; } = "";
    public string TargetGameVersion { get; init; } = "";
    public IReadOnlyList<ModCompatibilityRuleV1> Rules { get; init; } = [];

    private static JsonSerializerOptions JsonOptions => new(ProtocolJson.Options)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public ModCompatibilityRuleTableV1 Normalize() => this with
    {
        Rules = (Rules ?? [])
            .OrderBy(rule => rule.RuleId, StringComparer.Ordinal)
            .ThenBy(rule => rule.Kind)
            .ThenBy(rule => rule.SourceMember, StringComparer.Ordinal)
            .ThenBy(rule => rule.TargetMember, StringComparer.Ordinal)
            .ToArray(),
    };

    public ModCompatibilityRuleTableV1 WithComputedDigest()
    {
        var normalized = Normalize();
        return normalized with { TableDigest = normalized.ComputeDigest() };
    }

    public string ComputeDigest() => StateDigest.Compute(Normalize() with { TableDigest = "" });

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(
        Normalize(),
        new JsonSerializerOptions(JsonOptions) { WriteIndented = indented });

    public static ModCompatibilityRuleTableV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var table = JsonSerializer.Deserialize<ModCompatibilityRuleTableV1>(json, JsonOptions)
            ?? throw new InvalidOperationException("Compatibility rule table JSON is empty.");
        return table.Normalize();
    }

    public static ModCompatibilityRuleTableV1 Load(string json, CanonicalInputProfileV1? profile = null)
    {
        var table = FromJson(json);
        var errors = table.Validate(profile);
        if (errors.Count > 0)
            throw new InvalidDataException(string.Join(" ", errors));
        return table;
    }

    public List<string> Validate(CanonicalInputProfileV1? profile = null, bool requireDigest = true)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported Mod compatibility rule table schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("compatibility rule table profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("compatibility rule table profile digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(SourceGameVersion)) errors.Add("compatibility rule table source game version is missing.");
        if (string.IsNullOrWhiteSpace(TargetGameVersion)) errors.Add("compatibility rule table target game version is missing.");
        if (profile is not null)
        {
            errors.AddRange(profile.Validate());
            errors.AddRange(AssemblyProfileTargetV1.Validate(profile));
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("compatibility rule table profile ID does not match the supplied profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("compatibility rule table profile digest does not match the supplied profile.");
            if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("compatibility rule table target game version does not match the supplied profile.");
        }

        var rules = Rules ?? [];
        ValidateUnique(errors, rules.Select(rule => rule.RuleId), "compatibility rule IDs");
        var normalized = Normalize().Rules;
        if (!rules.SequenceEqual(normalized)) errors.Add("compatibility rules are not in deterministic order.");
        foreach (var rule in rules)
        {
            errors.AddRange(rule.Validate());
            if (!string.Equals(rule.SourceGameVersion, SourceGameVersion, StringComparison.Ordinal)) errors.Add($"compatibility rule {rule.RuleId} source game version does not match the table.");
            if (!string.Equals(rule.TargetGameVersion, TargetGameVersion, StringComparison.Ordinal)) errors.Add($"compatibility rule {rule.RuleId} target game version does not match the table.");
        }

        if (requireDigest)
        {
            if (!CanonicalInputProfileV1.IsSha256(TableDigest)) errors.Add("compatibility rule table digest is missing or malformed.");
            else if (!string.Equals(TableDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("compatibility rule table digest does not match the table content.");
        }
        return errors;
    }

    private static void ValidateUnique(List<string> errors, IEnumerable<string> values, string label)
    {
        var list = values.ToArray();
        if (list.Any(string.IsNullOrWhiteSpace) || list.Distinct(StringComparer.Ordinal).Count() != list.Length)
            errors.Add($"{label} contain missing or duplicate identities.");
    }
}

public sealed record ModCompatibilityIssueV1(
    string IssueId,
    ModCompatibilityIssueKindV1 Kind,
    ModCompatibilityOutcomeV1 Outcome,
    string Member,
    string Message,
    string? EvidenceRef = null,
    string StableCode = "",
    string ReproductionInput = "",
    string EvidencePath = "",
    string FollowUpScope = "")
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(IssueId)) errors.Add("compatibility issue ID is missing.");
        if (string.IsNullOrWhiteSpace(Member)) errors.Add($"compatibility issue {IssueId} member is missing.");
        if (string.IsNullOrWhiteSpace(Message)) errors.Add($"compatibility issue {IssueId} message is missing.");
        if (Outcome is ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired)
            errors.Add($"compatibility issue {IssueId} cannot use a successful outcome.");
        if (Outcome is ModCompatibilityOutcomeV1.Unsupported or ModCompatibilityOutcomeV1.RuntimeFailure or ModCompatibilityOutcomeV1.Blocked)
        {
            if (string.IsNullOrWhiteSpace(StableCode)) errors.Add($"compatibility issue {IssueId} stable error code is missing.");
            if (string.IsNullOrWhiteSpace(ReproductionInput)) errors.Add($"compatibility issue {IssueId} reproduction input is missing.");
            if (string.IsNullOrWhiteSpace(EvidencePath)) errors.Add($"compatibility issue {IssueId} evidence path is missing.");
            if (string.IsNullOrWhiteSpace(FollowUpScope)) errors.Add($"compatibility issue {IssueId} follow-up scope is missing.");
        }
        return errors;
    }
}

public sealed record ModCompatibilityPreflightV1
{
    public const string SchemaName = "mod-compatibility-preflight/v1";

    public string Schema { get; init; } = SchemaName;
    public string ReportDigest { get; init; } = "";
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string ModId { get; init; } = "";
    public string ModVersion { get; init; } = "";
    public string SourceAssemblySha256 { get; init; } = "";
    public string? RepairedAssemblySha256 { get; init; }
    public string? RuntimeEvidenceId { get; init; }
    public string? RuntimeEvidencePath { get; init; }
    public ModCompatibilityOutcomeV1 Outcome { get; init; }
    public IReadOnlyList<ModCompatibilityRuleV1> Rules { get; init; } = [];
    public IReadOnlyList<ModCompatibilityIssueV1> Issues { get; init; } = [];
    public bool OriginalBytesPreserved { get; init; }

    public bool IsLoadable => Outcome is ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired;

    // A preflight repair is an interface-level preparation only. It cannot
    // satisfy either native flow or complete content compatibility gate.
    public bool SatisfiesFlowGate => false;
    public bool SatisfiesContentGate => false;

    /// <summary>
    /// Reclassifies only the two directory/source identity stops that a
    /// validated real-game observation can settle. Any other unsupported
    /// issue remains a stop. The original report is immutable and the
    /// returned report carries the observation lineage.
    /// </summary>
    public ModCompatibilityPreflightV1? PromoteRuntimeEvidence(
        ModRuntimeCompatibilityEvidenceV1 evidence,
        CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(profile);
        if (!evidence.TryGet(ModId, profile, out var observation)) return null;
        var removable = new HashSet<string>(StringComparer.Ordinal)
        {
            ModSourceVersionEvidence.UnsupportedCode,
            "SNAPSHOT-VARIANT-UNSUPPORTED"
        };
        var remaining = (Issues ?? []).Where(x => !removable.Contains(x.StableCode)).ToArray();
        if (remaining.Any(x => x.Outcome is ModCompatibilityOutcomeV1.Unsupported or ModCompatibilityOutcomeV1.RuntimeFailure or ModCompatibilityOutcomeV1.Blocked))
            return null;
        return (this with
        {
            Outcome = ModCompatibilityOutcomeV1.Ready,
            Issues = remaining,
            RuntimeEvidenceId = observation.EvidenceId,
            RuntimeEvidencePath = observation.EvidencePath,
            ReportDigest = ""
        }).WithComputedDigest();
    }

    public ModCompatibilityPreflightV1 WithComputedDigest() => this with { ReportDigest = ComputeDigest() };

    public string ComputeDigest() => StateDigest.Compute(this with { ReportDigest = "" });

    /// <summary>
    /// Checks the report's identity against the read-only catalog before a
    /// worker is allowed to consume it. The catalog supplies provenance only
    /// and never causes an assembly to be loaded or rewritten.
    /// </summary>
    public List<string> ValidateAgainstCatalog(ModCatalog catalog, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(profile);
        var errors = Validate(profile);
        errors.AddRange(catalog.Validate(profile));
        var manifest = catalog.Manifests.FirstOrDefault(x => string.Equals(x.ModId, ModId, StringComparison.Ordinal));
        if (manifest is null)
        {
            errors.Add($"compatibility Mod '{ModId}' is absent from the canonical catalog.");
            return errors;
        }
        if (!string.Equals(ModVersion, manifest.Version, StringComparison.Ordinal))
            errors.Add("compatibility Mod version does not match the canonical catalog.");
        var assemblyDigests = manifest.PackageFiles
            .Where(file => file.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(file => file.Sha256)
            .Where(CanonicalInputProfileV1.IsSha256)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!assemblyDigests.Contains(SourceAssemblySha256))
            errors.Add("source assembly digest is absent from the canonical catalog.");
        return errors.Distinct(StringComparer.Ordinal).ToList();
    }

    public List<string> Validate(CanonicalInputProfileV1? profile = null, bool requireDigest = true)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported Mod compatibility preflight schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("compatibility profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("compatibility profile digest is missing or malformed.");
        if (profile is not null)
        {
            errors.AddRange(profile.Validate());
            errors.AddRange(AssemblyProfileTargetV1.Validate(profile));
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("compatibility profile ID does not match the supplied profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("compatibility profile digest does not match the supplied profile.");
        }
        if (string.IsNullOrWhiteSpace(ModId) || string.IsNullOrWhiteSpace(ModVersion)) errors.Add("compatibility Mod identity is missing.");
        if (!CanonicalInputProfileV1.IsSha256(SourceAssemblySha256)) errors.Add("source assembly digest is missing or malformed.");
        if (Outcome == ModCompatibilityOutcomeV1.Repaired && !CanonicalInputProfileV1.IsSha256(RepairedAssemblySha256 ?? ""))
            errors.Add("repaired outcome requires a repaired assembly digest.");
        var rules = Rules ?? [];
        var issues = Issues ?? [];
        if (Outcome == ModCompatibilityOutcomeV1.Repaired && rules.Count == 0)
            errors.Add("a repaired compatibility outcome requires explicit rule identities.");
        if (Outcome != ModCompatibilityOutcomeV1.Repaired && RepairedAssemblySha256 is not null)
            errors.Add("only a repaired outcome may carry a repaired assembly digest.");
        if (!OriginalBytesPreserved) errors.Add("original Mod bytes must be preserved.");
        ValidateUnique(errors, rules.Select(x => x.RuleId), "compatibility rule IDs");
        ValidateUnique(errors, issues.Select(x => x.IssueId), "compatibility issue IDs");
        var normalizedRules = rules
            .OrderBy(rule => rule.RuleId, StringComparer.Ordinal)
            .ThenBy(rule => rule.Kind)
            .ThenBy(rule => rule.SourceMember, StringComparer.Ordinal)
            .ThenBy(rule => rule.TargetMember, StringComparer.Ordinal)
            .ToArray();
        if (!rules.SequenceEqual(normalizedRules)) errors.Add("compatibility rules are not in deterministic order.");
        foreach (var rule in rules) errors.AddRange(rule.Validate());
        if (profile is not null)
        {
            foreach (var rule in rules)
                if (!string.Equals(rule.TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal))
                    errors.Add($"compatibility rule {rule.RuleId} target game version does not match the canonical profile.");
        }
        foreach (var issue in issues) errors.AddRange(issue.Validate());
        if (Outcome is ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired &&
            issues.Any(x => x.Outcome is ModCompatibilityOutcomeV1.Unsupported or ModCompatibilityOutcomeV1.RuntimeFailure or ModCompatibilityOutcomeV1.Blocked))
            errors.Add("a successful compatibility outcome cannot retain an unresolved issue.");
        if (Outcome is ModCompatibilityOutcomeV1.Unsupported or ModCompatibilityOutcomeV1.RuntimeFailure or ModCompatibilityOutcomeV1.Blocked && issues.Count == 0)
            errors.Add("an unsuccessful compatibility outcome requires an explicit issue.");
        if (requireDigest)
        {
            if (!CanonicalInputProfileV1.IsSha256(ReportDigest)) errors.Add("compatibility report digest is missing or malformed.");
            else if (!string.Equals(ReportDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("compatibility report digest does not match the report content.");
        }
        return errors;
    }

    private static void ValidateUnique(List<string> errors, IEnumerable<string> values, string label)
    {
        var list = values.ToArray();
        if (list.Any(string.IsNullOrWhiteSpace) || list.Distinct(StringComparer.Ordinal).Count() != list.Length)
            errors.Add($"{label} contain missing or duplicate identities.");
    }
}
