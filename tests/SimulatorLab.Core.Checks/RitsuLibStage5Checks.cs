using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Focused contract checks for the RitsuLib foundation seam. These checks use
/// synthetic observations and deliberately keep the current exact-variant gap
/// separate from historical 0.111.0 lineage.
/// </summary>
public static class RitsuLibStage5Checks
{
    public static void Run(Action<string, bool> check)
    {
        var profile = new CanonicalInputProfileV1
        {
            ProfileId = "ritsu-stage5-profile",
            TargetGameVersion = "0.113.1",
            GameCommit = "d09d48e5",
            MainAssemblyHash = 358281912,
            GameReleaseInfoSha256 = new string('a', 64),
            SnapshotId = "workshop-snapshot-20261116-135113",
            SnapshotContentSha256 = new string('b', 64),
            SnapshotManifestSha256 = new string('c', 64),
            DependencyClosure = ["BaseLib", "STS2-RitsuLib"],
            Configuration = "public-beta;single-player;offline;phase-zero-current-workshop",
            Seeds = ["STS2-01131-CURRENT-PRIMARY"],
            Producers = new CanonicalInputProducerLineageV1
            {
                GameInput = "game-input/v0.113.1",
                Snapshot = "workshop-snapshot/v1",
                Worker = "mod-worker-run/v1",
                Adapter = "native-run/v1",
                Collector = "native-run-collector/v1",
            },
        }.WithComputedDigest();

        var evidence = CurrentUnsupportedEvidence(profile);
        check("RitsuLib stage 5 unsupported evidence validates against canonical profile", evidence.Validate(profile).Count == 0);
        check("RitsuLib stage 5 round trip preserves deterministic digest", RitsuLibFoundationEvidence.FromJson(evidence.ToJson()).ToJson() == evidence.ToJson());
        var assessment = RitsuLibFoundationEvaluator.Evaluate(evidence, profile);
        check("RitsuLib stage 5 keeps missing exact 0.113.1 variant Unsupported", assessment.Status == RitsuLibFoundationStatus.Unsupported && assessment.StableErrorCode == RitsuLibFoundationEvidence.RequiredUnsupportedCode);
        check("RitsuLib stage 5 preserves historical 0.111.0 lineage", evidence.Variants.Single(x => x.TargetGameVersion == "0.111.0").RelativeDirectory == "compat/0.111.0");

        var passing = (evidence with
        {
            Variants = [.. evidence.Variants, new("0.113.1", "compat/0.113.1", new string('d', 64), new string('e', 64), true, "native/ritsu-01131")],
            Hooks = [new("profile-switch", "STS2RitsuLib.ProfileSwitchingEvent", "Harmony.Patch", true, true, "native/hooks/profile-switch")],
            Registrations = [new("runtime-main", "STS2-RitsuLib.Runtime", "STS2RitsuLib.Main", true, true, "native/registration/runtime-main")],
            Persistence = [new("ritsu.settings", "profile", true, true, true, true, "native/persistence/ritsu-settings")],
            Cleanup = new(true, true, true, true, 0),
            Status = RitsuLibFoundationStatus.Pass,
            StableErrorCode = null,
            ReproductionInput = null,
            FollowUpScope = null,
        }).WithComputedDigest();
        check("RitsuLib stage 5 pass requires complete capability observations", RitsuLibFoundationEvaluator.Evaluate(passing, profile).IsPass);
        var selectedHistorical = (passing with { Variants = passing.Variants.Select(x => x.TargetGameVersion == "0.113.1" ? x with { Selected = false } : x).ToArray() }).WithComputedDigest();
        check("RitsuLib stage 5 rejects selected historical variant", selectedHistorical.Validate(profile).Any(x => x.Contains("selected exact variant", StringComparison.OrdinalIgnoreCase)));
    }

    public static RitsuLibFoundationEvidence CurrentUnsupportedEvidence(CanonicalInputProfileV1 profile) => new RitsuLibFoundationEvidence
    {
        ProfileId = profile.ProfileId,
        ProfileDigest = profile.ProfileDigest,
        TargetGameVersion = profile.TargetGameVersion,
        TargetVariantDirectory = "compat/0.113.1",
        GameCommit = profile.GameCommit,
        MainAssemblyHash = profile.MainAssemblyHash,
        SnapshotId = profile.SnapshotId,
        SnapshotContentSha256 = profile.SnapshotContentSha256,
        SnapshotManifestSha256 = profile.SnapshotManifestSha256,
        ModVersion = "0.6.14",
        Variants =
        [
            new("0.107.1", "compat/0.107.1", "01c6b8e3b20da9910b0f277e95e8ba0c889446dfa8fddd5b0274969fa219d45b", "06c167b64f57b516558a191fb6961703ed1c9ea4d54228b463e61c28a08bee29", false, "snapshot/3747602295/ritsulib-variants.manifest"),
            new("0.111.0", "compat/0.111.0", "82aaae03b873c285d44b56e8e2504fc07e03ce5bcb2c22d3f4dfca46bb630ae2", "41feff62fb0767b5fab9b29506defeb803cecd955b84aaedd3b221d7870f2b7b", false, "snapshot/3747602295/ritsulib-variants.manifest"),
            new("0.113.0", "compat/0.113.0", "439fbc197226e0ae2d4333a3481811176716021f2b46f8f67bbc0266948fdaae", "cb1281f8045b9f1a2f181fce751188b7ca56e32fc95956cc1cd99e9188d8b8df", false, "snapshot/3747602295/ritsulib-variants.manifest"),
        ],
        Hooks = [new("profile-switch", "STS2RitsuLib.ProfileSwitchingEvent", "Harmony.Patch", false, false, "native/ritsu-stage5/not-run")],
        Registrations = [new("runtime-main", "STS2-RitsuLib.Runtime", "STS2RitsuLib.Main", false, false, "native/ritsu-stage5/not-run")],
        Persistence = [new("ritsu.settings", "profile", false, false, false, false, "native/ritsu-stage5/not-run")],
        Cleanup = new(false, false, false, false, 0),
        Status = RitsuLibFoundationStatus.Unsupported,
        StableErrorCode = RitsuLibFoundationEvidence.RequiredUnsupportedCode,
        ReproductionInput = "profile=sts2-0.113.1-workshop-snapshot-20261116-135113;mod=STS2-RitsuLib;variant=compat/0.113.1",
        FollowUpScope = "capture and verify an exact RitsuLib compat/0.113.1 variant before native hook, registration, persistence, or cleanup claims",
        EvidencePath = ".build/evidence/phase5b/ritsulib-foundation-01131.json",
        InputDigest = "7fd9e69bfa259bba18d3d197d3d1ffa1a15b498d1783afb6305e71db3ddb3536",
    }.WithComputedDigest();
}
