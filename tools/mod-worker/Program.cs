using System.Diagnostics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimulatorLab.Core.Mods;
using SimulatorLab.Core;

const string FixedSnapshotLeaf = "workshop-snapshot-20261106-163352";
const string FixedSnapshotContentSha256 = "7d23eddd8a238e248b921a0f12056c2a6a2a264936a5ad56ce9ee65b30148a73";
const string WorkerSchema = "mod-worker-run/v1";

var options = CommandLine.Parse(args);
if (options.Help)
{
    Console.WriteLine("SimulatorLab.ModWorker --input <json> --output <fresh-directory>");
    return 0;
}

var started = DateTimeOffset.UtcNow;
var runId = Guid.NewGuid().ToString("N");
var output = options.Output is null ? null : Path.GetFullPath(options.Output);
var outputOwned = false;
var errors = new List<ModWorkerError>();
var logs = new List<string>();
string? rawInput = null;
ModWorkerInput input = new();
string? inputDigest = null;
CanonicalInputProfileV1? profile = null;
ModRuntimeCompatibilityEvidenceV1? runtimeEvidence = null;
ModCatalog? catalog = null;
DependencyResolution? resolution = null;
ModWorkerDiscoverySummary? discovery = null;
ModCompatibilityPreflightV1? preflight = null;
var blockedAccess = 0;
var blockedWrites = 0;
var isolation = new ModWorkerIsolationEvidence(
    WorkerProcess: true,
    CoreLoadedModAssembly: false,
    WorkshopEnumerationAllowed: false,
    FormalSaveAccessAllowed: false,
    FormalSettingsAccessAllowed: false,
    FormalGameDataAccessAllowed: false,
    BlockedAccessAttempts: 0,
    BlockedWriteAttempts: 0,
    ModRegistrationCount: 0,
    HarmonyPatchCount: 0,
    TemporaryFileCount: 0,
    AssemblyLoadContextUnloaded: false);

try
{
    if (output is null) throw new WorkerFailure(ModWorkerErrorCode.InvalidFormat, "<command-line>", "--output is required");
    EnsureFreshOutput(output);
    Directory.CreateDirectory(output);
    outputOwned = true;
    logs.Add($"worker-start pid={Environment.ProcessId} runId={runId}");

    if (options.Input is null) throw new WorkerFailure(ModWorkerErrorCode.InvalidFormat, "<command-line>", "--input is required");
    rawInput = File.ReadAllText(options.Input);
    inputDigest = Digest(rawInput);
    input = JsonSerializer.Deserialize<ModWorkerInput>(rawInput, ModWorkerJson.Options)
        ?? throw new WorkerFailure(ModWorkerErrorCode.InvalidFormat, options.Input, "worker input is null");
    if (!string.IsNullOrWhiteSpace(options.Seed)) input = input with { Seed = options.Seed };
    if (!string.IsNullOrWhiteSpace(options.ReplayPath)) input = input with { ReplayPath = options.ReplayPath };
    if (!string.IsNullOrWhiteSpace(options.BuildManifestPath)) input = input with { BuildManifestPath = options.BuildManifestPath };
    if (!string.IsNullOrWhiteSpace(options.CanonicalProfilePath)) input = input with { CanonicalProfilePath = options.CanonicalProfilePath };
    if (!string.IsNullOrWhiteSpace(options.RuntimeCompatibilityEvidencePath)) input = input with { RuntimeCompatibilityEvidencePath = options.RuntimeCompatibilityEvidencePath };
    logs.Add($"input digest={inputDigest}");

    profile = LoadCanonicalProfile(input, errors);
    if (profile is not null)
    {
        logs.Add($"profile id={profile.ProfileId} digest={profile.ProfileDigest} target={profile.TargetGameVersion}");
        ValidateProfileProducerOverrides(input, profile, errors);
    }
    runtimeEvidence = LoadRuntimeCompatibilityEvidence(input, profile, errors);

    var snapshot = RequireSnapshot(input, profile, errors);
    if (snapshot is not null)
    {
        var targetVersion = profile?.TargetGameVersion ?? ModCatalogConstants.TargetGameVersion;
        catalog = profile is null
            ? ModCatalogParser.Parse(snapshot.Directory, snapshot.Manifest, targetVersion)
            : ModCatalogParser.Parse(snapshot.Directory, snapshot.Manifest, profile);
        if (runtimeEvidence is not null && profile is not null)
            errors.AddRange(runtimeEvidence.ValidateAgainstCatalog(catalog, profile)
                .Select(error => new ModWorkerError(ModWorkerErrorCode.InvalidFormat, input.RuntimeCompatibilityEvidencePath ?? "<runtime-evidence>", error)));
        foreach (var error in catalog.Errors)
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, error.Path, $"catalog:{error.Code}:{error.Message}"));

        if (!string.Equals(input.TargetGameVersion ?? targetVersion, targetVersion, StringComparison.Ordinal))
            errors.Add(new(ModWorkerErrorCode.UnsupportedVersion, input.TargetGameVersion ?? "", $"target game version must be exactly {targetVersion}"));
        if (profile is not null && !string.Equals(catalog.SnapshotManifestSha256, profile.SnapshotManifestSha256, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, snapshot.Manifest, "snapshot manifest digest does not match canonical profile"));

        preflight = LoadPreflight(input, profile, catalog, runtimeEvidence, errors);

        if (string.IsNullOrWhiteSpace(input.ModId))
            errors.Add(new(ModWorkerErrorCode.DependencyMissing, "<modId>", "modId is required"));
        else if (catalog.Errors.Count == 0)
        {
            resolution = profile is null
                ? DependencyResolver.Resolve(catalog, [input.ModId])
                : runtimeEvidence is null
                    ? DependencyResolver.Resolve(catalog, [input.ModId], profile)
                    : DependencyResolver.Resolve(catalog, [input.ModId], profile, runtimeEvidence);
            foreach (var diagnostic in resolution.Diagnostics)
                errors.Add(new(MapDiagnostic(diagnostic.Code), diagnostic.ModId, diagnostic.Message));
            foreach (var cycle in resolution.Cycles)
                errors.Add(new(ModWorkerErrorCode.DependencyMissing, cycle[0], $"dependency cycle: {string.Join(" -> ", cycle)}"));
            if (profile is not null && resolution.DependencyClosure.Any(id => !profile.DependencyClosure.Contains(id, StringComparer.Ordinal)))
                errors.Add(new(ModWorkerErrorCode.DependencyMissing, "<dependencyClosure>", "resolved dependency closure is outside the canonical profile closure"));
            if (profile is not null && input.DependencyClosure is { Count: > 0 } &&
                !resolution.DependencyClosure.SequenceEqual(input.DependencyClosure, StringComparer.Ordinal))
                errors.Add(new(ModWorkerErrorCode.DependencyMissing, "<dependencyClosure>", "requested dependency closure does not match canonical profile resolution"));
        }

        var approved = resolution is null || catalog is null
            ? new List<ApprovedFile>()
            : GetApprovedFiles(catalog, resolution, snapshot.Directory, preflight, input.RepairedCopyPath, errors);
        ValidateRequestedPaths(input, approved, snapshot.Directory, errors);
        ValidateAccessAttempts(input, approved, snapshot.Directory, errors, ref blockedAccess);
        ValidateWriteAttempts(input, errors, ref blockedWrites);
        var replaySha = ReadReplayEvidence(input.ReplayPath, output, snapshot.Directory, errors);
        var build = ReadBuildEvidence(input.BuildManifestPath, output, snapshot.Directory, profile, errors);

        if (errors.Count == 0)
        {
            discovery = Discover(input.ModId!, resolution!, approved, profile?.TargetGameVersion ?? ModCatalogConstants.TargetGameVersion, errors, ref isolation);
            if (discovery is not null)
                logs.Add($"discovery digest={discovery.Digest} files={discovery.Files.Count} assemblies={discovery.Assemblies.Count}");
        }

        isolation = isolation with
        {
            BlockedAccessAttempts = blockedAccess,
            BlockedWriteAttempts = blockedWrites,
            AssemblyLoadContextUnloaded = discovery is null || isolation.AssemblyLoadContextUnloaded
        };
        WriteOutputs(output, runId, started, input, options.Input ?? "", profile, runtimeEvidence, catalog, resolution, preflight, discovery, isolation, errors, inputDigest!, replaySha, build, logs);
        var exit = errors.Count == 0 ? 0 : (errors.Any(e => e.Code is ModWorkerErrorCode.AccessBlocked or ModWorkerErrorCode.WriteBlocked or ModWorkerErrorCode.EnvironmentBlocked) ? 2 : 1);
        return exit;
    }

    ValidateAccessAttempts(input, [], input.SnapshotDirectory ?? "", errors, ref blockedAccess);
    ValidateWriteAttempts(input, errors, ref blockedWrites);
    isolation = isolation with { BlockedAccessAttempts = blockedAccess, BlockedWriteAttempts = blockedWrites };
    WriteOutputs(output, runId, started, input, options.Input ?? "", profile, runtimeEvidence, catalog, resolution, preflight, discovery, isolation, errors, inputDigest ?? Digest(rawInput ?? ""), null, null, logs);
    return errors.Any(e => e.Code == ModWorkerErrorCode.EnvironmentBlocked) ? 2 : 1;
}
catch (WorkerFailure ex)
{
    errors.Add(new(ex.Code, ex.Path, ex.Message));
    if (output is not null && outputOwned)
    {
        try
        {
            Directory.CreateDirectory(output);
            WriteOutputs(output, runId, started, input, options.Input ?? "", profile, runtimeEvidence, catalog, resolution, preflight, discovery, isolation with
            {
                BlockedAccessAttempts = blockedAccess,
                BlockedWriteAttempts = blockedWrites
            }, errors, inputDigest ?? Digest(rawInput ?? ""), null, null, logs);
        }
        catch (Exception writeFailure) { Console.Error.WriteLine($"worker-output-failure:{writeFailure.Message}"); }
    }
    Console.Error.WriteLine(ex.Message);
    return 1;
}
catch (Exception ex)
{
    errors.Add(new(ModWorkerErrorCode.RuntimeFailure, "<worker>", ex.GetType().Name + ": " + ex.Message));
    if (output is not null && outputOwned)
    {
        try
        {
            Directory.CreateDirectory(output);
            WriteOutputs(output, runId, started, input, options.Input ?? "", profile, runtimeEvidence, catalog, resolution, preflight, discovery, isolation with
            {
                BlockedAccessAttempts = blockedAccess,
                BlockedWriteAttempts = blockedWrites
            }, errors, inputDigest ?? Digest(rawInput ?? ""), null, null, logs);
        }
        catch (Exception writeFailure) { Console.Error.WriteLine($"worker-output-failure:{writeFailure.Message}"); }
    }
    Console.Error.WriteLine($"worker-runtime-failure:{ex.GetType().Name}:{ex.Message}");
    return 1;
}

static void EnsureFreshOutput(string output)
{
    if (Directory.Exists(output) || File.Exists(output))
        throw new WorkerFailure(ModWorkerErrorCode.RuntimeFailure, output, "output directory must be new for every worker process");
    var normalized = output.Replace('\\', '/');
    if (normalized.Contains("/workshop-snapshot-", StringComparison.OrdinalIgnoreCase) ||
        normalized.Contains("/steamapps/workshop/", StringComparison.OrdinalIgnoreCase))
        throw new WorkerFailure(ModWorkerErrorCode.PathEscape, output, "worker output cannot be inside a snapshot or Workshop directory");
}

static CanonicalInputProfileV1? LoadCanonicalProfile(ModWorkerInput input, List<ModWorkerError> errors)
{
    var profilePath = input.CanonicalProfilePath;
    var target = input.TargetGameVersion;
    if (string.IsNullOrWhiteSpace(profilePath))
    {
        if (!string.IsNullOrWhiteSpace(target) && !string.Equals(target, ModCatalogConstants.TargetGameVersion, StringComparison.Ordinal))
            errors.Add(new(ModWorkerErrorCode.EnvironmentBlocked, "<canonicalProfilePath>", "canonical profile is required for a non-historical target game version"));
        return null;
    }

    var full = Path.GetFullPath(profilePath);
    if (IsProtectedPath(full))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, profilePath, "canonical profile must come from the repository evidence root"));
        return null;
    }
    if (!File.Exists(full))
    {
        errors.Add(new(ModWorkerErrorCode.EnvironmentBlocked, profilePath, "canonical profile is missing"));
        return null;
    }
    try
    {
        var profile = CanonicalInputProfileV1.FromJson(File.ReadAllText(full));
        errors.AddRange(profile.Validate().Select(error => new ModWorkerError(ModWorkerErrorCode.InvalidFormat, profilePath, error)));
        if (input.ProfileId is not null && !string.Equals(input.ProfileId, profile.ProfileId, StringComparison.Ordinal))
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, profilePath, "input profile ID does not match canonical profile"));
        if (input.ProfileDigest is not null && !string.Equals(input.ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, profilePath, "input profile digest does not match canonical profile"));
        return profile;
    }
    catch (JsonException ex)
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, profilePath, $"canonical profile: {ex.Message}"));
        return null;
    }
}

static void ValidateProfileProducerOverrides(ModWorkerInput input, CanonicalInputProfileV1 profile, List<ModWorkerError> errors)
{
    if (input.WorkerIdentity is not null && !string.Equals(input.WorkerIdentity, profile.Producers.Worker, StringComparison.Ordinal))
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, "<workerIdentity>", "worker identity does not match canonical profile producer"));
    if (input.AdapterIdentity is not null && !string.Equals(input.AdapterIdentity, profile.Producers.Adapter, StringComparison.Ordinal))
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, "<adapterIdentity>", "adapter identity does not match canonical profile producer"));
    if (input.CollectorIdentity is not null && !string.Equals(input.CollectorIdentity, profile.Producers.Collector, StringComparison.Ordinal))
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, "<collectorIdentity>", "collector identity does not match canonical profile producer"));
}

static ModRuntimeCompatibilityEvidenceV1? LoadRuntimeCompatibilityEvidence(
    ModWorkerInput input, CanonicalInputProfileV1? profile, List<ModWorkerError> errors)
{
    if (string.IsNullOrWhiteSpace(input.RuntimeCompatibilityEvidencePath)) return null;
    if (profile is null)
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.RuntimeCompatibilityEvidencePath, "runtime compatibility evidence requires a canonical profile"));
        return null;
    }
    var path = Path.GetFullPath(input.RuntimeCompatibilityEvidencePath);
    if (IsProtectedPath(path))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, input.RuntimeCompatibilityEvidencePath, "runtime compatibility evidence must come from the repository evidence root"));
        return null;
    }
    try
    {
        var evidence = ModRuntimeCompatibilityEvidenceV1.Load(path);
        errors.AddRange(evidence.Validate(profile).Select(error => new ModWorkerError(ModWorkerErrorCode.InvalidFormat, path, error)));
        return evidence;
    }
    catch (JsonException ex)
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, path, $"runtime compatibility evidence: {ex.Message}"));
        return null;
    }
    catch (IOException ex)
    {
        errors.Add(new(ModWorkerErrorCode.MissingFile, path, $"runtime compatibility evidence: {ex.Message}"));
        return null;
    }
}

static ModCompatibilityPreflightV1? LoadPreflight(ModWorkerInput input, CanonicalInputProfileV1? profile, ModCatalog catalog, ModRuntimeCompatibilityEvidenceV1? runtimeEvidence, List<ModWorkerError> errors)
{
    if (string.IsNullOrWhiteSpace(input.PreflightReportPath))
    {
        if (input.RequirePreflight || profile is not null)
            errors.Add(new(ModWorkerErrorCode.EnvironmentBlocked, "<preflightReportPath>", "profile-bound worker requires a preflight report"));
        return null;
    }
    if (profile is null)
    {
        errors.Add(new(ModWorkerErrorCode.EnvironmentBlocked, input.PreflightReportPath, "preflight reports require a canonical profile"));
        return null;
    }
    var reportPath = Path.GetFullPath(input.PreflightReportPath);
    if (IsProtectedPath(reportPath))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, input.PreflightReportPath, "preflight report must come from the repository evidence root"));
        return null;
    }
    if (!File.Exists(reportPath))
    {
        errors.Add(new(ModWorkerErrorCode.MissingFile, input.PreflightReportPath, "preflight report is missing"));
        return null;
    }
    try
    {
        var report = JsonSerializer.Deserialize<ModCompatibilityPreflightV1>(File.ReadAllText(reportPath), ModWorkerJson.Options);
        if (report is not null && runtimeEvidence is not null)
            report = report.PromoteRuntimeEvidence(runtimeEvidence, profile) ?? report;
        var classification = ModCompatibilityClassifierV1.Classify(report, profile);
        if (report is null || !classification.CanContinue)
        {
            errors.Add(new(ModWorkerErrorCode.UnsupportedVersion, input.PreflightReportPath,
                $"preflight stopped: {classification.StableCode}:{classification.Message}"));
            return report;
        }
        if (!string.IsNullOrWhiteSpace(input.ModId) && !string.Equals(report!.ModId, input.ModId, StringComparison.Ordinal))
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.PreflightReportPath, "preflight Mod ID does not match worker input"));
        if (report!.Outcome == ModCompatibilityOutcomeV1.Repaired && string.IsNullOrWhiteSpace(input.RepairedCopyPath))
            errors.Add(new(ModWorkerErrorCode.MissingFile, "<repairedCopyPath>", "Repaired preflight requires a repaired-copy path"));
        var catalogErrors = report!.ValidateAgainstCatalog(catalog, profile);
        foreach (var error in catalogErrors)
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.PreflightReportPath, error));
        if (!string.IsNullOrWhiteSpace(input.RepairedCopyReportPath))
            ValidateRepairedCopyReport(input, report, profile, errors);
        return report;
    }
    catch (JsonException ex)
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.PreflightReportPath, $"preflight report: {ex.Message}"));
        return null;
    }
}

static void ValidateRepairedCopyReport(ModWorkerInput input, ModCompatibilityPreflightV1 report, CanonicalInputProfileV1 profile, List<ModWorkerError> errors)
{
    var path = Path.GetFullPath(input.RepairedCopyReportPath!);
    if (IsProtectedPath(path) || !File.Exists(path))
    {
        errors.Add(new(File.Exists(path) ? ModWorkerErrorCode.PathEscape : ModWorkerErrorCode.MissingFile,
            input.RepairedCopyReportPath!, File.Exists(path) ? "repaired-copy report is outside the evidence root" : "repaired-copy report is missing"));
        return;
    }
    try
    {
        var artifact = JsonSerializer.Deserialize<RepairedCopyArtifactV1>(File.ReadAllText(path), ModWorkerJson.Options);
        var artifactErrors = artifact?.Validate() ?? ["repaired-copy report is empty"];
        if (artifactErrors.Count > 0)
        {
            foreach (var error in artifactErrors) errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.RepairedCopyReportPath!, error));
            return;
        }
        if (!string.Equals(artifact!.ProfileId, profile.ProfileId, StringComparison.Ordinal) ||
            !string.Equals(artifact.ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(artifact.ModId, report.ModId, StringComparison.Ordinal) ||
            !string.Equals(artifact.SourceAssemblySha256, report.SourceAssemblySha256, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(artifact.RepairedAssemblySha256, report.RepairedAssemblySha256, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.RepairedCopyReportPath!, "repaired-copy provenance does not match preflight"));
        if (!string.IsNullOrWhiteSpace(input.RepairedCopyPath))
        {
            var supplied = Path.GetFullPath(input.RepairedCopyPath);
            if (!File.Exists(supplied))
                errors.Add(new(ModWorkerErrorCode.MissingFile, input.RepairedCopyPath, "repaired-copy bytes are missing"));
            else
            {
                var reportDirectory = new DirectoryInfo(Path.GetDirectoryName(path)!);
                var pointerSegments = artifact.RecoveryPointer
                    .Replace('/', Path.DirectorySeparatorChar)
                    .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
                var cacheRoot = reportDirectory;
                for (var i = 0; i < pointerSegments.Length - 1 && cacheRoot is not null; i++)
                    cacheRoot = cacheRoot.Parent!;
                var expected = cacheRoot is null ? "" : Path.GetFullPath(Path.Combine(cacheRoot.FullName, artifact.RecoveryPointer.Replace('/', Path.DirectorySeparatorChar)));
                if (!string.Equals(supplied, expected, StringComparison.OrdinalIgnoreCase))
                    errors.Add(new(ModWorkerErrorCode.PathEscape, input.RepairedCopyPath, "repaired-copy recovery pointer does not match supplied path"));
            }
        }
    }
    catch (JsonException ex) { errors.Add(new(ModWorkerErrorCode.InvalidFormat, input.RepairedCopyReportPath!, $"repaired-copy report: {ex.Message}")); }
}

static SnapshotPaths? RequireSnapshot(ModWorkerInput input, CanonicalInputProfileV1? profile, List<ModWorkerError> errors)
{
    if (profile is null && !string.IsNullOrWhiteSpace(input.TargetGameVersion) && !string.Equals(input.TargetGameVersion, ModCatalogConstants.TargetGameVersion, StringComparison.Ordinal) &&
        errors.Any(error => error.Code == ModWorkerErrorCode.EnvironmentBlocked))
        return null;
    if (string.IsNullOrWhiteSpace(input.SnapshotDirectory))
    {
        errors.Add(new(ModWorkerErrorCode.MissingFile, "<snapshotDirectory>", "snapshotDirectory is required"));
        return null;
    }
    var directory = Path.GetFullPath(input.SnapshotDirectory);
    var expectedSnapshotId = profile?.SnapshotId ?? FixedSnapshotLeaf;
    var expectedContentHash = profile?.SnapshotContentSha256 ?? FixedSnapshotContentSha256;
    if (!string.Equals(Path.GetFileName(directory), expectedSnapshotId, StringComparison.Ordinal))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, input.SnapshotDirectory, $"only canonical snapshot {expectedSnapshotId} is allowed"));
        return null;
    }
    var expectedManifest = directory + ".manifest.json";
    var suppliedManifest = string.IsNullOrWhiteSpace(input.SnapshotManifestPath)
        ? expectedManifest
        : Path.GetFullPath(input.SnapshotManifestPath);
    if (!string.Equals(suppliedManifest, expectedManifest, StringComparison.OrdinalIgnoreCase))
        errors.Add(new(ModWorkerErrorCode.PathEscape, suppliedManifest, "snapshot manifest must be the fixed snapshot sibling manifest"));
    if (!File.Exists(suppliedManifest))
        errors.Add(new(ModWorkerErrorCode.MissingFile, suppliedManifest, "snapshot manifest is missing"));
    if (!Directory.Exists(directory)) errors.Add(new(ModWorkerErrorCode.MissingFile, directory, "fixed snapshot directory is missing"));
    if (!File.Exists(expectedManifest)) errors.Add(new(ModWorkerErrorCode.MissingFile, expectedManifest, "fixed snapshot manifest is missing"));
    if (errors.Count > 0) return null;
    try
    {
        using var document = JsonDocument.Parse(File.ReadAllText(expectedManifest));
        var root = document.RootElement;
        var snapshotId = root.TryGetProperty("SnapshotDirectory", out var id) ? id.GetString() : null;
        var contentHash = root.TryGetProperty("SnapshotContentSha256", out var hash) ? hash.GetString() : null;
        if (!string.Equals(snapshotId, expectedSnapshotId, StringComparison.Ordinal) ||
            !string.Equals(contentHash, expectedContentHash, StringComparison.OrdinalIgnoreCase))
            errors.Add(new(ModWorkerErrorCode.RuntimeFailure, expectedManifest, "snapshot manifest identity or content hash does not match the canonical snapshot"));
    }
    catch (JsonException ex)
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, expectedManifest, $"fixed snapshot manifest: {ex.Message}"));
    }
    if (errors.Count > 0) return null;
    return new SnapshotPaths(directory, expectedManifest);
}

static List<ApprovedFile> GetApprovedFiles(ModCatalog catalog, DependencyResolution resolution, string snapshotDirectory,
    ModCompatibilityPreflightV1? preflight, string? repairedCopyPath, List<ModWorkerError> errors)
{
    var result = new List<ApprovedFile>();
    foreach (var modId in resolution.LoadOrder)
    {
        var manifest = catalog.Manifests.FirstOrDefault(x => x.ModId == modId);
        if (manifest is null) continue;
        var variant = resolution.SelectedVariants.FirstOrDefault(x => x.ModId == modId);
        var files = variant?.Files ?? manifest.PackageFiles;
        foreach (var file in files.OrderBy(x => x.RelativePath, StringComparer.Ordinal))
        {
            var kind = file.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? "dll" :
                file.RelativePath.EndsWith(".pck", StringComparison.OrdinalIgnoreCase) ? "pck" : "manifest";
            result.Add(new(modId, manifest.Source.SnapshotRelativeRoot, file, kind) { SnapshotDirectory = snapshotDirectory });
        }
    }
    var approved = result
        .GroupBy(x => FullPathFromApproved(x), StringComparer.OrdinalIgnoreCase)
        .Select(group => group.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.File.RelativePath, StringComparer.Ordinal).First())
        .OrderBy(x => x.ModId, StringComparer.Ordinal)
        .ThenBy(x => x.File.RelativePath, StringComparer.Ordinal)
        .ToList();
    if (preflight?.Outcome == ModCompatibilityOutcomeV1.Repaired && !string.IsNullOrWhiteSpace(repairedCopyPath))
    {
        var candidates = approved.Where(x => x.ModId == preflight.ModId &&
            x.File.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.File.Sha256, preflight.SourceAssemblySha256, StringComparison.OrdinalIgnoreCase)).ToList();
        if (candidates.Count != 1)
        {
            errors.Add(new(ModWorkerErrorCode.UnsupportedVersion, preflight.ModId,
                "repaired-copy source digest does not identify exactly one approved assembly"));
        }
        else
        {
            var repaired = Path.GetFullPath(repairedCopyPath);
            approved = approved.Select(x => ReferenceEquals(x, candidates[0])
                ? x with { ResolvedPath = repaired, ExpectedSha256 = preflight.RepairedAssemblySha256 }
                : x).ToList();
        }
    }
    else if (!string.IsNullOrWhiteSpace(repairedCopyPath))
    {
        errors.Add(new(ModWorkerErrorCode.InvalidFormat, "<repairedCopyPath>", "a repaired-copy path requires a Repaired preflight outcome"));
    }
    return approved;
}

static void ValidateRequestedPaths(ModWorkerInput input, IReadOnlyList<ApprovedFile> approved, string snapshotDirectory, List<ModWorkerError> errors)
{
    var requested = (input.RequestedPaths ?? []).Concat([input.RequestedDllPath, input.RequestedPckPath])
        .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToArray();
    var approvedByPath = approved.ToDictionary(x => FullPath(snapshotDirectory, x), StringComparer.OrdinalIgnoreCase);
    foreach (var path in requested)
    {
        var candidate = Path.IsPathRooted(path) ? Path.GetFullPath(path) : Path.GetFullPath(Path.Combine(snapshotDirectory, path));
        if (!approvedByPath.TryGetValue(candidate, out var entry))
            errors.Add(new(ModWorkerErrorCode.PathEscape, path, "requested path is not in the approved manifest/DLL/PCK set"));
        else if (string.Equals(path, input.RequestedDllPath, StringComparison.Ordinal) && entry.Kind != "dll")
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, path, "requested DLL path does not identify an approved DLL"));
        else if (string.Equals(path, input.RequestedPckPath, StringComparison.Ordinal) && entry.Kind != "pck")
            errors.Add(new(ModWorkerErrorCode.InvalidFormat, path, "requested PCK path does not identify an approved PCK"));
    }
}

static void ValidateAccessAttempts(ModWorkerInput input, IReadOnlyList<ApprovedFile> approved, string snapshotDirectory, List<ModWorkerError> errors, ref int blocked)
{
    var approvedPaths = approved.Select(x => FullPath(snapshotDirectory, x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    foreach (var attempt in input.AccessAttempts ?? [])
    {
        blocked++;
        var path = attempt.Path?.Trim() ?? "<empty>";
        var normalized = path.Replace('\\', '/');
        var reason = IsProtectedPath(normalized) ? "formal Workshop/save/settings/game-data access is blocked" :
            (Path.IsPathRooted(path) && approvedPaths.Contains(Path.GetFullPath(path)) ? "approved path access must use the static discovery path" : "worker exposes no arbitrary filesystem view");
        errors.Add(new(ModWorkerErrorCode.AccessBlocked, path, $"{attempt.Operation ?? "read"}: {reason}"));
    }
}

static void ValidateWriteAttempts(ModWorkerInput input, List<ModWorkerError> errors, ref int blocked)
{
    foreach (var attempt in input.WriteAttempts ?? [])
    {
        blocked++;
        errors.Add(new(ModWorkerErrorCode.WriteBlocked, attempt.Path ?? "<empty>", $"{attempt.Operation ?? "write"}: Mod writes are isolated and never reported as successful"));
    }
}

static string? ReadReplayEvidence(string? replayPath, string output, string snapshotDirectory, List<ModWorkerError> errors)
{
    if (string.IsNullOrWhiteSpace(replayPath)) return null;
    var full = Path.GetFullPath(replayPath);
    if (IsProtectedPath(full) || full.StartsWith(Path.GetFullPath(snapshotDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, replayPath, "replay input cannot be a Workshop snapshot or formal game data path"));
        return null;
    }
    if (!File.Exists(full)) { errors.Add(new(ModWorkerErrorCode.MissingFile, replayPath, "replay input is missing")); return null; }
    return Sha256(full);
}

static BuildEvidence ReadBuildEvidence(string? path, string output, string snapshotDirectory, CanonicalInputProfileV1? profile, List<ModWorkerError> errors)
{
    if (string.IsNullOrWhiteSpace(path)) return new(null, null);
    var full = Path.GetFullPath(path);
    if (IsProtectedPath(full) || full.StartsWith(Path.GetFullPath(snapshotDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
    {
        errors.Add(new(ModWorkerErrorCode.PathEscape, path, "build manifest cannot come from Workshop or formal game data"));
        return new(null, null);
    }
    if (!File.Exists(full)) { errors.Add(new(ModWorkerErrorCode.MissingFile, path, "build manifest is missing")); return new(null, null); }
    try
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(full));
        var root = doc.RootElement;
        var buildId = root.TryGetProperty("buildId", out var b) ? b.GetString() : null;
        var manifest = root.TryGetProperty("manifest", out var m) ? m : root;
        var key = manifest.TryGetProperty("contentKey", out var k) ? k.GetString() : null;
        if (profile is not null)
        {
            if (!manifest.TryGetProperty("canonicalProfile", out var lineage) ||
                !string.Equals(lineage.GetProperty("profileId").GetString(), profile.ProfileId, StringComparison.Ordinal) ||
                !string.Equals(lineage.GetProperty("profileDigest").GetString(), profile.ProfileDigest, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(lineage.GetProperty("targetGameVersion").GetString(), profile.TargetGameVersion, StringComparison.Ordinal) ||
                !string.Equals(lineage.GetProperty("gameCommit").GetString(), profile.GameCommit, StringComparison.Ordinal) ||
                lineage.GetProperty("mainAssemblyHash").GetInt64() != profile.MainAssemblyHash)
            {
                errors.Add(new(ModWorkerErrorCode.EnvironmentBlocked, path ?? "<build-manifest>", "build manifest is not bound to the canonical profile"));
            }
        }
        return new(buildId, key);
    }
    catch (JsonException ex) { errors.Add(new(ModWorkerErrorCode.InvalidFormat, path, $"build manifest: {ex.Message}")); return new(null, null); }
}

static ModWorkerDiscoverySummary? Discover(string modId, DependencyResolution resolution, IReadOnlyList<ApprovedFile> approved, string targetGameVersion, List<ModWorkerError> errors, ref ModWorkerIsolationEvidence isolation)
{
    var assemblies = new List<ModWorkerAssemblyEvidence>();
    var assemblyCandidates = new List<ModWorkerAssemblyCandidateEvidence>();
    var files = new List<ModWorkerFileEvidence>();
    var pcks = new List<string>();
    var dlls = approved.Where(x => x.Kind == "dll").OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.File.RelativePath, StringComparer.Ordinal).ToList();
    var metadata = new List<AssemblyMetadataEvidence>();
    try
    {
        foreach (var entry in dlls)
        {
            var path = FullPathFromApproved(entry);
            ValidateFile(entry, path, errors);
            if (errors.Count > 0) continue;
            metadata.Add(ReadAssemblyMetadata(path, entry));
        }
        if (errors.Count > 0) return null;
        var loadPaths = SelectAssemblyCandidates(modId, metadata, targetGameVersion, assemblyCandidates, errors);
        if (errors.Count > 0) return null;
        var alc = new ApprovedLoadContext(loadPaths);
        try
        {
            foreach (var selected in metadata.Where(x => loadPaths.TryGetValue(x.Name, out var selectedPath) &&
                string.Equals(selectedPath, x.Path, StringComparison.OrdinalIgnoreCase)))
            {
                var assembly = alc.LoadFromAssemblyPath(selected.Path);
                assemblies.Add(new(selected.Entry.ModId, selected.Entry.File.RelativePath, selected.Name,
                    selected.Version, selected.ModuleVersionId));
            }
            foreach (var entry in approved.Where(x => x.Kind is "dll" or "pck" or "manifest"))
            {
                var path = FullPathFromApproved(entry);
                ValidateFile(entry, path, errors);
                if (errors.Count > 0) return null;
                var kind = entry.Kind;
                if (kind == "pck") pcks.Add(entry.SnapshotRelativeRoot + "/" + entry.File.RelativePath);
                files.Add(new(entry.ModId, entry.File.RelativePath, kind, entry.File.Length, entry.File.Sha256));
            }
        }
        finally
        {
            alc.Unload();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            isolation = isolation with { AssemblyLoadContextUnloaded = true };
        }
    }
    catch (FileNotFoundException ex) { errors.Add(new(ModWorkerErrorCode.MissingFile, ex.FileName ?? "<dll>", ex.Message)); return null; }
    catch (BadImageFormatException ex) { errors.Add(new(ModWorkerErrorCode.InvalidFormat, ex.FileName ?? "<dll>", ex.Message)); return null; }
    catch (FileLoadException ex) { errors.Add(new(ModWorkerErrorCode.RuntimeFailure, ex.FileName ?? "<dll>", ex.Message)); return null; }
    catch (Exception ex) { errors.Add(new(ModWorkerErrorCode.RuntimeFailure, "<dll>", ex.GetType().Name + ": " + ex.Message)); return null; }

    var digestInput = new
    {
        schema = "mod-worker-discovery/v1",
        targetGameVersion,
        modId,
        dependencyClosure = resolution.DependencyClosure.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        files = files.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.RelativePath, StringComparer.Ordinal),
        assemblies = assemblies.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.RelativePath, StringComparer.Ordinal),
        assemblyCandidates = assemblyCandidates.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.AssemblyName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.RelativePath, StringComparer.Ordinal),
        pcks = pcks.OrderBy(x => x, StringComparer.Ordinal),
        errors = errors.Select(x => x.StableSummary).OrderBy(x => x, StringComparer.Ordinal)
    };
    var digest = Digest(JsonSerializer.Serialize(digestInput, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return new("mod-worker-discovery/v1", targetGameVersion, modId,
        resolution.DependencyClosure.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        files.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.RelativePath, StringComparer.Ordinal).ToArray(),
        assemblies.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.RelativePath, StringComparer.Ordinal).ToArray(),
        assemblyCandidates.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.AssemblyName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.RelativePath, StringComparer.Ordinal).ToArray(),
        pcks.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        errors.Select(x => x.StableSummary).OrderBy(x => x, StringComparer.Ordinal).ToArray(), digest);
}

static void ValidateFile(ApprovedFile entry, string path, List<ModWorkerError> errors)
{
    if (!File.Exists(path)) { errors.Add(new(ModWorkerErrorCode.MissingFile, entry.File.RelativePath, "approved snapshot file is missing")); return; }
    var info = new FileInfo(path);
    if (entry.ExpectedLength is long expectedLength && info.Length != expectedLength) { errors.Add(new(ModWorkerErrorCode.RuntimeFailure, entry.File.RelativePath, $"approved file length mismatch expected={expectedLength} actual={info.Length}")); return; }
    var hash = Sha256(path);
    if (!string.Equals(hash, entry.ExpectedSha256 ?? entry.File.Sha256, StringComparison.OrdinalIgnoreCase)) errors.Add(new(ModWorkerErrorCode.RuntimeFailure, entry.File.RelativePath, "approved file SHA-256 mismatch"));
}

static void WriteOutputs(string output, string runId, DateTimeOffset started, ModWorkerInput input, string inputPath, CanonicalInputProfileV1? profile, ModRuntimeCompatibilityEvidenceV1? runtimeEvidence, ModCatalog? catalog, DependencyResolution? resolution, ModCompatibilityPreflightV1? preflight, ModWorkerDiscoverySummary? discovery, ModWorkerIsolationEvidence isolation, IReadOnlyList<ModWorkerError> errors, string inputDigest, string? replaySha, BuildEvidence? build, List<string> logs)
{
    var finished = DateTimeOffset.UtcNow;
    var status = errors.Count == 0 ? "succeeded" : errors.Any(e => e.Code is ModWorkerErrorCode.AccessBlocked or ModWorkerErrorCode.WriteBlocked or ModWorkerErrorCode.EnvironmentBlocked) ? "blocked" : "failed";
    var exit = status == "succeeded" ? 0 : status == "blocked" ? 2 : 1;
    var outcome = status == "succeeded" ? "PASS" : errors.Any(e => e.Code == ModWorkerErrorCode.EnvironmentBlocked) ? "EnvironmentBlocked" : "RuntimeFailure";
    var stableErrorCode = errors.OrderBy(e => e.Code).ThenBy(e => e.Path, StringComparer.Ordinal).Select(e => e.StableCode).FirstOrDefault();
    var lineage = profile is null ? null : new ModWorkerProfileLineageV1(
        profile.ProfileId,
        profile.ProfileDigest,
        profile.TargetGameVersion,
        profile.GameCommit,
        profile.MainAssemblyHash,
        profile.SnapshotId,
        profile.SnapshotContentSha256,
        profile.SnapshotManifestSha256,
        profile.DependencyClosure,
        profile.Producers.Worker,
        profile.Producers.Adapter,
        profile.Producers.Collector);
    var includeBuildManifest = !string.IsNullOrWhiteSpace(input.BuildManifestPath) && File.Exists(input.BuildManifestPath);
    var outputs = !includeBuildManifest
        ? new[] { "run-manifest.json", "worker.log", "input-summary.json" }
        : new[] { "build-manifest.json", "run-manifest.json", "worker.log", "input-summary.json" };
    var failureEvidence = errors.Count == 0 ? null : new ModWorkerFailureEvidenceV1(
        outcome,
        stableErrorCode ?? "MOD-W999",
        inputDigest,
        inputPath,
        "run-manifest.json",
        "input-summary.json");
    var preflightLineage = profile is null || preflight is null ? null : new ModWorkerPreflightLineageV1(
        ModWorkerPreflightLineageV1.SchemaName,
        preflight.Outcome.ToString(),
        ModCompatibilityClassifierV1.Classify(preflight, profile).StableCode,
        preflight.ReportDigest,
        profile.ProfileId,
        profile.ProfileDigest,
        preflight.ModId,
        preflight.SourceAssemblySha256,
        preflight.RepairedAssemblySha256,
        input.RepairedCopyPath,
        preflight.OriginalBytesPreserved);
    var resolutionLineage = profile is null || resolution is null ? null : new ModWorkerResolutionLineageV1(
        ModWorkerResolutionLineageV1.SchemaName,
        profile.ProfileId,
        profile.ProfileDigest,
        input.ModId ?? "<missing>",
        resolution.DependencyClosure.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
        resolution.LoadOrder.ToArray(),
        resolution.SelectedVariants.OrderBy(x => x.ModId, StringComparer.Ordinal).ThenBy(x => x.RelativeDirectory, StringComparer.Ordinal).Select(x => $"{x.ModId}:{x.TargetGameVersion}:{x.RelativeDirectory}:{x.SelectionMode}:{x.SourceVariantTargetGameVersion}:{x.EvidenceId}").ToArray(),
        Digest(JsonSerializer.Serialize(new { resolution.DependencyClosure, resolution.LoadOrder, resolution.SelectedVariants }, ModWorkerJson.Options)));
    var collectorLineage = profile is null ? null : new ModWorkerCollectorLineageV1(
        ModWorkerCollectorLineageV1.SchemaName,
        profile.ProfileId,
        profile.ProfileDigest,
        profile.Producers.Worker,
        profile.Producers.Adapter,
        profile.Producers.Collector,
        discovery?.Schema ?? "mod-worker-discovery/v1",
        discovery?.Digest,
        inputDigest);
    var manifest = new ModWorkerRunManifest(WorkerSchema, runId, Environment.ProcessId, started.ToString("O"), finished.ToString("O"), status, exit,
        profile?.TargetGameVersion ?? input.TargetGameVersion ?? ModCatalogConstants.TargetGameVersion, input.Seed,
        catalog?.SnapshotId ?? profile?.SnapshotId ?? Path.GetFileName(input.SnapshotDirectory ?? ""), catalog?.SnapshotContentSha256 ?? profile?.SnapshotContentSha256 ?? "", input.ModId ?? "<missing>",
        build?.BuildId, build?.ContentKey, input.ReplayPath, replaySha, inputDigest, discovery,
        isolation with { ModRegistrationCount = 0, HarmonyPatchCount = 0, TemporaryFileCount = 0 },
        errors.OrderBy(e => e.Code).ThenBy(e => e.Path, StringComparer.Ordinal).ThenBy(e => e.Message, StringComparer.Ordinal).ToArray(),
        outputs)
    {
        ProfileId = profile?.ProfileId ?? input.ProfileId,
        ProfileDigest = profile?.ProfileDigest ?? input.ProfileDigest,
        SnapshotManifestSha256 = profile?.SnapshotManifestSha256 ?? input.SnapshotManifestSha256 ?? catalog?.SnapshotManifestSha256,
        DependencyClosure = resolution?.DependencyClosure ?? input.DependencyClosure ?? [],
        WorkerIdentity = profile?.Producers.Worker ?? input.WorkerIdentity ?? WorkerSchema,
        AdapterIdentity = profile?.Producers.Adapter ?? input.AdapterIdentity ?? "native-run/v1",
        CollectorIdentity = profile?.Producers.Collector ?? input.CollectorIdentity ?? "mod-worker-discovery/v1",
        Outcome = outcome,
        StableErrorCode = stableErrorCode,
        ProfileLineage = lineage,
        InputPath = inputPath,
        FailureEvidence = failureEvidence,
        PreflightLineage = preflightLineage,
        ResolutionLineage = resolutionLineage,
        CollectorLineage = collectorLineage,
        RuntimeCompatibilityEvidencePath = input.RuntimeCompatibilityEvidencePath,
        RuntimeCompatibilityEvidenceId = runtimeEvidence?.ObservationId
    };
    if (!string.IsNullOrWhiteSpace(input.BuildManifestPath) && File.Exists(input.BuildManifestPath))
        File.Copy(input.BuildManifestPath, Path.Combine(output, "build-manifest.json"), overwrite: false);
    WriteJson(Path.Combine(output, "run-manifest.json"), manifest);
    var inputSummary = new
    {
        schema = "mod-worker-input/v1",
        inputDigest,
        inputPath,
        snapshotId = catalog?.SnapshotId,
        snapshotContentSha256 = catalog?.SnapshotContentSha256,
        snapshotManifestSha256 = profile?.SnapshotManifestSha256 ?? input.SnapshotManifestSha256 ?? catalog?.SnapshotManifestSha256,
        profileId = profile?.ProfileId ?? input.ProfileId,
        profileDigest = profile?.ProfileDigest ?? input.ProfileDigest,
        dependencyClosure = resolution?.DependencyClosure ?? input.DependencyClosure,
        workerIdentity = profile?.Producers.Worker ?? input.WorkerIdentity ?? WorkerSchema,
        adapterIdentity = profile?.Producers.Adapter ?? input.AdapterIdentity ?? "native-run/v1",
        collectorIdentity = profile?.Producers.Collector ?? input.CollectorIdentity ?? "mod-worker-discovery/v1",
        runtimeCompatibilityEvidencePath = input.RuntimeCompatibilityEvidencePath,
        runtimeCompatibilityEvidenceId = runtimeEvidence?.ObservationId,
        profileLineage = lineage,
        modId = input.ModId,
        targetGameVersion = profile?.TargetGameVersion ?? input.TargetGameVersion ?? ModCatalogConstants.TargetGameVersion,
        seed = input.Seed,
        requestedPathCount = (input.RequestedPaths ?? []).Count + (input.RequestedDllPath is null ? 0 : 1) + (input.RequestedPckPath is null ? 0 : 1),
        accessAttemptCount = (input.AccessAttempts ?? []).Count,
        writeAttemptCount = (input.WriteAttempts ?? []).Count,
        buildId = build?.BuildId,
        buildContentKey = build?.ContentKey,
        replaySha256 = replaySha,
        preflightLineage,
        resolutionLineage,
        collectorLineage
    };
    WriteJson(Path.Combine(output, "input-summary.json"), inputSummary);
    logs.Add($"worker-end status={status} exit={exit} blockedAccess={isolation.BlockedAccessAttempts} blockedWrites={isolation.BlockedWriteAttempts}");
    File.WriteAllLines(Path.Combine(output, "worker.log"), logs, new UTF8Encoding(false));
}

static string FullPath(string snapshotDirectory, ApprovedFile entry) => entry.ResolvedPath is not null
    ? Path.GetFullPath(entry.ResolvedPath)
    : Path.GetFullPath(Path.Combine(snapshotDirectory, entry.SnapshotRelativeRoot, entry.File.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
static string FullPathFromApproved(ApprovedFile entry) => FullPath(entry.SnapshotDirectory, entry);
static string Sha256(string path)
{
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024,
        FileOptions.SequentialScan | FileOptions.Asynchronous);
    using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    var buffer = new byte[1024 * 1024];
    int read;
    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        hasher.AppendData(buffer, 0, read);
    return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
}

static AssemblyMetadataEvidence ReadAssemblyMetadata(string path, ApprovedFile entry)
{
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024,
        FileOptions.SequentialScan | FileOptions.Asynchronous);
    using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
    if (!pe.HasMetadata) throw new BadImageFormatException($"approved DLL has no CLI metadata: {entry.File.RelativePath}");
    var reader = pe.GetMetadataReader();
    var definition = reader.GetAssemblyDefinition();
    var module = reader.GetModuleDefinition();
    var assemblyName = reader.GetString(definition.Name);
    var version = definition.Version.ToString();
    var mvid = reader.GetGuid(module.Mvid).ToString("D");
    var declaredGameVersion = ExtractDeclaredGameVersion(entry.File.RelativePath);
    return new(entry, path, assemblyName, version, mvid, declaredGameVersion);
}

static Dictionary<string, string> SelectAssemblyCandidates(string modId, IReadOnlyList<AssemblyMetadataEvidence> metadata, string targetGameVersion,
    List<ModWorkerAssemblyCandidateEvidence> evidence, List<ModWorkerError> errors)
{
    var loadPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var group in metadata.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
    {
        var candidates = group.OrderBy(x => x.Entry.File.RelativePath, StringComparer.Ordinal).ToList();
        var exact = candidates.Where(x => string.Equals(x.DeclaredGameVersion, targetGameVersion, StringComparison.Ordinal)).ToList();
        var unversioned = candidates.Where(x => x.DeclaredGameVersion is null).ToList();
        AssemblyMetadataEvidence? selected = exact.Count == 1 ? exact[0] : exact.Count == 0 && unversioned.Count == 1 ? unversioned[0] : null;

        if (selected is null)
        {
            var reason = exact.Count > 1
                ? $"multiple candidates declare target game {targetGameVersion}"
                : exact.Count == 0 && unversioned.Count > 1
                    ? "multiple candidates have no declared game version"
                : "no unique candidate matches target game version";
            foreach (var candidate in candidates)
                evidence.Add(ToCandidateEvidence(modId, candidate, "rejected", reason));
            errors.Add(new(ModWorkerErrorCode.UnsupportedVersion, candidates[0].Entry.File.RelativePath,
                $"assembly identity '{group.Key}' cannot be selected for target game {targetGameVersion}: {reason}"));
            continue;
        }

        loadPaths[group.Key] = selected.Path;
        evidence.Add(ToCandidateEvidence(modId, selected, "selected",
            selected.DeclaredGameVersion is null
                ? $"unique unversioned candidate selected for target game {targetGameVersion}"
                : $"explicit target game {targetGameVersion} candidate selected"));
        foreach (var candidate in candidates.Where(x => !ReferenceEquals(x, selected)))
        {
            var reason = candidate.DeclaredGameVersion is null
                ? $"rejected because candidate for target game {targetGameVersion} was selected"
                : $"declared game version {candidate.DeclaredGameVersion} does not match target game {targetGameVersion}";
            evidence.Add(ToCandidateEvidence(modId, candidate, "rejected", reason));
        }
    }
    return loadPaths;
}

static ModWorkerAssemblyCandidateEvidence ToCandidateEvidence(string modId, AssemblyMetadataEvidence candidate,
    string selection, string reason) => new(modId, candidate.Entry.File.RelativePath, candidate.Name,
    candidate.Version, candidate.ModuleVersionId, candidate.DeclaredGameVersion, selection, reason);

static string? ExtractDeclaredGameVersion(string relativePath)
{
    var name = Path.GetFileNameWithoutExtension(relativePath);
    var marker = "-0.";
    var index = name.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
    if (index < 0) return null;
    var candidate = name[(index + 1)..];
    var parts = candidate.Split(new[] { '-', '_', '.' }, StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length != 3 || parts[0] != "0" || !int.TryParse(parts[1], out _) || !int.TryParse(parts[2], out _)) return null;
    return string.Join('.', parts);
}
static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
static bool IsProtectedPath(string path)
{
    var p = path.Replace('\\', '/');
    return p.Contains("/steamapps/workshop/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/steamapps/common/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/userdata/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/saves/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/save/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/settings/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/config/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/appdata/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/localappdata/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/savedata/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/gamedata/", StringComparison.OrdinalIgnoreCase) ||
        p.Contains("/game-data/", StringComparison.OrdinalIgnoreCase);
}
static ModWorkerErrorCode MapDiagnostic(ModCatalogErrorCode code) => code switch
{
    ModCatalogErrorCode.MissingFile => ModWorkerErrorCode.MissingFile,
    ModCatalogErrorCode.UnsupportedVersion => ModWorkerErrorCode.UnsupportedVersion,
    ModCatalogErrorCode.DependencyMissing => ModWorkerErrorCode.DependencyMissing,
    ModCatalogErrorCode.PathEscape => ModWorkerErrorCode.PathEscape,
    ModCatalogErrorCode.InvalidFormat => ModWorkerErrorCode.InvalidFormat,
    _ => ModWorkerErrorCode.RuntimeFailure
};
static void WriteJson(string path, object value) => File.WriteAllText(path, JsonSerializer.Serialize(value, ModWorkerJson.Options), new UTF8Encoding(false));

sealed record SnapshotPaths(string Directory, string Manifest);
sealed record ApprovedFile(string ModId, string SnapshotRelativeRoot, ModFileSummary File, string Kind)
{
    public string SnapshotDirectory { get; init; } = "";
    public string? ResolvedPath { get; init; }
    public string? ExpectedSha256 { get; init; }
    public long? ExpectedLength { get; init; }
}
sealed record AssemblyMetadataEvidence(
    ApprovedFile Entry,
    string Path,
    string Name,
    string? Version,
    string ModuleVersionId,
    string? DeclaredGameVersion);
sealed record BuildEvidence(string? BuildId, string? ContentKey);
sealed class WorkerFailure : Exception
{
    public ModWorkerErrorCode Code { get; }
    public string Path { get; }
    public WorkerFailure(ModWorkerErrorCode code, string path, string message) : base(message)
    {
        Code = code;
        Path = path;
    }
}

sealed class ApprovedLoadContext(IReadOnlyDictionary<string, string> paths) : AssemblyLoadContext("simulatorlab-mod-worker", isCollectible: true)
{
    protected override Assembly? Load(AssemblyName assemblyName) =>
        assemblyName.Name is not null && paths.TryGetValue(assemblyName.Name, out var path) ? LoadFromAssemblyPath(path) : null;
}

static class CommandLine
{
    public static Options Parse(string[] args)
    {
        string? input = null, output = null, seed = null, replay = null, build = null, profile = null, runtimeEvidence = null;
        var help = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help": case "-h": help = true; break;
                case "--input": input = Next(args, ref i); break;
                case "--output": output = Next(args, ref i); break;
                case "--seed": seed = Next(args, ref i); break;
                case "--replay": replay = Next(args, ref i); break;
                case "--build-manifest": build = Next(args, ref i); break;
                case "--profile": profile = Next(args, ref i); break;
                case "--runtime-evidence": runtimeEvidence = Next(args, ref i); break;
                default: throw new WorkerFailure(ModWorkerErrorCode.InvalidFormat, "<command-line>", $"unknown argument '{args[i]}'");
            }
        }
        return new(input, output, seed, replay, build, profile, runtimeEvidence, help);
    }
    private static string Next(string[] args, ref int index) => index + 1 < args.Length ? args[++index] : throw new WorkerFailure(ModWorkerErrorCode.InvalidFormat, "<command-line>", $"missing value for '{args[index]}'");
}
sealed record Options(string? Input, string? Output, string? Seed, string? ReplayPath, string? BuildManifestPath, string? CanonicalProfilePath, string? RuntimeCompatibilityEvidencePath, bool Help);
