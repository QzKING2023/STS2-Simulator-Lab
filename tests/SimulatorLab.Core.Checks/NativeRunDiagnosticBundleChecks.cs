using System.Text.Json;
using SimulatorLab.Core;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Core-only checks for the native-run diagnostic adapter. The fixtures model
/// the existing manifest/process/result/trace records without loading a game
/// or Mod assembly.
/// </summary>
public static class NativeRunDiagnosticBundleChecks
{
    public static void Run(Action<string, bool> check)
    {
        var input = new CanonicalRunInputV1
        {
            ProfileId = "native-fixture-profile",
            ProfileDigest = "profile-digest",
            TargetGameVersion = "fixture-target",
            GameCommit = "fixture-commit",
            MainAssemblyHash = 0,
            SnapshotId = "native-fixture-snapshot",
            SnapshotContentSha256 = "snapshot-content",
            SnapshotManifestSha256 = "snapshot-manifest",
            ModId = "FixtureMod",
            ModVersion = "1.2.3",
            DependencyClosure = ["BaseLib", "FixtureLib"],
            Seed = "NATIVE-01",
            WorkerIdentity = "SimulatorLab.NativeRun",
            Configuration = "offline;native-run",
            Adapter = "native-run/v1",
            Collector = "native-collector/v1",
            ProducerLineage = new CanonicalInputProducerLineageV1
            {
                GameInput = "game-input/v1",
                Snapshot = "snapshot/v1",
                Worker = "native-worker/v1",
                Adapter = "native-run/v1",
                Collector = "native-collector/v1",
            },
        };

        var completed = new RunManifestV1
        {
            RunId = "native-completed",
            EvidenceKind = RunEvidenceKindV1.Primary,
            StartedUtc = DateTimeOffset.Parse("2026-11-21T00:00:00Z"),
            FinishedUtc = DateTimeOffset.Parse("2026-11-21T00:01:00Z"),
            ProcessId = 17,
            CanonicalInput = input,
            ProfileLineage = RunEvidenceLineageV1.From(input),
            Terminal = NativeRunTerminal.RunVictory,
            Stop = NativeRunStop.Completed,
            LastBoundary = "run-win-completed",
            CompleteStateEvidence = true,
            CompleteRngEvidence = true,
            CompleteTraceEvidence = true,
        };
        var completedBundle = NativeRunDiagnosticBundleAdapter.Project(new NativeRunDiagnosticInputV1
        {
            Manifest = completed,
            Result = new NativeRunResultV1
            {
                Terminal = NativeRunTerminal.RunVictory,
                Stop = NativeRunStop.Completed,
                DataComplete = true,
                LastBoundary = "run-win-completed",
                Dispatched = 1,
                Confirmed = 1,
            },
            Process = new NativeRunProcessRecordV1 { Scenario = "fixture-victory", RunKind = "Primary", ReportPresent = true, ExitConsistent = true },
            CollectorSchema = "native-trace/v1",
            EvidenceReferences =
            [
                new(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json"),
                new(CommunityDiagnosticEvidenceKindV1.Result, "result.json"),
                new(CommunityDiagnosticEvidenceKindV1.Trace, "trace.jsonl#run-win-completed"),
                new(CommunityDiagnosticEvidenceKindV1.Trace, "C:\\Users\\author\\private.log"),
            ],
            Trace = [new(0, "victory", "run-win-completed", null, "native run victory")],
            SourceRunDirectory = "C:\\Users\\author\\.build\\runs\\native-completed",
            RawArtifactReferences = ["mod.dll", "save.sav", "notes.txt"],
        });

        check("native completed run maps to pass and victory", completedBundle.Validate().Count == 0
            && completedBundle.Classification == CommunityDiagnosticClassificationV1.Pass
            && completedBundle.StopReason == CommunityDiagnosticStopReasonV1.Completed
            && completedBundle.NativeTerminal == CommunityDiagnosticTerminalV1.RunVictory);
        check("native adapter preserves profile lineage and reproduction", completedBundle.Profile.ProfileId == input.ProfileId
            && completedBundle.Lineage.Collector == input.ProducerLineage!.Collector
            && completedBundle.Lineage.CollectorSchema == "native-trace/v1"
            && completedBundle.Mod.DependencyClosure.SequenceEqual(input.DependencyClosure)
            && completedBundle.Reproduction.Seed == input.Seed
            && completedBundle.Reproduction.Scenario == "fixture-victory");
        check("native adapter projects selected evidence and redacts artifacts", completedBundle.EvidenceReferences.Count == 3
            && completedBundle.ExcludedContent.AbsolutePaths > 0
            && completedBundle.ExcludedContent.BinaryOrResourceArtifacts > 0
            && !completedBundle.ToJson().Contains("Users", StringComparison.OrdinalIgnoreCase)
            && !completedBundle.ToJson().Contains("mod.dll", StringComparison.OrdinalIgnoreCase));

        var failure = completed with
        {
            RunId = "native-failure",
            EvidenceKind = RunEvidenceKindV1.Failure,
            Terminal = NativeRunTerminal.Ongoing,
            Stop = NativeRunStop.EnvironmentBlocked,
            ErrorCode = RunEvidenceErrorCodes.EnvironmentBlocked,
            Error = "offline host blocked",
            CompleteStateEvidence = false,
            CompleteRngEvidence = false,
            CompleteTraceEvidence = false,
        };
        var failureInput = new NativeRunDiagnosticInputV1
        {
            Manifest = failure,
            Process = new NativeRunProcessRecordV1 { Scenario = "fixture-blocked", ReportPresent = false, WatchdogExpired = true },
            Trace = [new(1, "environment", "bootstrap", RunEvidenceErrorCodes.EnvironmentBlocked, "offline host blocked")],
            EvidenceReferences = [new CommunityDiagnosticEvidenceReferenceV1(CommunityDiagnosticEvidenceKindV1.Manifest, "run-manifest.json")],
        };
        var failureBundle = NativeRunDiagnosticBundleAdapter.Project(failureInput);
        check("native environment failure keeps stable classification", failureBundle.Validate().Count == 0
            && failureBundle.Classification == CommunityDiagnosticClassificationV1.EnvironmentBlocked
            && failureBundle.StopReason == CommunityDiagnosticStopReasonV1.EnvironmentBlocked
            && failureBundle.StableErrorCode == RunEvidenceErrorCodes.EnvironmentBlocked
            && failureBundle.NativeTerminal == CommunityDiagnosticTerminalV1.None);

        var runtimeBundle = NativeRunDiagnosticBundleAdapter.Project(failureInput with
        {
            Manifest = failure with { Stop = NativeRunStop.RuntimeFailure, ErrorCode = "C:\\Users\\author\\private.log" },
        });
        check("native runtime failure falls back to the stable stop code", runtimeBundle.Validate().Count == 0
            && runtimeBundle.Classification == CommunityDiagnosticClassificationV1.RuntimeFailure
            && runtimeBundle.StopReason == CommunityDiagnosticStopReasonV1.RuntimeFailure
            && runtimeBundle.StableErrorCode == RunEvidenceErrorCodes.RuntimeFailure);

        var reordered = NativeRunDiagnosticBundleAdapter.Project(failureInput with
        {
            EvidenceReferences = failureInput.EvidenceReferences.Reverse().ToArray(),
            Trace = failureInput.Trace.Reverse().ToArray(),
        });
        check("native adapter output is deterministic", reordered.ToJson(indented: false) == failureBundle.ToJson(indented: false)
            && failureBundle.ToHumanReadable().Contains("fixture-blocked", StringComparison.Ordinal));

        var watchdog = NativeRunDiagnosticBundleAdapter.Project(new NativeRunDiagnosticInputV1
        {
            Manifest = completed with
            {
                RunId = "native-watchdog",
                EvidenceKind = RunEvidenceKindV1.Failure,
                Terminal = NativeRunTerminal.Ongoing,
                Stop = NativeRunStop.SliceBoundary,
                CompleteStateEvidence = false,
                CompleteRngEvidence = false,
                CompleteTraceEvidence = false,
            },
            Process = new NativeRunProcessRecordV1
            {
                Scenario = "fixture-watchdog",
                RunKind = "Failure",
                WatchdogExpired = true,
                ReportPresent = false,
                ExitConsistent = false,
            },
        });
        check("native process watchdog evidence remains a partial stop", watchdog.Validate().Count == 0
            && watchdog.Classification == CommunityDiagnosticClassificationV1.Partial
            && watchdog.StopReason == CommunityDiagnosticStopReasonV1.BudgetExceeded
            && watchdog.EvidenceReferences.Count == 0
            && watchdog.Trace.Any(x => x.Code == RunEvidenceErrorCodes.BudgetExceeded));

        var incompleteLineageRejected = false;
        try
        {
            NativeRunDiagnosticBundleAdapter.Project(new NativeRunDiagnosticInputV1
            {
                Manifest = completed with { ProfileLineage = null, CanonicalInput = input with { ProducerLineage = null } },
            });
        }
        catch (ArgumentException)
        {
            incompleteLineageRejected = true;
        }
        check("native adapter rejects incomplete profile lineage", incompleteLineageRejected);

        var contradictoryLineageRejected = false;
        try
        {
            NativeRunDiagnosticBundleAdapter.Project(new NativeRunDiagnosticInputV1
            {
                Manifest = completed with
                {
                    ProfileLineage = completed.ProfileLineage! with
                    {
                        ProducerLineage = completed.ProfileLineage!.ProducerLineage with { Collector = "other-collector/v1" },
                    },
                },
            });
        }
        catch (ArgumentException)
        {
            contradictoryLineageRejected = true;
        }
        check("native adapter rejects contradictory profile lineage", contradictoryLineageRejected);

        var contradictoryResultRejected = false;
        try
        {
            NativeRunDiagnosticBundleAdapter.Project(new NativeRunDiagnosticInputV1
            {
                Manifest = completed,
                Result = new NativeRunResultV1
                {
                    Terminal = NativeRunTerminal.Ongoing,
                    Stop = NativeRunStop.RuntimeFailure,
                },
                Process = new NativeRunProcessRecordV1 { ReportPresent = true, ExitConsistent = true },
            });
        }
        catch (ArgumentException)
        {
            contradictoryResultRejected = true;
        }
        check("native adapter rejects contradictory result records", contradictoryResultRejected);

        var root = Path.Combine(Path.GetTempPath(), "simulatorlab-native-bundle-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            var manifestJson = JsonSerializer.Serialize(completed, CommunityDiagnosticBundleJson.Options)
                .Replace("\"producerLineage\"", "\"producers\"", StringComparison.Ordinal);
            File.WriteAllText(Path.Combine(root, "run-manifest.json"), manifestJson);
            File.WriteAllText(Path.Combine(root, "result.json"), JsonSerializer.Serialize(new { result = new
            {
                schema = "native-run-result/v1", terminal = "RunVictory", stop = "Completed", comparison = "Exact",
                dispatched = 1, confirmed = 1, dataComplete = true, lastBoundary = "run-win-completed"
            } }, CommunityDiagnosticBundleJson.Options));
            File.WriteAllText(Path.Combine(root, "process.json"), "{\"schema\":\"native-process/v1\",\"scenario\":\"fixture-victory\",\"reportPresent\":true,\"exitConsistent\":true}");
            File.WriteAllText(Path.Combine(root, "trace.jsonl"), "{\"seq\":0,\"payload\":{\"kind\":\"run-win-completed\",\"context\":\"run\",\"detail\":{\"summary\":\"native run victory\"}}}");
            var directoryBundle = NativeRunDiagnosticBundleAdapter.ExportDirectory(root);
            check("native directory export reads existing records and producer lineage", directoryBundle.Validate().Count == 0
                && directoryBundle.Classification == CommunityDiagnosticClassificationV1.Pass
                && directoryBundle.Reproduction.Scenario == "fixture-victory"
                && directoryBundle.Lineage.Collector == input.ProducerLineage!.Collector
                && directoryBundle.EvidenceReferences.Any(x => x.Reference == "trace.jsonl"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
