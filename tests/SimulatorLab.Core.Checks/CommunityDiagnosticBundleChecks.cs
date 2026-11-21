using System.Text.Json;
using SimulatorLab.Core;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Core-only checks for the public community diagnostic bundle seam. These
/// checks use synthetic evidence-shaped input and never load game or Mod
/// assemblies.
/// </summary>
public static class CommunityDiagnosticBundleChecks
{
    public static void Run(Action<string, bool> check)
    {
        var input = new CommunityDiagnosticProjectionInputV1
        {
            Profile = new CommunityDiagnosticProfileV1
            {
                ProfileId = "fixture-profile-0.113.1",
                ProfileDigest = "profile-digest",
                TargetGameVersion = "0.113.1",
                GameCommit = "fixture-commit",
                MainAssemblyHash = 123,
                GameReleaseInfoSha256 = "release-digest",
                RuntimeFamilyId = "sts2-0.113.x",
                DataProfileId = "sts2-data-0.113.1",
                DataProfileDigest = "data-digest",
                SnapshotId = "fixture-snapshot",
                SnapshotContentSha256 = "snapshot-content",
                SnapshotManifestSha256 = "snapshot-manifest",
                AdapterVersion = "native-run/fixture",
            },
            Lineage = new CommunityDiagnosticLineageV1
            {
                GameInput = "game-input/v1",
                Snapshot = "snapshot/v1",
                Worker = "mod-worker-run/v1",
                Adapter = "native-run/v1",
                Collector = "native-run-collector/v1",
            },
            Mod = new CommunityDiagnosticModMetadataV1
            {
                ModId = "FixtureMod",
                ModVersion = "1.2.3",
                DependencyClosure = ["BaseLib", "FixtureLib"],
            },
            Reproduction = new CommunityDiagnosticReproductionV1
            {
                RunId = "fixture-run",
                Seed = "COMMUNITY-01",
                Scenario = "first-battle",
                Configuration = "offline;single-player",
                InputDigest = "input-digest",
            },
            RunKind = CommunityDiagnosticRunKindV1.Failure,
            Classification = CommunityDiagnosticClassificationV1.RuntimeFailure,
            StopReason = CommunityDiagnosticStopReasonV1.RuntimeFailure,
            NativeTerminal = CommunityDiagnosticTerminalV1.None,
            StableErrorCode = "RUN-E-RUNTIME",
            EvidenceReferences =
            [
                new CommunityDiagnosticEvidenceReferenceV1(CommunityDiagnosticEvidenceKindV1.Trace, "trace.jsonl#terminal", "terminal"),
                new CommunityDiagnosticEvidenceReferenceV1(CommunityDiagnosticEvidenceKindV1.Result, "result.json", "result"),
                new CommunityDiagnosticEvidenceReferenceV1(CommunityDiagnosticEvidenceKindV1.Trace, "C:\\Users\\author\\mod.dll", "private"),
            ],
            Trace =
            [
                new CommunityDiagnosticTraceEventV1(2, "terminal", "run", "RUN-E-RUNTIME", "runtime failure"),
                new CommunityDiagnosticTraceEventV1(1, "boundary", "bootstrap", null, "adapter started"),
                new CommunityDiagnosticTraceEventV1(3, "private", "run", null, "safe but unapproved detail"),
                new CommunityDiagnosticTraceEventV1(4, "terminal", "run", null, "C:\\Temp\\secret.txt"),
            ],
            SourceRunDirectory = "C:\\Users\\author\\.build\\runs\\fixture-run",
            RawArtifactReferences = ["mod.dll", "mod.pck", "source.cs", "save.sav"],
            UnapprovedFields = new Dictionary<string, string>
            {
                ["steamId"] = "76561198000000000",
                ["arbitraryLog"] = "raw log text",
            },
        };

        var bundle = CommunityDiagnosticBundleProjector.Project(input);
        check("community bundle schema validates", bundle.Validate().Count == 0);
        check("community bundle keeps profile and lineage", bundle.Profile.ProfileId == input.Profile.ProfileId
            && bundle.Profile.GameCommit == input.Profile.GameCommit
            && bundle.Profile.MainAssemblyHash == input.Profile.MainAssemblyHash
            && bundle.Profile.AdapterVersion == input.Profile.AdapterVersion
            && bundle.Lineage.Collector == input.Lineage.Collector
            && bundle.Lineage.Adapter == input.Lineage.Adapter);
        var canonicalProfile = new CanonicalInputProfileV1
        {
            ProfileId = input.Profile.ProfileId,
            ProfileDigest = input.Profile.ProfileDigest!,
            TargetGameVersion = input.Profile.TargetGameVersion,
            GameCommit = input.Profile.GameCommit!,
            MainAssemblyHash = input.Profile.MainAssemblyHash!.Value,
            GameReleaseInfoSha256 = input.Profile.GameReleaseInfoSha256!,
            SnapshotId = input.Profile.SnapshotId,
            SnapshotContentSha256 = input.Profile.SnapshotContentSha256!,
            SnapshotManifestSha256 = input.Profile.SnapshotManifestSha256!,
            AdapterVersion = input.Profile.AdapterVersion,
            Producers = new CanonicalInputProducerLineageV1
            {
                GameInput = input.Lineage.GameInput,
                Snapshot = input.Lineage.Snapshot,
                Worker = input.Lineage.Worker,
                Adapter = input.Lineage.Adapter,
                Collector = input.Lineage.Collector,
            },
        };
        var profileProjection = CommunityDiagnosticProfileV1.FromProfile(canonicalProfile);
        check("community profile adapter preserves canonical identity", profileProjection.ProfileId == canonicalProfile.ProfileId
            && profileProjection.GameCommit == canonicalProfile.GameCommit
            && profileProjection.MainAssemblyHash == canonicalProfile.MainAssemblyHash
            && profileProjection.GameReleaseInfoSha256 == canonicalProfile.GameReleaseInfoSha256
            && profileProjection.AdapterVersion == canonicalProfile.AdapterVersion);
        check("community bundle keeps reproduction and failure classification", bundle.Reproduction.Seed == input.Reproduction.Seed
            && bundle.RunKind == CommunityDiagnosticRunKindV1.Failure
            && bundle.Classification == CommunityDiagnosticClassificationV1.RuntimeFailure
            && bundle.StopReason == CommunityDiagnosticStopReasonV1.RuntimeFailure);
        check("community bundle redacts paths and artifacts", !bundle.ToJson().Contains("Users", StringComparison.OrdinalIgnoreCase)
            && !bundle.ToJson().Contains("steamId", StringComparison.OrdinalIgnoreCase)
            && !bundle.ToJson().Contains("mod.dll", StringComparison.OrdinalIgnoreCase)
            && bundle.ExcludedContent.AbsolutePaths > 0
            && bundle.ExcludedContent.BinaryOrResourceArtifacts > 0);
        check("community bundle projects only permitted evidence", bundle.EvidenceReferences.Count == 2
            && bundle.EvidenceReferences.All(x => x.Reference is "trace.jsonl#terminal" or "result.json")
            && bundle.Trace.Count == 2
            && bundle.Trace.Select(x => x.Sequence).SequenceEqual([1, 2]));

        var json = bundle.ToJson(indented: false);
        var roundTrip = CommunityDiagnosticBundleV1.FromJson(json);
        check("community bundle round-trips deterministically", roundTrip.Validate().Count == 0
            && roundTrip.ToJson(indented: false) == json);
        var reordered = CommunityDiagnosticBundleProjector.Project(input with
        {
            Mod = input.Mod with { DependencyClosure = input.Mod.DependencyClosure.Reverse().ToArray() },
            EvidenceReferences = input.EvidenceReferences.Reverse().ToArray(),
            Trace = input.Trace.Reverse().ToArray(),
        });
        check("community bundle projection is order-independent", reordered.ToJson(indented: false) == json);
        check("community bundle has a stable human summary", bundle.ToHumanReadable().Contains("RuntimeFailure", StringComparison.Ordinal)
            && bundle.ToHumanReadable().Contains("first-battle", StringComparison.Ordinal)
            && !bundle.ToHumanReadable().Contains("C:\\", StringComparison.Ordinal));

        var terminal = bundle with
        {
            Classification = CommunityDiagnosticClassificationV1.Pass,
            StopReason = CommunityDiagnosticStopReasonV1.Completed,
            NativeTerminal = CommunityDiagnosticTerminalV1.RunVictory,
        };
        check("community bundle keeps native victory distinct", terminal.Validate().Count == 0
            && terminal.Classification == CommunityDiagnosticClassificationV1.Pass
            && terminal.NativeTerminal == CommunityDiagnosticTerminalV1.RunVictory);

        var death = terminal with { NativeTerminal = CommunityDiagnosticTerminalV1.Death };
        check("community bundle keeps native death distinct", death.Validate().Count == 0
            && death.NativeTerminal == CommunityDiagnosticTerminalV1.Death
            && death.NativeTerminal != CommunityDiagnosticTerminalV1.RunVictory);

        var malformed = JsonSerializer.Deserialize<CommunityDiagnosticBundleV1>(
            "{\"schema\":\"community-diagnostic-bundle/v1\",\"profile\":null}",
            CommunityDiagnosticBundleJson.Options);
        check("community bundle malformed structure is rejected", malformed is not null && malformed.Validate().Count > 0);
        var unboundRun = new CanonicalRunInputV1
        {
            ModId = "FixtureMod",
            ModVersion = "1.2.3",
            Seed = "COMMUNITY-01",
            Configuration = "offline;single-player",
        };
        var rejectsUnbound = false;
        try
        {
            CommunityDiagnosticBundleProjector.FromCanonicalRun(
                unboundRun,
                "first-battle",
                CommunityDiagnosticRunKindV1.Primary,
                CommunityDiagnosticClassificationV1.Unrun,
                CommunityDiagnosticStopReasonV1.Unrun);
        }
        catch (ArgumentException)
        {
            rejectsUnbound = true;
        }
        check("community canonical export rejects unbound input", rejectsUnbound);
    }
}
