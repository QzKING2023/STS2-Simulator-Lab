using System.Text.Json;
using SimulatorLab.Core;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Core-only checks for the Mod-worker diagnostic adapter. The fixtures are
/// protocol records and never load a Mod assembly or the worker executable.
/// </summary>
public static class ModWorkerDiagnosticBundleChecks
{
    public static void Run(Action<string, bool> check)
    {
        var successful = CreateManifest(
            status: "succeeded",
            exitCode: 0,
            outcome: "PASS",
            errors: [],
            preflightOutcome: "Ready");
        var success = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = successful,
            EvidenceReferences =
            [
                new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json"),
                new(CommunityDiagnosticEvidenceKindV1.Manifest, "C:\\Users\\author\\private.json"),
            ],
            RawArtifactReferences = ["mod.dll", "source.cs", "save.sav", "notes.txt"],
            SourceRunDirectory = "C:\\Users\\author\\.build\\runs\\mod-worker-success",
        });

        check("mod-worker success maps to pass", success.Validate().Count == 0
            && success.Classification == CommunityDiagnosticClassificationV1.Pass
            && success.StopReason == CommunityDiagnosticStopReasonV1.Completed
            && success.NativeTerminal == CommunityDiagnosticTerminalV1.None);
        check("mod-worker success preserves identity and lineage", success.Mod.ModId == "FixtureMod"
            && success.Mod.DependencyClosure.SequenceEqual(["BaseLib", "FixtureLib"])
            && success.Profile.ProfileId == "worker-fixture-profile"
            && success.Lineage.Worker == "mod-worker-run/v1"
            && success.Lineage.Adapter == "mod-worker-adapter/v1"
            && success.Lineage.Collector == "mod-worker-collector/v1"
            && success.Reproduction.Seed == "WORKER-01"
            && success.Mod.ModVersion == "1.2.3"
            && success.Reproduction.Scenario == "producer-discovery"
            && success.Reproduction.Configuration == "offline;single-player");
        check("mod-worker success retains discovery and isolation summaries", success.Trace.Any(x => x.Kind == "discovery")
            && success.Trace.Any(x => x.Kind == "boundary" && x.Boundary == "mod-worker-isolation")
            && success.EvidenceReferences.Any(x => x.Reference == "run-manifest.json#discovery")
            && success.EvidenceReferences.Any(x => x.Reference == "run-manifest.json#isolation"));
        check("mod-worker projection redacts private artifacts", !success.ToJson().Contains("Users", StringComparison.OrdinalIgnoreCase)
            && !success.ToJson().Contains("mod.dll", StringComparison.OrdinalIgnoreCase)
            && !success.ToJson().Contains("source.cs", StringComparison.OrdinalIgnoreCase)
            && success.ExcludedContent.AbsolutePaths > 0
            && success.ExcludedContent.BinaryOrResourceArtifacts > 0);

        var unsupported = CreateManifest(
            status: "failed",
            exitCode: 1,
            outcome: "RuntimeFailure",
            errors: [new(ModWorkerErrorCode.UnsupportedVersion, "Mod.dll", "target version is unsupported")],
            preflightOutcome: "Unsupported") with
        {
            StableErrorCode = null,
        };
        var unsupportedBundle = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = unsupported,
            Scenario = "fixture-unsupported",
        });
        check("mod-worker unsupported preflight remains unsupported", unsupportedBundle.Validate().Count == 0
            && unsupportedBundle.Classification == CommunityDiagnosticClassificationV1.Unsupported
            && unsupportedBundle.StopReason == CommunityDiagnosticStopReasonV1.Unsupported
            && unsupportedBundle.StableErrorCode == unsupported.PreflightLineage!.StableCode);

        var runtimeFailure = CreateManifest(
            status: "failed",
            exitCode: 1,
            outcome: "RuntimeFailure",
            errors: [new(ModWorkerErrorCode.RuntimeFailure, "<worker>", "worker crashed")],
            preflightOutcome: "Ready");
        var runtimeFailureBundle = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = runtimeFailure,
            Scenario = "fixture-runtime-failure",
        });
        check("mod-worker runtime failure remains distinct", runtimeFailureBundle.Validate().Count == 0
            && runtimeFailureBundle.Classification == CommunityDiagnosticClassificationV1.RuntimeFailure
            && runtimeFailureBundle.StopReason == CommunityDiagnosticStopReasonV1.RuntimeFailure
            && runtimeFailureBundle.StableErrorCode == "MOD-W008"
            && runtimeFailureBundle.Trace.Any(x => x.Code == "MOD-W008"));

        var blocked = CreateManifest(
            status: "blocked",
            exitCode: 2,
            outcome: "RuntimeFailure",
            errors: [new(ModWorkerErrorCode.WriteBlocked, "C:\\Users\\author\\save", "write blocked")],
            preflightOutcome: null) with
        {
            Isolation = CreateIsolation(blockedAccessAttempts: 0, blockedWriteAttempts: 1),
        };
        var blockedBundle = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = blocked,
            Scenario = "fixture-isolation-block",
        });
        check("mod-worker isolation block maps to environment blocked", blockedBundle.Validate().Count == 0
            && blockedBundle.Classification == CommunityDiagnosticClassificationV1.EnvironmentBlocked
            && blockedBundle.StopReason == CommunityDiagnosticStopReasonV1.EnvironmentBlocked
            && blockedBundle.StableErrorCode == "MOD-W007"
            && blockedBundle.Trace.Any(x => x.Code == "MOD-W007"));

        var reordered = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = successful,
            Scenario = "fixture-discovery",
            EvidenceReferences = [new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json")],
        });
        var reorderedAgain = ModWorkerDiagnosticBundleAdapter.Project(new ModWorkerDiagnosticInputV1
        {
            Manifest = successful,
            Scenario = "fixture-discovery",
            EvidenceReferences = [new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json")],
        });
        check("mod-worker projection is deterministic", reordered.ToJson(indented: false) == reorderedAgain.ToJson(indented: false)
            && success.ToHumanReadable().Contains("producer-discovery", StringComparison.Ordinal));

        var fixtureDirectory = Path.Combine(Path.GetTempPath(), "simulatorlab-mod-worker-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixtureDirectory);
        try
        {
            File.WriteAllText(Path.Combine(fixtureDirectory, "run-manifest.json"), JsonSerializer.Serialize(successful, ModWorkerJson.Options));
            File.WriteAllText(Path.Combine(fixtureDirectory, "worker.log"), "C:\\Users\\author\\private log");
            File.WriteAllText(Path.Combine(fixtureDirectory, "mod.dll"), "binary fixture");
            var exported = ModWorkerDiagnosticBundleAdapter.ExportDirectory(fixtureDirectory);
            check("mod-worker directory export reads the producer manifest", exported.Validate().Count == 0
                && exported.Classification == CommunityDiagnosticClassificationV1.Pass
                && exported.EvidenceReferences.Any(x => x.Reference == "run-manifest.json")
                && exported.ExcludedContent.BinaryOrResourceArtifacts > 0
                && !exported.ToJson().Contains("private", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(fixtureDirectory)) Directory.Delete(fixtureDirectory, recursive: true);
        }
    }

    private static ModWorkerRunManifest CreateManifest(
        string status,
        int exitCode,
        string outcome,
        IReadOnlyList<ModWorkerError> errors,
        string? preflightOutcome)
    {
        var discovery = new ModWorkerDiscoverySummary(
            "mod-worker-discovery/v1",
            "0.113.1",
            "FixtureMod",
            ["BaseLib", "FixtureLib"],
            [new("FixtureMod", "bin/Fixture.dll", "binary", 12, "file-digest")],
            [new("FixtureMod", "bin/Fixture.dll", "Fixture", "1.0.0", "mvid")],
            [],
            ["resources/Fixture.pck"],
            [],
            "discovery-digest");
        var manifest = new ModWorkerRunManifest(
            "mod-worker-run/v1",
            "worker-fixture-run",
            42,
            "2026-11-21T00:00:00Z",
            "2026-11-21T00:01:00Z",
            status,
            exitCode,
            "0.113.1",
            "WORKER-01",
            "worker-fixture-snapshot",
            "snapshot-content",
            "FixtureMod",
            null,
            null,
            null,
            null,
            "input-digest",
            discovery,
            CreateIsolation(),
            errors,
            ["run-manifest.json", "worker.log", "input-summary.json"])
        {
            ProfileId = "worker-fixture-profile",
            ProfileDigest = "profile-digest",
            SnapshotManifestSha256 = "snapshot-manifest",
            DependencyClosure = ["BaseLib", "FixtureLib"],
            WorkerIdentity = "mod-worker-run/v1",
            AdapterIdentity = "mod-worker-adapter/v1",
            CollectorIdentity = "mod-worker-collector/v1",
            ModVersion = "1.2.3",
            Scenario = "producer-discovery",
            Configuration = "offline;single-player",
            Outcome = outcome,
            StableErrorCode = errors.Count == 0 ? null : errors[0].StableCode,
            ProfileLineage = new ModWorkerProfileLineageV1(
                "worker-fixture-profile",
                "profile-digest",
                "0.113.1",
                "fixture-commit",
                0,
                "worker-fixture-snapshot",
                "snapshot-content",
                "snapshot-manifest",
                ["BaseLib", "FixtureLib"],
                "mod-worker-run/v1",
                "mod-worker-adapter/v1",
                "mod-worker-collector/v1"),
            PreflightLineage = preflightOutcome is null ? null : new ModWorkerPreflightLineageV1(
                ModWorkerPreflightLineageV1.SchemaName,
                preflightOutcome,
                preflightOutcome == "Unsupported" ? "PREFLIGHT-UNSUPPORTED-001" : "PREFLIGHT-READY-001",
                "preflight-digest",
                "worker-fixture-profile",
                "profile-digest",
                "FixtureMod",
                "source-assembly",
                null,
                null,
                true),
            ResolutionLineage = new ModWorkerResolutionLineageV1(
                ModWorkerResolutionLineageV1.SchemaName,
                "worker-fixture-profile",
                "profile-digest",
                "FixtureMod",
                ["BaseLib", "FixtureLib"],
                ["BaseLib", "FixtureLib", "FixtureMod"],
                ["BaseLib:0.113.1:compat:exact-directory::"],
                "resolution-digest"),
            CollectorLineage = new ModWorkerCollectorLineageV1(
                ModWorkerCollectorLineageV1.SchemaName,
                "worker-fixture-profile",
                "profile-digest",
                "mod-worker-run/v1",
                "mod-worker-adapter/v1",
                "mod-worker-collector/v1",
                "mod-worker-discovery/v1",
                "discovery-digest",
                "input-digest"),
            InputPath = "C:\\Users\\author\\input.json",
        };
        return manifest;
    }

    private static ModWorkerIsolationEvidence CreateIsolation(int blockedAccessAttempts = 0, int blockedWriteAttempts = 0) => new(
        WorkerProcess: true,
        CoreLoadedModAssembly: false,
        WorkshopEnumerationAllowed: false,
        FormalSaveAccessAllowed: false,
        FormalSettingsAccessAllowed: false,
        FormalGameDataAccessAllowed: false,
        BlockedAccessAttempts: blockedAccessAttempts,
        BlockedWriteAttempts: blockedWriteAttempts,
        ModRegistrationCount: 0,
        HarmonyPatchCount: 0,
        TemporaryFileCount: 0,
        AssemblyLoadContextUnloaded: true);
}
