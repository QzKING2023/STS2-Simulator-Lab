using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace SimulatorLab.Core.Mods;

public static class ModCatalogConstants
{
    public const string TargetGameVersion = "0.111.0";
}

public enum ModCatalogErrorCode
{
    MissingFile, InvalidFormat, UnsupportedVersion, MissingField, InvalidValue, DuplicateId, PathEscape,
    DependencyMissing, RuntimeFailure
}

public sealed record ModCatalogError(ModCatalogErrorCode Code, string Path, string Message)
{
    /// <summary>Stable machine-readable code for catalog diagnostics.</summary>
    public string StableCode => Code switch
    {
        ModCatalogErrorCode.MissingFile => "MOD-CATALOG-001",
        ModCatalogErrorCode.InvalidFormat => "MOD-CATALOG-002",
        ModCatalogErrorCode.UnsupportedVersion => "MOD-CATALOG-003",
        ModCatalogErrorCode.MissingField => "MOD-CATALOG-004",
        ModCatalogErrorCode.InvalidValue => "MOD-CATALOG-005",
        ModCatalogErrorCode.DuplicateId => "MOD-CATALOG-006",
        ModCatalogErrorCode.PathEscape => "MOD-CATALOG-007",
        ModCatalogErrorCode.DependencyMissing => "MOD-CATALOG-008",
        ModCatalogErrorCode.RuntimeFailure => "MOD-CATALOG-009",
        _ => "MOD-CATALOG-999"
    };

    public override string ToString() => $"{Code}:{Path}:{Message}";
}

public sealed record ModFileSummary(string RelativePath, long Length, string Sha256);
public sealed record ModDependency(string ModId, string? MinimumVersion, string? RawMinimumVersion);
public sealed record ModCompatibilityVariant(string TargetGameVersion, string RelativeDirectory, IReadOnlyList<ModFileSummary> Files);

/// <summary>
/// Auditable source-version evidence for one Mod input.  The parser only
/// accepts explicit values from a Mod manifest, a compat-target declaration,
/// or assembly metadata.  Minimum-game versions and directory names are never
/// promoted to source identity.
/// </summary>
public sealed record ModSourceVersionEvidence(
    string Kind,
    string? Value,
    string EvidencePath,
    string EvidenceDigest)
{
    public const string ManifestKind = "manifest";
    public const string CompatTargetKind = "compat-target";
    public const string AssemblyKind = "assembly";
    public const string UnknownKind = "unknown";
    public const string UnsupportedCode = "MOD-CATALOG-SOURCE-UNSUPPORTED";

    public static ModSourceVersionEvidence Unknown { get; } =
        new(UnknownKind, null, "", "");

    public bool IsKnown => !string.IsNullOrWhiteSpace(Value) &&
                           !string.Equals(Kind, UnknownKind, StringComparison.OrdinalIgnoreCase);
    public string Status => IsKnown ? "Ready" : "Unsupported";
    public string Outcome => Status;
    public string StableCode => IsKnown ? "" : UnsupportedCode;
    public string StableStopCode => StableCode;
    public string SourceVersion => Value ?? "";
    public IReadOnlyList<string> Candidates { get; init; } = [];
}

public sealed record ModSource(
    string SnapshotId, string WorkshopId, string SnapshotRelativeRoot, DateTimeOffset CapturedUtc,
    string SnapshotContentSha256, string MetadataPath, IReadOnlyList<ModFileSummary> Files, string SourceDigest);

public sealed record ModManifest(
    string ModId, string DisplayName, string Version, string? MinimumGameVersion, string? RawMinimumGameVersion,
    bool AffectsGameplay, IReadOnlyList<ModDependency> Dependencies, ModSource Source, string ManifestRelativePath,
    bool HasDll, bool HasPck, IReadOnlyList<ModFileSummary> PackageFiles,
    IReadOnlyList<ModCompatibilityVariant> CompatibilityVariants, IReadOnlyList<string> NormalizationWarnings)
{
    /// <summary>Explicit source-version evidence selected by precedence.</summary>
    public ModSourceVersionEvidence SourceVersionEvidence { get; init; } = ModSourceVersionEvidence.Unknown;

    /// <summary>Convenience alias for the selected source version, when known.</summary>
    public string? SourceVersion => SourceVersionEvidence.Value;

    public string SourceVersionStatus => SourceVersionEvidence.Status;
}

public sealed record ModCatalog(
    string Schema, string SnapshotId, string SnapshotContentSha256, string TargetGameVersion,
    IReadOnlyList<ModSource> Sources, IReadOnlyList<ModManifest> Manifests, string InputHash,
    IReadOnlyList<ModCatalogError> Errors)
{
    public string SnapshotManifestSha256 { get; init; } = "";

    /// <summary>
    /// Canonical profile lineage is populated by the profile-bound parser.
    /// The historical overload intentionally leaves these fields empty so
    /// old 0.111.0 catalog evidence remains distinguishable.
    /// </summary>
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";

    /// <summary>
    /// Source evidence stops are exposed separately so the historical parser
    /// overload can retain its original error denominator.  Consumers that
    /// require a source identity must treat these Unsupported diagnostics as
    /// blocking before entering preflight or a runner.
    /// </summary>
    public IReadOnlyList<ModCatalogError> SourceVersionDiagnostics => Manifests
        .Where(x => !x.SourceVersionEvidence.IsKnown)
        .Select(x => new ModCatalogError(ModCatalogErrorCode.UnsupportedVersion,
            x.ManifestRelativePath,
            "source game version evidence is unavailable; only manifest, compat-target, or assembly evidence is accepted"))
        .OrderBy(x => x.Path, StringComparer.Ordinal)
        .ToList();

    public bool HasCompleteSourceVersionEvidence => SourceVersionDiagnostics.Count == 0;

    public string ModelSummary => JsonSerializer.Serialize(new { SnapshotId, TargetGameVersion, ProfileId, ProfileDigest, Sources = Sources.Select(x => new { x.WorkshopId, x.SourceDigest }), Manifests = Manifests.Select(x => new { x.ModId, x.Version, x.ManifestRelativePath, SourceVersion = x.SourceVersionEvidence, Dependencies = x.Dependencies.Select(d => new { d.ModId, d.MinimumVersion }), Variants = x.CompatibilityVariants.Select(v => new { v.TargetGameVersion, v.RelativeDirectory, Files = v.Files.Select(f => new { f.RelativePath, f.Length, f.Sha256 }) }) }), Errors = Errors.Select(e => new { e.Code, e.Path }) });

    public List<string> Validate(CanonicalInputProfileV1? profile = null)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Schema)) errors.Add("catalog schema is missing.");
        if (string.IsNullOrWhiteSpace(SnapshotId)) errors.Add("catalog snapshot ID is missing.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotContentSha256)) errors.Add("catalog snapshot content digest is missing or malformed.");
        if (!CanonicalInputProfileV1.IsSha256(SnapshotManifestSha256)) errors.Add("catalog snapshot manifest digest is missing or malformed.");
        if (!string.IsNullOrWhiteSpace(ProfileId) && !CanonicalInputProfileV1.IsSha256(ProfileDigest)) errors.Add("catalog profile digest is missing or malformed.");
        if (profile is not null)
        {
            errors.AddRange(profile.Validate());
            if (!string.Equals(ProfileId, profile.ProfileId, StringComparison.Ordinal)) errors.Add("catalog profile ID does not match the supplied profile.");
            if (!string.Equals(ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase)) errors.Add("catalog profile digest does not match the supplied profile.");
            if (!string.Equals(TargetGameVersion, profile.TargetGameVersion, StringComparison.Ordinal)) errors.Add("catalog target game version does not match the supplied profile.");
            if (!string.Equals(SnapshotId, profile.SnapshotId, StringComparison.Ordinal)) errors.Add("catalog snapshot ID does not match the supplied profile.");
            if (!string.Equals(SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("catalog snapshot content digest does not match the supplied profile.");
            if (!string.Equals(SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase)) errors.Add("catalog snapshot manifest digest does not match the supplied profile.");
        }
        return errors;
    }
}

public static class ModCatalogParser
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly string[] RequiredManifestFields = ["id", "name", "version"];

    public static ModCatalog Parse(string snapshotDirectory, string snapshotManifestPath, string targetGameVersion = ModCatalogConstants.TargetGameVersion)
    {
        var errors = new List<ModCatalogError>();
        if (!IsSafeVersion(targetGameVersion)) errors.Add(new(ModCatalogErrorCode.UnsupportedVersion, targetGameVersion, "target game version is invalid"));
        if (!Directory.Exists(snapshotDirectory)) return Empty(snapshotDirectory, targetGameVersion, errors, new(ModCatalogErrorCode.MissingFile, snapshotDirectory, "snapshot directory is missing"));
        if (!File.Exists(snapshotManifestPath)) return Empty(snapshotDirectory, targetGameVersion, errors, new(ModCatalogErrorCode.MissingFile, snapshotManifestPath, "snapshot manifest is missing"));

        SnapshotDto? snapshot;
        try { snapshot = JsonSerializer.Deserialize<SnapshotDto>(File.ReadAllText(snapshotManifestPath), JsonOptions); }
        catch (JsonException ex) { return Empty(snapshotDirectory, targetGameVersion, errors, new(ModCatalogErrorCode.InvalidFormat, snapshotManifestPath, ex.Message)); }
        if (snapshot is null || snapshot.Items is null) return Empty(snapshotDirectory, targetGameVersion, errors, new(ModCatalogErrorCode.InvalidFormat, snapshotManifestPath, "snapshot manifest has no items"));

        var sources = new List<ModSource>();
        var manifests = new List<ModManifest>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var snapshotId = snapshot.SnapshotDirectory ?? Path.GetFileName(snapshotDirectory);
        foreach (var item in snapshot.Items.OrderBy(x => x.WorkshopId ?? "", StringComparer.Ordinal).ThenBy(x => x.SnapshotPath ?? "", StringComparer.Ordinal))
        {
            var workshop = item.WorkshopId?.Trim() ?? "";
            var root = item.SnapshotPath?.Trim() ?? "";
            if (workshop.Length == 0 || root.Length == 0) { errors.Add(new(ModCatalogErrorCode.InvalidValue, workshop, "workshopId or snapshotPath is empty")); continue; }
            if (!SafeRelative(root)) { errors.Add(new(ModCatalogErrorCode.PathEscape, root, "snapshot path escapes root")); continue; }
            var itemDir = Path.Combine(snapshotDirectory, root.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(itemDir)) { errors.Add(new(ModCatalogErrorCode.MissingFile, root, "snapshot item directory is missing")); continue; }
            var fileRows = (item.Files ?? []).Select(f => new ModFileSummary(Normalize(f.Path), f.Length, (f.Sha256 ?? "").ToLowerInvariant())).OrderBy(f => f.RelativePath, StringComparer.Ordinal).ToList();
            foreach (var row in fileRows.Where(f => !SafeRelative(f.RelativePath))) errors.Add(new(ModCatalogErrorCode.PathEscape, row.RelativePath, "file path escapes item root"));
            fileRows = fileRows.Where(f => SafeRelative(f.RelativePath)).ToList();
            var sourceDigest = Digest(fileRows.Select(f => $"{f.RelativePath}\n{f.Length}\n{f.Sha256}"));
            var source = new ModSource(snapshotId, workshop, root, ParseDate(snapshot.CapturedUtc), snapshot.SnapshotContentSha256 ?? "", item.Metadata?.FirstOrDefault()?.Path ?? "", fileRows, sourceDigest);
            sources.Add(source);
            foreach (var manifestFile in fileRows.Where(f => f.RelativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.RelativePath, StringComparer.Ordinal))
            {
                var full = Path.Combine(itemDir, manifestFile.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (!IsWithin(itemDir, full)) { errors.Add(new(ModCatalogErrorCode.PathEscape, manifestFile.RelativePath, "manifest path escapes item root")); continue; }
                JsonElement rootJson;
                try { using var doc = JsonDocument.Parse(File.ReadAllText(full)); rootJson = doc.RootElement.Clone(); }
                catch (FileNotFoundException) { errors.Add(new(ModCatalogErrorCode.MissingFile, manifestFile.RelativePath, "manifest file is missing")); continue; }
                catch (JsonException ex) { errors.Add(new(ModCatalogErrorCode.InvalidFormat, manifestFile.RelativePath, ex.Message)); continue; }
                if (rootJson.ValueKind != JsonValueKind.Object) { errors.Add(new(ModCatalogErrorCode.InvalidFormat, manifestFile.RelativePath, "manifest root must be an object")); continue; }
                var parsed = ParseManifest(rootJson, manifestFile.RelativePath, source, fileRows, targetGameVersion, itemDir, errors);
                if (parsed is null) continue;
                if (!seenIds.Add(parsed.ModId)) { errors.Add(new(ModCatalogErrorCode.DuplicateId, parsed.ManifestRelativePath, $"duplicate mod id '{parsed.ModId}'")); continue; }
                manifests.Add(parsed);
            }
        }
        sources = sources.OrderBy(s => s.SnapshotRelativeRoot, StringComparer.Ordinal).ThenBy(s => s.WorkshopId, StringComparer.Ordinal).ToList();
        manifests = manifests.OrderBy(m => m.ManifestRelativePath, StringComparer.Ordinal).ThenBy(m => m.Source.WorkshopId, StringComparer.Ordinal).ThenBy(m => m.ModId, StringComparer.Ordinal).ToList();
        var inputHash = Digest(sources.SelectMany(s => s.Files.OrderBy(f => f.RelativePath, StringComparer.Ordinal).Select(f => $"{s.WorkshopId}/{f.RelativePath}\n{f.Length}\n{f.Sha256}")) .Concat(manifests.Select(m => $"manifest:{m.Source.WorkshopId}/{m.ManifestRelativePath}\n{m.ModId}\n{m.Version}")));
        var catalog = new ModCatalog("mod-catalog/v1", snapshotId, snapshot.SnapshotContentSha256 ?? "", targetGameVersion, sources, manifests, inputHash, errors.OrderBy(e => e.Code).ThenBy(e => e.Path, StringComparer.Ordinal).ToList());
        return catalog with { SnapshotManifestSha256 = FileDigest(snapshotManifestPath) };
    }

    /// <summary>
    /// Parses a catalog against one canonical input profile. The profile
    /// supplies the target game and snapshot identity, so callers cannot
    /// accidentally parse a compatible directory for another game build.
    /// </summary>
    public static ModCatalog Parse(string snapshotDirectory, string snapshotManifestPath, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var profileErrors = profile.Validate();
        if (profileErrors.Count > 0)
            throw new ArgumentException(string.Join("; ", profileErrors), nameof(profile));

        var catalog = Parse(snapshotDirectory, snapshotManifestPath, profile.TargetGameVersion);
        var errors = catalog.Errors.ToList();
        if (!string.Equals(catalog.SnapshotId, profile.SnapshotId, StringComparison.Ordinal))
            errors.Add(new(ModCatalogErrorCode.InvalidValue, "/snapshotId", $"snapshot must be exactly {profile.SnapshotId}"));
        if (!string.Equals(catalog.SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModCatalogErrorCode.InvalidValue, "/snapshotContentSha256", "snapshot content digest does not match the canonical profile"));
        if (!string.Equals(catalog.SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModCatalogErrorCode.InvalidValue, "/snapshotManifestSha256", "snapshot manifest digest does not match the canonical profile"));
        return catalog with
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            Errors = errors.OrderBy(e => e.Code).ThenBy(e => e.Path, StringComparer.Ordinal).ThenBy(e => e.Message, StringComparer.Ordinal).ToList()
        };
    }

    /// <summary>
    /// Returns only variants whose target identity is exactly the requested
    /// profile target.  Callers must not use a nearest or family-level
    /// fallback: an empty result is an explicit unsupported-version stop and
    /// multiple rows are an invalid catalog input. The evidence-aware
    /// dependency resolver is the only path that may select a non-exact
    /// family variant, and it requires a validated runtime observation.
    /// </summary>
    public static IReadOnlyList<ModCompatibilityVariant> SelectExactVariants(
        ModManifest manifest, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(profile);
        return SelectExactVariants(manifest, profile.TargetGameVersion);
    }

    public static IReadOnlyList<ModCompatibilityVariant> SelectExactVariants(
        ModManifest manifest, string targetGameVersion)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var target = (targetGameVersion ?? "").Trim().TrimStart('v', 'V');
        return manifest.CompatibilityVariants
            .Where(v => string.Equals(v.TargetGameVersion, target, StringComparison.Ordinal))
            .OrderBy(v => v.RelativeDirectory, StringComparer.Ordinal)
            .ToArray();
    }

    private static ModManifest? ParseManifest(JsonElement json, string path, ModSource source, IReadOnlyList<ModFileSummary> files, string target, string itemDir, List<ModCatalogError> errors)
    {
        foreach (var field in RequiredManifestFields) if (!json.TryGetProperty(field, out var p) || p.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(p.GetString())) { errors.Add(new(ModCatalogErrorCode.MissingField, path, $"required field '{field}' is missing")); return null; }
        var id = json.GetProperty("id").GetString()!.Trim(); var name = json.GetProperty("name").GetString()!.Trim(); var versionRaw = json.GetProperty("version").GetString()!.Trim();
        if (!TryVersion(versionRaw, out var version)) { errors.Add(new(ModCatalogErrorCode.InvalidValue, path, "version is invalid")); return null; }
        string? rawGame = json.TryGetProperty("min_game_version", out var gp) && gp.ValueKind == JsonValueKind.String ? gp.GetString() : null;
        string? game = null; var warnings = new List<string>();
        if (!string.IsNullOrWhiteSpace(rawGame)) { if (!TryVersion(rawGame!, out game)) { errors.Add(new(ModCatalogErrorCode.InvalidValue, path, "min_game_version is invalid")); return null; } }
        var deps = new List<ModDependency>();
        if (json.TryGetProperty("dependencies", out var dp) && dp.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            if (dp.ValueKind != JsonValueKind.Array) { errors.Add(new(ModCatalogErrorCode.InvalidFormat, path, "dependencies must be an array")); return null; }
            foreach (var d in dp.EnumerateArray()) { if (d.ValueKind != JsonValueKind.Object || !d.TryGetProperty("id", out var di) || di.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(di.GetString())) { errors.Add(new(ModCatalogErrorCode.MissingField, path, "dependency id is missing")); continue; } var raw = d.TryGetProperty("min_version", out var mi) && mi.ValueKind == JsonValueKind.String ? mi.GetString() : null; string? min = null; if (!string.IsNullOrWhiteSpace(raw) && !TryVersion(raw!, out min)) errors.Add(new(ModCatalogErrorCode.InvalidValue, path, $"dependency version '{raw}' is invalid")); deps.Add(new(di.GetString()!.Trim(), min, raw)); }
        }
        var package = files.Where(f => !f.RelativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || string.Equals(f.RelativePath, path, StringComparison.OrdinalIgnoreCase)).ToList();
        var variants = ParseVariants(files, itemDir, path, target, errors);
        foreach (var duplicate in variants.GroupBy(v => v.TargetGameVersion, StringComparer.Ordinal).Where(g => g.Count() > 1))
            errors.Add(new(ModCatalogErrorCode.InvalidValue, path,
                $"compatibility target '{duplicate.Key}' is declared more than once"));
        var sourceEvidence = ResolveSourceVersionEvidence(json, path, files, itemDir, variants);
        var hasDll = json.TryGetProperty("has_dll", out var hd) && hd.ValueKind == JsonValueKind.True || files.Any(f => f.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        var hasPck = json.TryGetProperty("has_pck", out var hp) && hp.ValueKind == JsonValueKind.True || files.Any(f => f.RelativePath.EndsWith(".pck", StringComparison.OrdinalIgnoreCase));
        var affects = json.TryGetProperty("affects_gameplay", out var ag) && ag.ValueKind == JsonValueKind.True;
        return new ModManifest(id, name, version!, game, rawGame, affects, deps.OrderBy(d => d.ModId, StringComparer.Ordinal).ToList(), source, path, hasDll, hasPck, package, variants, warnings)
        {
            SourceVersionEvidence = sourceEvidence
        };
    }

    private static ModSourceVersionEvidence ResolveSourceVersionEvidence(
        JsonElement manifest, string manifestPath, IReadOnlyList<ModFileSummary> files,
        string itemDir, IReadOnlyList<ModCompatibilityVariant> variants)
    {
        // Explicit manifest identity has precedence over all package-level
        // hints.  Deliberately exclude min_game_version: it is a lower bound,
        // not the version the assembly was built against.
        var manifestVersion = TryManifestSourceVersion(manifest, out var manifestKey, out var manifestValue);
        if (manifestVersion)
        {
            var digest = FindDigest(files, manifestPath);
            return new(ModSourceVersionEvidence.ManifestKind, manifestValue, manifestPath + "/" + manifestKey, digest)
            {
                Candidates = [manifestValue!]
            };
        }

        // A compat-target file is an explicit declaration.  A package may
        // carry multiple variants; retain their evidence in a deterministic
        // path and only select a value when the declaration is unambiguous.
        var compat = new List<(string Value, string Path, string Digest)>();
        foreach (var file in files.Where(x => x.RelativePath.EndsWith("compat-target.txt", StringComparison.OrdinalIgnoreCase)))
        {
            var full = Path.Combine(itemDir, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                var raw = File.ReadAllText(full).Trim();
                if (TryVersion(raw, out var value) && value is not null)
                    compat.Add((value, file.RelativePath, file.Sha256));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        foreach (var variant in variants.Where(v => IsSafeVersion(v.TargetGameVersion)))
        {
            var path = variant.RelativeDirectory + "/compat-target";
            var digest = FindDigest(files, variant.RelativeDirectory + "/compat-target.txt");
            compat.Add((variant.TargetGameVersion, path, digest));
        }
        var compatDistinct = compat
            .GroupBy(x => x.Value, StringComparer.Ordinal)
            .Select(x => x.First())
            .OrderBy(x => x.Value, StringComparer.Ordinal)
            .ToList();
        if (compatDistinct.Count == 1)
            return new(ModSourceVersionEvidence.CompatTargetKind, compatDistinct[0].Value, compatDistinct[0].Path, compatDistinct[0].Digest)
            {
                Candidates = [compatDistinct[0].Value]
            };
        if (compatDistinct.Count > 1)
            return new ModSourceVersionEvidence(ModSourceVersionEvidence.CompatTargetKind, null,
                string.Join("|", compatDistinct.Select(x => x.Path)),
                Digest(compatDistinct.Select(x => $"{x.Path}\n{x.Value}\n{x.Digest}")))
            {
                Candidates = compatDistinct.Select(x => x.Value).ToList()
            };

        // Last, inspect explicit assembly metadata.  AssemblyVersion alone is
        // intentionally not used: it is normally the Mod's own version and
        // would be an unsafe source-version guess.
        foreach (var file in files.Where(x => x.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.RelativePath, StringComparer.Ordinal))
        {
            var full = Path.Combine(itemDir, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (TryAssemblySourceVersion(full, out var value, out var detail) && value is not null)
                return new ModSourceVersionEvidence(ModSourceVersionEvidence.AssemblyKind, value, file.RelativePath + (string.IsNullOrWhiteSpace(detail) ? "" : ":" + detail), file.Sha256)
                {
                    Candidates = [value]
                };
        }

        return ModSourceVersionEvidence.Unknown;
    }

    private static bool TryManifestSourceVersion(JsonElement manifest, out string key, out string? value)
    {
        key = ""; value = null;
        // Keep this list explicit so lower-bound and package-version fields
        // cannot accidentally become source identity.
        var keys = new[] { "source_game_version", "sourceGameVersion", "source_version", "sourceVersion", "game_version", "gameVersion", "target_game_version", "targetGameVersion", "built_for_game_version", "builtForGameVersion" };
        foreach (var candidate in keys)
        {
            if (!manifest.TryGetProperty(candidate, out var property) || property.ValueKind != JsonValueKind.String)
                continue;
            var raw = property.GetString();
            if (TryVersion(raw, out var normalized) && normalized is not null)
            {
                key = candidate; value = normalized; return true;
            }
        }
        return false;
    }

    private static bool TryAssemblySourceVersion(string path, out string? value, out string detail)
    {
        value = null; detail = "";
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) return false;
            var reader = pe.GetMetadataReader();
            foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
            {
                var attribute = reader.GetCustomAttribute(handle);
                var typeName = GetAttributeTypeName(reader, attribute.Constructor);
                if (typeName.EndsWith("AssemblyInformationalVersionAttribute", StringComparison.Ordinal))
                {
                    var raw = ReadSerializedString(reader, attribute.Value);
                    if (TryVersion(raw, out var normalized) && normalized is not null)
                    {
                        value = normalized; detail = "AssemblyInformationalVersion"; return true;
                    }
                }
                else if (typeName.EndsWith("AssemblyMetadataAttribute", StringComparison.Ordinal))
                {
                    var pair = ReadSerializedPair(reader, attribute.Value);
                    if (pair is not null && IsSourceVersionMetadataKey(pair.Value.Key) && TryVersion(pair.Value.Value, out var normalized) && normalized is not null)
                    {
                        value = normalized; detail = "AssemblyMetadata:" + pair.Value.Key; return true;
                    }
                }
            }
        }
        catch (BadImageFormatException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return false;
    }

    private static bool IsSourceVersionMetadataKey(string key)
    {
        var normalized = key.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();
        return normalized is "gameversion" or "sourcegameversion" or "targetgameversion" or "builtforgameversion" or "compatibilitytarget";
    }

    private static string GetAttributeTypeName(MetadataReader reader, EntityHandle constructor)
    {
        EntityHandle parent = constructor.Kind == HandleKind.MemberReference
            ? reader.GetMemberReference((MemberReferenceHandle)constructor).Parent
            : default;
        return parent.Kind switch
        {
            HandleKind.TypeReference => reader.GetString(reader.GetTypeReference((TypeReferenceHandle)parent).Name),
            HandleKind.TypeDefinition => reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle)parent).Name),
            _ => ""
        };
    }

    private static string? ReadSerializedString(MetadataReader reader, BlobHandle blob)
    {
        var bytes = reader.GetBlobReader(blob);
        if (bytes.ReadUInt16() != 1) return null;
        return bytes.ReadSerializedString();
    }

    private static KeyValuePair<string, string>? ReadSerializedPair(MetadataReader reader, BlobHandle blob)
    {
        var bytes = reader.GetBlobReader(blob);
        if (bytes.ReadUInt16() != 1) return null;
        var key = bytes.ReadSerializedString();
        var value = bytes.ReadSerializedString();
        return key is null || value is null ? null : new(key, value);
    }

    private static string FindDigest(IReadOnlyList<ModFileSummary> files, string path)
        => files.FirstOrDefault(x => string.Equals(x.RelativePath, Normalize(path), StringComparison.OrdinalIgnoreCase))?.Sha256 ?? "";

    private static IReadOnlyList<ModCompatibilityVariant> ParseVariants(IReadOnlyList<ModFileSummary> files, string itemDir, string manifestPath, string target, List<ModCatalogError> errors)
    {
        var result = new List<ModCompatibilityVariant>();
        foreach (var f in files.Where(f => f.RelativePath.EndsWith("variants.manifest", StringComparison.OrdinalIgnoreCase)))
        {
            try { using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(itemDir, f.RelativePath.Replace('/', Path.DirectorySeparatorChar)))); if (doc.RootElement.TryGetProperty("variants", out var vs) && vs.ValueKind == JsonValueKind.Array) foreach (var v in vs.EnumerateArray()) { var t = v.TryGetProperty("compatTarget", out var tp) ? tp.GetString() : null; if (string.IsNullOrWhiteSpace(t)) continue; var candidate = files.Select(x => x.RelativePath.Replace('\\', '/')).FirstOrDefault(x => x.Contains("/" + t + "/", StringComparison.Ordinal)); var dir = candidate is null ? "" : candidate[..candidate.IndexOf("/" + t + "/", StringComparison.Ordinal)]; var relative = string.IsNullOrEmpty(dir) ? t! : dir + "/" + t; result.Add(new(t!, relative, files.Where(x => x.RelativePath.StartsWith(relative + "/", StringComparison.Ordinal)).ToList())); } }
            catch (JsonException ex) { errors.Add(new(ModCatalogErrorCode.InvalidFormat, f.RelativePath, ex.Message)); }
        }
        foreach (var dir in files.Select(f => string.Join('/', f.RelativePath.Split('/').Take(Math.Max(0, f.RelativePath.Split('/').Length - 1)))).Where(x => x.Length > 0).Distinct(StringComparer.Ordinal)) { var name = dir.Split('/').Last(); if (IsSafeVersion(name) && files.Any(f => f.RelativePath.StartsWith(dir + "/", StringComparison.Ordinal)) && !result.Any(v => v.RelativeDirectory == dir)) result.Add(new(name, dir, files.Where(f => f.RelativePath.StartsWith(dir + "/", StringComparison.Ordinal)).ToList())); }
        return result.OrderBy(v => v.TargetGameVersion, StringComparer.Ordinal).ThenBy(v => v.RelativeDirectory, StringComparer.Ordinal).ToList();
    }

    private static ModCatalog Empty(string path, string targetGameVersion, List<ModCatalogError> errors, ModCatalogError error) => new("mod-catalog/v1", Path.GetFileName(path), "", targetGameVersion, [], [], "", errors.Append(error).ToList());
    private static DateTimeOffset ParseDate(string? value) => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d : DateTimeOffset.UnixEpoch;
    private static bool TryVersion(string? raw, out string? normalized) { normalized = null; if (string.IsNullOrWhiteSpace(raw)) return false; var s = raw.Trim().TrimStart('v', 'V'); if (!IsSafeVersion(s)) return false; normalized = s; return true; }
    private static bool IsSafeVersion(string s) => System.Text.RegularExpressions.Regex.IsMatch(s ?? "", "^\\d+\\.\\d+\\.\\d+(?:[-+][0-9A-Za-z.-]+)?$");
    private static bool SafeRelative(string p) => !string.IsNullOrWhiteSpace(p) && !Path.IsPathRooted(p) && p.Replace('\\', '/').Split('/').All(x => x is not ".." and not "");
    private static string Normalize(string? p) => (p ?? "").Replace('\\', '/').TrimStart('/');
    private static bool IsWithin(string root, string path) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    private static string FileDigest(string path) => File.Exists(path) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant() : "";
    private static string Digest(IEnumerable<string> rows) { using var sha = SHA256.Create(); var bytes = Encoding.UTF8.GetBytes(string.Join("\n", rows.OrderBy(x => x, StringComparer.Ordinal))); return Convert.ToHexString(sha.ComputeHash(bytes)).ToLowerInvariant(); }

    private sealed class SnapshotDto { public string? Schema { get; set; } public string? CapturedUtc { get; set; } public string? SnapshotDirectory { get; set; } public string? SnapshotContentSha256 { get; set; } public List<ItemDto>? Items { get; set; } }
    private sealed class ItemDto { public string? WorkshopId { get; set; } public string? SnapshotPath { get; set; } public List<FileDto>? Files { get; set; } public List<MetadataDto>? Metadata { get; set; } }
    private sealed class FileDto { public string? Path { get; set; } public long Length { get; set; } public string? Sha256 { get; set; } }
    private sealed class MetadataDto { public string? Path { get; set; } }
}



