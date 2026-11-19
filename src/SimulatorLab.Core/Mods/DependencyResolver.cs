using System.Globalization;

namespace SimulatorLab.Core.Mods;

public sealed record DependencyDiagnostic(
    ModCatalogErrorCode Code, string ModId, string? DependencyId, string Message);

public sealed record DependencyGraphNode(
    string ModId, string Version, string WorkshopId, bool Selected, ModManifest Manifest);

public sealed record DependencyGraphEdge(
    string SourceModId, string TargetModId, string? MinimumVersion, string DeclaredPath);

public sealed record SelectedModVariant(
    string ModId, string TargetGameVersion, string RelativeDirectory,
    IReadOnlyList<ModFileSummary> Files, string Reason)
{
    public string SelectionMode { get; init; } = "exact-directory";
    public string? SourceVariantTargetGameVersion { get; init; }
    public string? EvidenceId { get; init; }
}

public sealed record DependencyResolution(
    string Schema,
    string SnapshotId,
    string SnapshotContentSha256,
    string TargetGameVersion,
    IReadOnlyList<DependencyGraphNode> Nodes,
    IReadOnlyList<DependencyGraphEdge> Edges,
    IReadOnlyList<SelectedModVariant> SelectedVariants,
    IReadOnlyList<string> DependencyClosure,
    IReadOnlyList<string> TopologicalOrder,
    IReadOnlyList<IReadOnlyList<string>> Cycles,
    IReadOnlyList<DependencyDiagnostic> Diagnostics)
{
    public string? ProfileId { get; init; }
    public string? ProfileDigest { get; init; }
    public string SnapshotManifestSha256 { get; init; } = "";

    public bool IsSuccess => Diagnostics.Count == 0 && Cycles.Count == 0;
    public IReadOnlyList<string> LoadOrder => TopologicalOrder;
    public IReadOnlyList<DependencyDiagnostic> DependencyDiagnostics => Diagnostics;
}

public static class DependencyResolver
{
    public const string TargetGameVersion = ModCatalogConstants.TargetGameVersion;

    public static DependencyResolution Resolve(ModCatalog catalog, IEnumerable<string>? requestedModIds = null)
        => Resolve(catalog, requestedModIds, TargetGameVersion);

    /// <summary>
    /// Resolves the complete dependency closure declared by a canonical
    /// profile.  A profile is an immutable input boundary, so this overload
    /// treats its closure as the requested roots and refuses to silently add
    /// an undeclared package or substitute a different package version.
    /// </summary>
    public static DependencyResolution Resolve(ModCatalog catalog, CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var expected = NormalizeProfileClosure(profile.DependencyClosure);
        var result = Resolve(catalog, expected.Ids, profile);
        var diagnostics = result.Diagnostics.ToList();

        foreach (var malformed in expected.Errors)
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, "<profile>/dependencyClosure", null, malformed));

        var actual = result.DependencyClosure.ToHashSet(StringComparer.Ordinal);
        foreach (var id in expected.Ids.Where(x => !actual.Contains(x)).OrderBy(x => x, StringComparer.Ordinal))
            diagnostics.Add(new(ModCatalogErrorCode.DependencyMissing, id, id,
                $"profile dependency closure member '{id}' was not resolved"));
        foreach (var id in actual.Where(x => !expected.Ids.Contains(x, StringComparer.Ordinal)).OrderBy(x => x, StringComparer.Ordinal))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, id, null,
                $"resolved dependency closure contains undeclared profile member '{id}'"));

        foreach (var row in expected.Versioned)
        {
            if (catalog.Manifests.FirstOrDefault(x => x.ModId == row.Id) is not { } manifest)
                continue;
            if (!string.Equals(manifest.Version, row.Version, StringComparison.Ordinal))
                diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, row.Id, null,
                    $"profile requires {row.Id}@{row.Version}, catalog provides {manifest.Version}"));
        }

        return result with
        {
            Diagnostics = diagnostics
                .DistinctBy(d => (d.Code, d.ModId, d.DependencyId, d.Message))
                .OrderBy(d => d.Code).ThenBy(d => d.ModId, StringComparer.Ordinal)
                .ThenBy(d => d.DependencyId ?? "", StringComparer.Ordinal)
                .ThenBy(d => d.Message, StringComparer.Ordinal).ToList()
        };
    }

    /// <summary>
    /// Resolves a catalog for an explicit canonical-input target. The legacy
    /// overload remains pinned to the historical 0.111.0 profile; new
    /// re-adaptation runs must pass the profile's target version here.
    /// </summary>
    public static DependencyResolution Resolve(ModCatalog catalog, IEnumerable<string>? requestedModIds, string targetGameVersion)
        => ResolveInternal(catalog, requestedModIds, targetGameVersion, null, null);

    private static DependencyResolution ResolveInternal(
        ModCatalog catalog, IEnumerable<string>? requestedModIds, string targetGameVersion,
        CanonicalInputProfileV1? profile, ModRuntimeCompatibilityEvidenceV1? runtimeEvidence)
    {
        var diagnostics = new List<DependencyDiagnostic>();
        var duplicateManifestGroups = catalog.Manifests
            .Where(m => !string.IsNullOrWhiteSpace(m.ModId))
            .GroupBy(m => m.ModId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();
        foreach (var group in duplicateManifestGroups)
            diagnostics.Add(new(ModCatalogErrorCode.DuplicateId, group.Key, null,
                $"catalog contains duplicate mod id '{group.Key}'"));
        // Keep one deterministic row for graph traversal.  The duplicate
        // diagnostic above is retained and makes the resolution fail closed.
        var manifests = catalog.Manifests
            .GroupBy(m => m.ModId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.ManifestRelativePath, StringComparer.Ordinal).First(), StringComparer.Ordinal);
        var nodes = manifests.Values.OrderBy(m => m.ModId, StringComparer.Ordinal)
            .Select(m => new DependencyGraphNode(m.ModId, m.Version, m.Source.WorkshopId, false, m)).ToList();
        var selected = SelectRoots(manifests, requestedModIds, diagnostics);
        var closure = new HashSet<string>(StringComparer.Ordinal);
        var edges = new List<DependencyGraphEdge>();
        var variants = new List<SelectedModVariant>();

        if (!TryParseVersion(targetGameVersion, out _))
            diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, "<catalog>", null, "target game version is missing or invalid"));
        if (!string.Equals(catalog.TargetGameVersion, targetGameVersion, StringComparison.Ordinal))
            diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, "<catalog>", null,
                $"catalog target must be exactly {targetGameVersion}"));
        if (catalog.Errors.Any(e => e.Code == ModCatalogErrorCode.DuplicateId))
            diagnostics.Add(new(ModCatalogErrorCode.DuplicateId, "<catalog>", null, "catalog contains duplicate mod ids"));
        foreach (var error in catalog.Errors.Where(e => e.Code is ModCatalogErrorCode.DependencyMissing or ModCatalogErrorCode.UnsupportedVersion or ModCatalogErrorCode.InvalidValue or ModCatalogErrorCode.DuplicateId or ModCatalogErrorCode.RuntimeFailure))
            diagnostics.Add(new(error.Code, error.Path, null, error.Message));

        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var root in selected.OrderBy(x => x, StringComparer.Ordinal))
            Visit(root, manifests, closure, edges, variants, diagnostics, visiting, visited, new List<string>(), targetGameVersion, profile, runtimeEvidence);

        nodes = nodes.Select(n => n with { Selected = closure.Contains(n.ModId) }).ToList();
        var cycles = FindCycles(closure, edges);
        foreach (var cycle in cycles)
            diagnostics.Add(new(ModCatalogErrorCode.RuntimeFailure, cycle[0], null,
                $"dependency cycle: {string.Join(" -> ", cycle)}"));

        var order = TopologicalOrder(closure, edges, cycles);
        diagnostics = diagnostics
            .OrderBy(d => d.Code).ThenBy(d => d.ModId, StringComparer.Ordinal)
            .ThenBy(d => d.DependencyId ?? "", StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal).ToList();
        return new DependencyResolution(
            "mod-dependency-resolution/v1", catalog.SnapshotId, catalog.SnapshotContentSha256,
            targetGameVersion, nodes, edges.OrderBy(e => e.SourceModId, StringComparer.Ordinal)
                .ThenBy(e => e.TargetModId, StringComparer.Ordinal).ToList(),
            variants.OrderBy(v => v.ModId, StringComparer.Ordinal).ToList(),
            closure.OrderBy(x => x, StringComparer.Ordinal).ToList(), order, cycles,
            diagnostics.DistinctBy(d => (d.Code, d.ModId, d.DependencyId, d.Message)).ToList());
    }

    /// <summary>
    /// Resolves a catalog using the complete canonical profile identity. The
    /// target game, snapshot, and snapshot digest must all agree with the
    /// catalog before an exact compatibility variant can be accepted.
    /// </summary>
    public static DependencyResolution Resolve(
        ModCatalog catalog,
        IEnumerable<string>? requestedModIds,
        CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var profileErrors = profile.Validate();
        if (profileErrors.Count > 0)
            throw new ArgumentException(string.Join("; ", profileErrors), nameof(profile));

        var resolution = ResolveInternal(catalog, requestedModIds, profile.TargetGameVersion, profile, null);
        var diagnostics = resolution.Diagnostics.ToList();
        if (!string.Equals(catalog.SnapshotId, profile.SnapshotId, StringComparison.Ordinal))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, "<catalog>", null, $"catalog snapshot must be exactly {profile.SnapshotId}"));
        if (!string.Equals(catalog.SnapshotContentSha256, profile.SnapshotContentSha256, StringComparison.OrdinalIgnoreCase))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, "<catalog>", null, "catalog snapshot content digest does not match the canonical profile"));
        if (!string.Equals(catalog.SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, "<catalog>", null, "catalog snapshot manifest digest does not match the canonical profile"));
        return resolution with
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            SnapshotManifestSha256 = catalog.SnapshotManifestSha256,
            Diagnostics = diagnostics
                .OrderBy(d => d.Code)
                .ThenBy(d => d.ModId, StringComparer.Ordinal)
                .ThenBy(d => d.DependencyId ?? "", StringComparer.Ordinal)
                .ThenBy(d => d.Message, StringComparer.Ordinal)
                .ToList()
        };
    }

    /// <summary>
    /// Resolves a canonical profile with a real-game observation. The
    /// observation can authorize an existing family variant when the package
    /// has no exact patch directory. The bytes and directory remain explicit.
    /// </summary>
    public static DependencyResolution Resolve(
        ModCatalog catalog,
        IEnumerable<string>? requestedModIds,
        CanonicalInputProfileV1 profile,
        ModRuntimeCompatibilityEvidenceV1 runtimeEvidence)
    {
        ArgumentNullException.ThrowIfNull(runtimeEvidence);
        var evidenceErrors = runtimeEvidence.Validate(profile);
        if (evidenceErrors.Count > 0)
            throw new ArgumentException(string.Join("; ", evidenceErrors), nameof(runtimeEvidence));

        var resolution = ResolveInternal(catalog, requestedModIds, profile.TargetGameVersion, profile, runtimeEvidence);
        return resolution with
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            SnapshotManifestSha256 = catalog.SnapshotManifestSha256,
            Diagnostics = resolution.Diagnostics
                .OrderBy(d => d.Code).ThenBy(d => d.ModId, StringComparer.Ordinal)
                .ThenBy(d => d.DependencyId ?? "", StringComparer.Ordinal)
                .ThenBy(d => d.Message, StringComparer.Ordinal).ToList()
        };
    }

    private static HashSet<string> SelectRoots(
        IReadOnlyDictionary<string, ModManifest> manifests, IEnumerable<string>? requested, List<DependencyDiagnostic> diagnostics)
    {
        var roots = (requested ?? manifests.Keys).Select(x => x.Trim()).Where(x => x.Length > 0)
            .Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        foreach (var id in roots.Where(id => !manifests.ContainsKey(id)).OrderBy(x => x, StringComparer.Ordinal))
            diagnostics.Add(new(ModCatalogErrorCode.DependencyMissing, id, id, $"requested mod '{id}' is missing"));
        return roots.Where(manifests.ContainsKey).ToHashSet(StringComparer.Ordinal);
    }

    private sealed record ProfileClosure(IReadOnlyList<string> Ids, IReadOnlyList<(string Id, string Version)> Versioned, IReadOnlyList<string> Errors);

    private static ProfileClosure NormalizeProfileClosure(IReadOnlyList<string> values)
    {
        var ids = new List<string>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var versioned = new List<(string Id, string Version)>();
        var errors = new List<string>();
        foreach (var raw in values ?? [])
        {
            var value = raw?.Trim() ?? "";
            if (value.Length == 0) { errors.Add("profile dependency closure contains an empty identity"); continue; }
            var at = value.IndexOf('@');
            var id = at < 0 ? value : value[..at].Trim();
            var version = at < 0 ? "" : value[(at + 1)..].Trim();
            if (id.Length == 0 || (at >= 0 && !TryParseVersion(version, out _)))
            {
                errors.Add($"profile dependency closure identity '{value}' is malformed");
                continue;
            }
            if (!seenIds.Add(id)) errors.Add($"profile dependency closure contains duplicate identity '{id}'");
            else ids.Add(id);
            if (at >= 0) versioned.Add((id, version));
        }
        return new(ids.OrderBy(x => x, StringComparer.Ordinal).ToList(), versioned, errors);
    }

    private static void Visit(string id, IReadOnlyDictionary<string, ModManifest> manifests, HashSet<string> closure,
        List<DependencyGraphEdge> edges, List<SelectedModVariant> variants, List<DependencyDiagnostic> diagnostics,
        HashSet<string> visiting, HashSet<string> visited, List<string> path, string targetGameVersion,
        CanonicalInputProfileV1? profile, ModRuntimeCompatibilityEvidenceV1? runtimeEvidence)
    {
        if (visited.Contains(id)) return;
        if (visiting.Contains(id)) return;
        if (!manifests.TryGetValue(id, out var manifest))
        {
            diagnostics.Add(new(ModCatalogErrorCode.DependencyMissing, path.FirstOrDefault() ?? id, id,
                $"dependency '{id}' is missing"));
            return;
        }
        visiting.Add(id); path.Add(id); closure.Add(id);
        ValidateManifest(manifest, diagnostics, targetGameVersion);
        var exactVariants = ModCatalogParser.SelectExactVariants(manifest, targetGameVersion);
        if (manifest.CompatibilityVariants.Count > 0 && exactVariants.Count == 0)
        {
            if (profile is not null && runtimeEvidence?.TryGet(id, profile, out var observation) == true &&
                observation.SelectedVariantTargetGameVersion is { Length: > 0 } sourceTarget &&
                observation.SelectedVariantDirectory is { Length: > 0 } sourceDirectory)
            {
                var candidates = manifest.CompatibilityVariants.Where(v =>
                    string.Equals(v.TargetGameVersion, sourceTarget, StringComparison.Ordinal) &&
                    string.Equals(v.RelativeDirectory, sourceDirectory, StringComparison.Ordinal)).ToList();
                if (candidates.Count == 1)
                {
                    var candidate = candidates[0];
                    variants.Add(new(id, targetGameVersion, candidate.RelativeDirectory, candidate.Files,
                        $"runtime evidence {observation.EvidenceId} authorizes family variant {sourceTarget}")
                    {
                        SelectionMode = "runtime-evidence",
                        SourceVariantTargetGameVersion = sourceTarget,
                        EvidenceId = observation.EvidenceId
                    });
                }
                else
                    diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, id, null,
                        $"runtime evidence names no unique catalog variant {sourceDirectory} for {targetGameVersion}"));
            }
            else
                diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, id, null,
                    $"no exact compatibility variant for {targetGameVersion}"));
        }
        else if (exactVariants.Count > 1)
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, id, null,
                $"multiple exact compatibility variants for {targetGameVersion}"));
        else if (exactVariants.Count == 1)
        {
            var variant = exactVariants[0];
            variants.Add(new(id, targetGameVersion, variant.RelativeDirectory, variant.Files, "exact target match")
            {
                SourceVariantTargetGameVersion = variant.TargetGameVersion
            });
        }

        foreach (var dep in manifest.Dependencies.OrderBy(d => d.ModId, StringComparer.Ordinal))
        {
            edges.Add(new(id, dep.ModId, dep.MinimumVersion, manifest.ManifestRelativePath));
            if (!manifests.TryGetValue(dep.ModId, out var dependency))
            {
                diagnostics.Add(new(ModCatalogErrorCode.DependencyMissing, id, dep.ModId,
                    $"dependency '{dep.ModId}' is missing"));
                continue;
            }
            if (dep.MinimumVersion is not null && TryParseVersion(dep.MinimumVersion, out var minimum) && TryParseVersion(dependency.Version, out var actual) && CompareVersions(actual!, minimum!) < 0)
                diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, id, dep.ModId,
                    $"dependency '{dep.ModId}' version {dependency.Version} is below minimum {dep.MinimumVersion}"));
            Visit(dep.ModId, manifests, closure, edges, variants, diagnostics, visiting, visited, path, targetGameVersion, profile, runtimeEvidence);
        }
        path.RemoveAt(path.Count - 1); visiting.Remove(id); visited.Add(id);
    }

    private static void ValidateManifest(ModManifest manifest, List<DependencyDiagnostic> diagnostics, string targetGameVersion)
    {
        if (!TryParseVersion(manifest.Version, out _))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, manifest.ModId, null, "mod version is invalid"));
        if (manifest.MinimumGameVersion is not null && (!TryParseVersion(manifest.MinimumGameVersion, out var min) || !TryParseVersion(targetGameVersion, out var target) || CompareVersions(target!, min!) < 0))
            diagnostics.Add(new(ModCatalogErrorCode.UnsupportedVersion, manifest.ModId, null,
                $"minimum game version {manifest.RawMinimumGameVersion ?? manifest.MinimumGameVersion} is not satisfied"));
        foreach (var dependency in manifest.Dependencies.Where(d => d.MinimumVersion is not null && !TryParseVersion(d.MinimumVersion, out _)))
            diagnostics.Add(new(ModCatalogErrorCode.InvalidValue, manifest.ModId, dependency.ModId, "dependency minimum version is invalid"));
    }

    private static List<IReadOnlyList<string>> FindCycles(HashSet<string> closure, IReadOnlyList<DependencyGraphEdge> edges)
    {
        var result = new List<IReadOnlyList<string>>(); var state = new Dictionary<string, int>(StringComparer.Ordinal); var stack = new List<string>();
        void Dfs(string id)
        {
            state[id] = 1; stack.Add(id);
            foreach (var next in edges.Where(e => e.SourceModId == id).Select(e => e.TargetModId).Where(closure.Contains).OrderBy(x => x, StringComparer.Ordinal))
            {
                if (!state.TryGetValue(next, out var s)) Dfs(next);
                else if (s == 1) { var start = stack.IndexOf(next); if (start >= 0) result.Add(stack.Skip(start).Append(next).ToList()); }
            }
            stack.RemoveAt(stack.Count - 1); state[id] = 2;
        }
        foreach (var id in closure.OrderBy(x => x, StringComparer.Ordinal)) if (!state.ContainsKey(id)) Dfs(id);
        return result.GroupBy(c => string.Join("\u001f", c), StringComparer.Ordinal).Select(g => g.First()).OrderBy(c => string.Join("\u001f", c), StringComparer.Ordinal).ToList();
    }

    private static List<string> TopologicalOrder(HashSet<string> closure, IReadOnlyList<DependencyGraphEdge> edges, IReadOnlyList<IReadOnlyList<string>> cycles)
    {
        var cyclic = cycles.SelectMany(x => x.Take(x.Count - 1)).ToHashSet(StringComparer.Ordinal);
        var indegree = closure.Where(x => !cyclic.Contains(x)).ToDictionary(x => x, _ => 0, StringComparer.Ordinal);
        foreach (var e in edges) if (indegree.ContainsKey(e.SourceModId) && indegree.ContainsKey(e.TargetModId)) indegree[e.SourceModId]++;
        var ready = new SortedSet<string>(indegree.Where(x => x.Value == 0).Select(x => x.Key), StringComparer.Ordinal); var order = new List<string>();
        while (ready.Count > 0) { var id = ready.Min!; ready.Remove(id); order.Add(id); foreach (var e in edges.Where(e => e.TargetModId == id).OrderBy(e => e.SourceModId, StringComparer.Ordinal)) if (indegree.ContainsKey(e.SourceModId) && --indegree[e.SourceModId] == 0) ready.Add(e.SourceModId); }
        return order;
    }

    private static int CompareVersions(string left, string right)
    {
        var a = (TryParseVersion(left, out var ln) ? ln! : left).Split('-', 2); var b = (TryParseVersion(right, out var rn) ? rn! : right).Split('-', 2); var an = a[0].Split('.').Select(int.Parse).ToArray(); var bn = b[0].Split('.').Select(int.Parse).ToArray();
        for (var i = 0; i < 3; i++) { var c = an[i].CompareTo(bn[i]); if (c != 0) return c; }
        if (a.Length == 1 && b.Length > 1) return 1; if (a.Length > 1 && b.Length == 1) return -1; return string.Compare(a.ElementAtOrDefault(1), b.ElementAtOrDefault(1), StringComparison.Ordinal);
    }
    private static bool TryParseVersion(string? raw, out string? normalized) { normalized = null; if (string.IsNullOrWhiteSpace(raw)) return false; var s = raw.Trim().TrimStart('v', 'V'); if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^\\d+\\.\\d+\\.\\d+(?:-[0-9A-Za-z.-]+)?$")) return false; normalized = s; return true; }
}
