using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core.Mods;

/// <summary>Stable classification for the static P3 intake seam.</summary>
public enum P3MakotoIntakeOutcomeV1
{
    PASS,
    PARTIAL,
    UNSUPPORTED,
    BLOCKED,
}

public enum P3MakotoContentKindV1
{
    Card,
    Power,
    Relic,
    Potion,
    Event,
    Character,
    Persona,
    Other,
}

public sealed record P3MakotoContentUnitV1(
    string ContentUnitId,
    string RegistrationIdentity,
    P3MakotoContentKindV1 Kind,
    string TypeName,
    string AssemblyRelativePath)
{
    public string LifecycleStatus { get; init; } = "Unrun";
}

public sealed record P3MakotoIntakeIssueV1(
    string StableCode,
    string Path,
    string Message,
    P3MakotoIntakeOutcomeV1 Classification);

/// <summary>
/// Profile-bound, static-only intake evidence for P3MakotoMod. The type
/// inventory is obtained from CLI metadata and never loads or executes the
/// Mod assembly. This record is deliberately separate from flow/content gate
/// evidence: static discovery cannot mark a content unit Covered.
/// </summary>
public sealed record P3MakotoStaticIntakeV1
{
    public const string SchemaName = "p3-makoto-static-intake/v1";
    public const string ModIdValue = "P3MakotoMod";
    public const string ExpectedVersion = "1.0.5";

    public string Schema { get; init; } = SchemaName;
    public string ReportDigest { get; init; } = "";
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string ModId { get; init; } = ModIdValue;
    public string TargetGameVersion { get; init; } = "";
    public string SnapshotId { get; init; } = "";
    public string SnapshotContentSha256 { get; init; } = "";
    public string ModVersion { get; init; } = "";
    public ModSourceVersionEvidence SourceVersionEvidence { get; init; } = ModSourceVersionEvidence.Unknown;
    public string SourceAssemblySha256 { get; init; } = "";
    public string SourcePckSha256 { get; init; } = "";
    public string AssemblyRelativePath { get; init; } = "";
    public string PckRelativePath { get; init; } = "";
    public IReadOnlyList<string> PckResourcePaths { get; init; } = [];
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public IReadOnlyList<string> LoadOrder { get; init; } = [];
    public IReadOnlyList<P3MakotoContentUnitV1> ContentUnits { get; init; } = [];
    public IReadOnlyList<P3MakotoIntakeIssueV1> Issues { get; init; } = [];
    public P3MakotoIntakeOutcomeV1 Outcome { get; init; }
    public string Classification => Outcome.ToString();
    public int ContentUnitCount => ContentUnits.Count;
    public int UnrunContentUnitCount => ContentUnits.Count(x => x.LifecycleStatus == "Unrun");

    // Static intake is evidence for discovery only. It never satisfies either
    // native flow or complete content compatibility.
    public bool SatisfiesFlowGate => false;
    public bool SatisfiesContentGate => false;
    public bool StaticDiscoverySucceeded => ContentUnits.Count > 0 &&
        Issues.All(x => x.Classification is not P3MakotoIntakeOutcomeV1.BLOCKED);

    public P3MakotoStaticIntakeV1 WithComputedDigest() => this with { ReportDigest = ComputeDigest() };

    public string ComputeDigest() => StateDigest.Compute(this with { ReportDigest = "" });

    public List<string> Validate(CanonicalInputProfileV1? profile = null, bool requireDigest = true)
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("unsupported P3 static intake schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("P3 intake profile ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("P3 intake profile digest is malformed.");
        if (profile is not null)
        {
            errors.AddRange(profile.Validate());
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("P3 intake profile ID does not match the canonical profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("P3 intake profile digest does not match the canonical profile.");
            if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("P3 intake target game version does not match the canonical profile.");
            if (!string.Equals(SnapshotId, profile.SnapshotId, StringComparison.Ordinal)) errors.Add("P3 intake snapshot ID does not match the canonical profile.");
            if (!string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("P3 intake snapshot digest does not match the canonical profile.");
        }
        if (!string.Equals(ModId, ModIdValue, StringComparison.Ordinal)) errors.Add("P3 intake Mod identity is invalid.");
        if (string.IsNullOrWhiteSpace(ModVersion)) errors.Add("P3 intake Mod version is missing.");
        if (!CanonicalInputProfileV1.IsSha256(SourceAssemblySha256)) errors.Add("P3 source assembly digest is malformed.");
        if (!CanonicalInputProfileV1.IsSha256(SourcePckSha256)) errors.Add("P3 source PCK digest is malformed.");
        if (ContentUnits.GroupBy(x => x.ContentUnitId, StringComparer.Ordinal).Any(x => x.Count() > 1)) errors.Add("P3 content unit identities are duplicated.");
        if (ContentUnits.Any(x => x.LifecycleStatus != "Unrun")) errors.Add("static intake may only report Unrun lifecycle status.");
        if (requireDigest)
        {
            if (!CanonicalInputProfileV1.IsSha256(ReportDigest)) errors.Add("P3 intake report digest is malformed.");
            else if (!string.Equals(ReportDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase)) errors.Add("P3 intake report digest does not match report content.");
        }
        return errors;
    }
}

/// <summary>Builds a P3 static intake report from an immutable catalog.</summary>
public static class P3MakotoStaticIntake
{
    public static P3MakotoStaticIntakeV1 Build(
        ModCatalog catalog,
        DependencyResolution resolution,
        CanonicalInputProfileV1 profile,
        string snapshotDirectory,
        ModRuntimeCompatibilityEvidenceV1? runtimeEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(profile);

        var issues = new List<P3MakotoIntakeIssueV1>();
        var manifest = catalog.Manifests.SingleOrDefault(x => x.ModId == P3MakotoStaticIntakeV1.ModIdValue);
        if (manifest is null)
        {
            return Empty(profile, P3MakotoIntakeOutcomeV1.BLOCKED,
                new(P3MakotoStaticIntakeV1.ModIdValue, "<catalog>", "P3MakotoMod is absent from the canonical catalog.", P3MakotoIntakeOutcomeV1.BLOCKED));
        }
        if (!string.Equals(manifest.Version, P3MakotoStaticIntakeV1.ExpectedVersion, StringComparison.Ordinal))
            issues.Add(new("P3-INTAKE-VERSION-001", manifest.ManifestRelativePath,
                $"expected P3MakotoMod@{P3MakotoStaticIntakeV1.ExpectedVersion}, found {manifest.Version}.", P3MakotoIntakeOutcomeV1.BLOCKED));

        var profileErrors = profile.Validate();
        foreach (var error in profileErrors)
            issues.Add(new("P3-INTAKE-PROFILE-001", "<profile>", error, P3MakotoIntakeOutcomeV1.BLOCKED));
        foreach (var error in catalog.Validate(profile))
            issues.Add(new("P3-INTAKE-CATALOG-001", "<catalog>", error, P3MakotoIntakeOutcomeV1.BLOCKED));

        if (!resolution.DependencyClosure.Contains(P3MakotoStaticIntakeV1.ModIdValue, StringComparer.Ordinal))
            issues.Add(new("P3-INTAKE-CLOSURE-001", P3MakotoStaticIntakeV1.ModIdValue, "P3MakotoMod is absent from the resolved dependency closure.", P3MakotoIntakeOutcomeV1.BLOCKED));
        foreach (var diagnostic in resolution.Diagnostics.Where(x => x.Code is ModCatalogErrorCode.UnsupportedVersion or ModCatalogErrorCode.DependencyMissing or ModCatalogErrorCode.RuntimeFailure))
            issues.Add(new("P3-INTAKE-DEPENDENCY-UNSUPPORTED", diagnostic.ModId, diagnostic.Message, P3MakotoIntakeOutcomeV1.UNSUPPORTED));

        // AssemblyInformationalVersion is often the Mod's own package
        // version (P3 reports 1.0.0), not the game build. Only a 0.x
        // game-like value is accepted as source-version evidence here.
        var sourceEvidence = NormalizeSourceEvidence(manifest.SourceVersionEvidence);
        var runtimeObserved = runtimeEvidence?.TryGet(P3MakotoStaticIntakeV1.ModIdValue, profile, out _) == true;
        if (!sourceEvidence.IsKnown && !runtimeObserved)
            issues.Add(new("P3-INTAKE-SOURCE-UNSUPPORTED", manifest.ManifestRelativePath,
                "P3 source game version is not explicitly evidenced by manifest, compat-target, or assembly metadata; min_game_version is only a lower bound.", P3MakotoIntakeOutcomeV1.UNSUPPORTED));

        var dll = manifest.PackageFiles.FirstOrDefault(x => x.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        var pck = manifest.PackageFiles.FirstOrDefault(x => x.RelativePath.EndsWith(".pck", StringComparison.OrdinalIgnoreCase));
        if (dll is null) issues.Add(new("P3-INTAKE-DLL-001", manifest.ManifestRelativePath, "P3 assembly is missing from the package manifest.", P3MakotoIntakeOutcomeV1.BLOCKED));
        if (pck is null) issues.Add(new("P3-INTAKE-PCK-001", manifest.ManifestRelativePath, "P3 resource PCK is missing from the package manifest.", P3MakotoIntakeOutcomeV1.BLOCKED));

        string sourceAssemblySha = dll?.Sha256 ?? "";
        string sourcePckSha = pck?.Sha256 ?? "";
        var units = new List<P3MakotoContentUnitV1>();
        var pckResourcePaths = new List<string>();
        if (dll is not null)
        {
            var dllPath = Path.Combine(snapshotDirectory, manifest.Source.SnapshotRelativeRoot, dll.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(dllPath))
                issues.Add(new("P3-INTAKE-DLL-002", dll.RelativePath, "P3 assembly bytes are absent from the frozen snapshot.", P3MakotoIntakeOutcomeV1.BLOCKED));
            else
            {
                var actual = Sha256(dllPath);
                if (!string.Equals(actual, dll.Sha256, StringComparison.OrdinalIgnoreCase))
                    issues.Add(new("P3-INTAKE-DLL-003", dll.RelativePath, "P3 assembly digest does not match the catalog.", P3MakotoIntakeOutcomeV1.BLOCKED));
                else
                    units.AddRange(DiscoverTypes(dllPath, dll.RelativePath, profile.TargetGameVersion, issues));
            }
        }
        if (pck is not null)
        {
            var pckPath = Path.Combine(snapshotDirectory, manifest.Source.SnapshotRelativeRoot, pck.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(pckPath)) issues.Add(new("P3-INTAKE-PCK-002", pck.RelativePath, "P3 resource PCK is absent from the frozen snapshot.", P3MakotoIntakeOutcomeV1.BLOCKED));
            else if (!string.Equals(Sha256(pckPath), pck.Sha256, StringComparison.OrdinalIgnoreCase))
                issues.Add(new("P3-INTAKE-PCK-003", pck.RelativePath, "P3 resource PCK digest does not match the catalog.", P3MakotoIntakeOutcomeV1.BLOCKED));
            else
                pckResourcePaths.AddRange(DiscoverPckResources(pckPath, issues));
        }
        if (units.Count == 0 && dll is not null && !issues.Any(x => x.Classification == P3MakotoIntakeOutcomeV1.BLOCKED))
            issues.Add(new("P3-INTAKE-CONTENT-001", dll.RelativePath, "no static content identities were discovered in P3 assembly metadata.", P3MakotoIntakeOutcomeV1.PARTIAL));

        var hardBlocked = issues.Any(x => x.Classification == P3MakotoIntakeOutcomeV1.BLOCKED);
        var unsupported = issues.Any(x => x.Classification == P3MakotoIntakeOutcomeV1.UNSUPPORTED);
        var outcome = hardBlocked ? P3MakotoIntakeOutcomeV1.BLOCKED : unsupported ? P3MakotoIntakeOutcomeV1.UNSUPPORTED : P3MakotoIntakeOutcomeV1.PARTIAL;
        return new P3MakotoStaticIntakeV1
        {
            ProfileId = profile.ProfileId, ProfileDigest = profile.ProfileDigest,
            TargetGameVersion = profile.TargetGameVersion, SnapshotId = profile.SnapshotId,
            SnapshotContentSha256 = profile.SnapshotContentSha256,
            ModId = P3MakotoStaticIntakeV1.ModIdValue, ModVersion = manifest.Version, SourceVersionEvidence = sourceEvidence,
            SourceAssemblySha256 = sourceAssemblySha, SourcePckSha256 = sourcePckSha,
            AssemblyRelativePath = dll?.RelativePath ?? "", PckRelativePath = pck?.RelativePath ?? "",
            PckResourcePaths = pckResourcePaths.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            DependencyClosure = resolution.DependencyClosure.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            LoadOrder = resolution.LoadOrder.ToArray(), ContentUnits = units,
            Issues = issues.OrderBy(x => x.StableCode, StringComparer.Ordinal).ThenBy(x => x.Path, StringComparer.Ordinal).ToArray(),
            Outcome = outcome,
        }.WithComputedDigest();
    }

    public static P3MakotoStaticIntakeV1 Build(
        string snapshotDirectory, string snapshotManifestPath, CanonicalInputProfileV1 profile,
        ModRuntimeCompatibilityEvidenceV1? runtimeEvidence = null)
    {
        var catalog = ModCatalogParser.Parse(snapshotDirectory, snapshotManifestPath, profile);
        var resolution = runtimeEvidence is null
            ? DependencyResolver.Resolve(catalog, [P3MakotoStaticIntakeV1.ModIdValue], profile)
            : DependencyResolver.Resolve(catalog, [P3MakotoStaticIntakeV1.ModIdValue], profile, runtimeEvidence);
        return Build(catalog, resolution, profile, snapshotDirectory, runtimeEvidence);
    }

    private static P3MakotoStaticIntakeV1 Empty(CanonicalInputProfileV1 profile, P3MakotoIntakeOutcomeV1 outcome, P3MakotoIntakeIssueV1 issue)
        => new P3MakotoStaticIntakeV1 { ProfileId = profile.ProfileId, ProfileDigest = profile.ProfileDigest, TargetGameVersion = profile.TargetGameVersion,
            SnapshotId = profile.SnapshotId, SnapshotContentSha256 = profile.SnapshotContentSha256, Outcome = outcome, Issues = [issue] }.WithComputedDigest();

    private static IReadOnlyList<P3MakotoContentUnitV1> DiscoverTypes(string path, string relativePath, string target, List<P3MakotoIntakeIssueV1> issues)
    {
        var rows = new List<P3MakotoContentUnitV1>();
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) throw new BadImageFormatException("P3 assembly has no CLI metadata.");
            var reader = pe.GetMetadataReader();
            foreach (var handle in reader.TypeDefinitions)
            {
                var type = reader.GetTypeDefinition(handle);
                var name = reader.GetString(type.Name);
                var ns = reader.GetString(type.Namespace);
                if (name.Length == 0 || name.StartsWith('<') || name.Contains('`') || name.Contains("__", StringComparison.Ordinal)) continue;
                var fullName = string.IsNullOrWhiteSpace(ns) ? name : ns + "." + name;
                if (!fullName.StartsWith("P3MakotoMod.", StringComparison.Ordinal)) continue;
                var kind = Classify(name, ns);
                if (kind == P3MakotoContentKindV1.Other) continue;
                var id = $"content:{P3MakotoStaticIntakeV1.ModIdValue}:{kind}:{fullName}";
                rows.Add(new(id, $"TYPE.{fullName}@{target}", kind, fullName, relativePath));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BadImageFormatException or InvalidDataException)
        {
            issues.Add(new("P3-INTAKE-METADATA-001", relativePath, ex.Message, P3MakotoIntakeOutcomeV1.BLOCKED));
        }
        return rows.GroupBy(x => x.ContentUnitId, StringComparer.Ordinal).Select(x => x.First()).OrderBy(x => x.ContentUnitId, StringComparer.Ordinal).ToArray();
    }

    private static P3MakotoContentKindV1 Classify(string name, string ns)
    {
        if (name.EndsWith("Card", StringComparison.Ordinal)) return P3MakotoContentKindV1.Card;
        if (name.EndsWith("Power", StringComparison.Ordinal)) return P3MakotoContentKindV1.Power;
        if (name.EndsWith("Relic", StringComparison.Ordinal)) return P3MakotoContentKindV1.Relic;
        if (name.EndsWith("Potion", StringComparison.Ordinal)) return P3MakotoContentKindV1.Potion;
        if (name.EndsWith("Event", StringComparison.Ordinal)) return P3MakotoContentKindV1.Event;
        if (name.EndsWith("Character", StringComparison.Ordinal)) return P3MakotoContentKindV1.Character;
        if (name.EndsWith("Definition", StringComparison.Ordinal) && ns.Contains("Persona", StringComparison.Ordinal)) return P3MakotoContentKindV1.Persona;
        return P3MakotoContentKindV1.Other;
    }

    private static ModSourceVersionEvidence NormalizeSourceEvidence(ModSourceVersionEvidence evidence)
    {
        if (!evidence.IsKnown || evidence.Value is null ||
            (string.Equals(evidence.Kind, ModSourceVersionEvidence.AssemblyKind, StringComparison.Ordinal) &&
             !evidence.EvidencePath.Contains(":AssemblyMetadata:", StringComparison.Ordinal)) ||
            !System.Text.RegularExpressions.Regex.IsMatch(evidence.Value, "^0\\.\\d+\\.\\d+(?:-[0-9A-Za-z.-]+)?$"))
            return new ModSourceVersionEvidence(ModSourceVersionEvidence.UnknownKind, null,
                evidence.EvidencePath, evidence.EvidenceDigest) { Candidates = evidence.Value is null ? [] : [evidence.Value] };
        return evidence;
    }

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static IReadOnlyList<string> DiscoverPckResources(string path, List<P3MakotoIntakeIssueV1> issues)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var stream = File.OpenRead(path);
            var buffer = new byte[1024 * 1024];
            var token = new StringBuilder();
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read; i++)
                {
                    var value = buffer[i];
                    if (value is >= 32 and <= 126) token.Append((char)value);
                    else { AddPckResourceToken(token, found); token.Clear(); }
                }
            }
            AddPckResourceToken(token, found);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            issues.Add(new("P3-INTAKE-PCK-METADATA-001", path, ex.Message, P3MakotoIntakeOutcomeV1.PARTIAL));
        }
        return found.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    private static void AddPckResourceToken(StringBuilder token, HashSet<string> found)
    {
        var value = token.ToString();
        var start = value.IndexOf("res://", StringComparison.Ordinal);
        if (start < 0) return;
        var candidate = value[start..];
        var end = candidate.IndexOfAny([' ', '\t', '\r', '\n', '"', '\'', ')', ']', '}']);
        if (end >= 0) candidate = candidate[..end];
        if (candidate.Length is > 7 and <= 512) found.Add(candidate);
    }
}
