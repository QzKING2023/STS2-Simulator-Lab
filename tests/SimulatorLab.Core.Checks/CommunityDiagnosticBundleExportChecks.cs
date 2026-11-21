using System.Text.Json;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

public static class CommunityDiagnosticBundleExportChecks
{
    public static void Run(Action<string, bool> check)
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var nativeInput = Path.Combine(repoRoot, "tests", "SimulatorLab.Core.Checks", "Fixtures", "native-run");
        var tempRoot = Path.Combine(Path.GetTempPath(), "simulatorlab-community-export-" + Guid.NewGuid().ToString("N"));
        var buildRoot = Path.Combine(tempRoot, ".build");
        var workerInput = Path.Combine(tempRoot, "worker-run");
        Directory.CreateDirectory(buildRoot);
        Directory.CreateDirectory(workerInput);
        try
        {
            var nativeOutput = CommunityDiagnosticBundleExportService.Export(new(
                CommunityDiagnosticSourceKindV1.NativeRun,
                nativeInput,
                Path.Combine(buildRoot, "native"),
                buildRoot));
            check("unified exporter writes native bundle and summary",
                File.Exists(nativeOutput.BundlePath)
                && File.Exists(nativeOutput.SummaryPath)
                && nativeOutput.Bundle.Classification == CommunityDiagnosticClassificationV1.Pass
                && File.ReadAllText(nativeOutput.SummaryPath).Contains("Profile:", StringComparison.Ordinal)
                && File.ReadAllText(nativeOutput.SummaryPath).Contains("Excluded content:", StringComparison.Ordinal));

            var inspected = CommunityDiagnosticBundleExportService.Inspect(nativeOutput.BundlePath);
            check("inspection returns the projected native bundle",
                inspected.ToJson(indented: false) == nativeOutput.Bundle.ToJson(indented: false));

            var workerManifest = CreateWorkerManifest();
            File.WriteAllText(Path.Combine(workerInput, "run-manifest.json"), JsonSerializer.Serialize(workerManifest, ModWorkerJson.Options));
            File.WriteAllText(Path.Combine(workerInput, "mod.dll"), "private binary");
            var workerOutput = CommunityDiagnosticBundleExportService.Export(new(
                CommunityDiagnosticSourceKindV1.ModWorker,
                workerInput,
                Path.Combine(buildRoot, "worker"),
                buildRoot));
            check("unified exporter writes Mod-worker failure bundle",
                workerOutput.Bundle.Classification == CommunityDiagnosticClassificationV1.RuntimeFailure
                && workerOutput.Bundle.StableErrorCode == "MOD-W008"
                && workerOutput.Bundle.ExcludedContent.BinaryOrResourceArtifacts > 0
                && File.ReadAllText(workerOutput.BundlePath).Contains("RuntimeFailure", StringComparison.Ordinal));

            var repeated = CommunityDiagnosticBundleExportService.Export(new(
                CommunityDiagnosticSourceKindV1.ModWorker,
                workerInput,
                Path.Combine(buildRoot, "worker"),
                buildRoot));
            check("existing controlled output can be refreshed",
                repeated.Bundle.ToJson(indented: false) == workerOutput.Bundle.ToJson(indented: false));

            var escaped = false;
            try
            {
                CommunityDiagnosticBundleExportService.Export(new(
                    CommunityDiagnosticSourceKindV1.NativeRun,
                    nativeInput,
                    Path.Combine(buildRoot, "..", "outside"),
                    buildRoot));
            }
            catch (IOException)
            {
                escaped = true;
            }
            check("export rejects output outside the permitted build root", escaped);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static ModWorkerRunManifest CreateWorkerManifest()
    {
        var discovery = new ModWorkerDiscoverySummary(
            "mod-worker-discovery/v1",
            "fixture-target",
            "FixtureMod",
            ["BaseLib"],
            [],
            [],
            [],
            [],
            [],
            "discovery-digest");
        return new ModWorkerRunManifest(
            "mod-worker-run/v1",
            "worker-fixture",
            42,
            "2026-11-21T00:00:00Z",
            "2026-11-21T00:01:00Z",
            "failed",
            1,
            "fixture-target",
            "WORKER-01",
            "fixture-snapshot",
            "snapshot-content",
            "FixtureMod",
            null,
            null,
            null,
            null,
            "input-digest",
            discovery,
            new ModWorkerIsolationEvidence(true, false, false, false, false, false, 0, 0, 0, 0, 0, true),
            [new ModWorkerError(ModWorkerErrorCode.RuntimeFailure, "<worker>", "worker failed")],
            ["run-manifest.json", "mod.dll"])
        {
            ProfileId = "worker-fixture-profile",
            ProfileDigest = "profile-digest",
            SnapshotManifestSha256 = "snapshot-manifest",
            DependencyClosure = ["BaseLib"],
            WorkerIdentity = "mod-worker-run/v1",
            AdapterIdentity = "mod-worker-adapter/v1",
            CollectorIdentity = "mod-worker-collector/v1",
            Outcome = "RuntimeFailure",
            StableErrorCode = "MOD-W008",
            ModVersion = "1.0.0",
            Scenario = "fixture-worker",
            Configuration = "offline;single-player",
            ProfileLineage = new ModWorkerProfileLineageV1(
                "worker-fixture-profile", "profile-digest", "fixture-target", "fixture-commit", 0,
                "fixture-snapshot", "snapshot-content", "snapshot-manifest", ["BaseLib"],
                "mod-worker-run/v1", "mod-worker-adapter/v1", "mod-worker-collector/v1"),
        };
    }
}
