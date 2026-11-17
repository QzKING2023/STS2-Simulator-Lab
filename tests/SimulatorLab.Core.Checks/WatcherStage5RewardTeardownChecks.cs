using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Public-seam contract checks for the Watcher reward/teardown slice. The
/// executable harness calls Run so these remain part of the normal contract
/// command without testing private implementation details.
/// </summary>
public static class WatcherStage5RewardTeardownChecks
{
    public static void Run(Action<string, bool> check)
    {
        var evidence = new WatcherStage5Evidence
        {
            ProfileId = WatcherStage6Constants.ProfileId,
            ProfileDigest = WatcherStage6Constants.ProfileDigest,
            TargetGameVersion = "0.113.1",
            GameCommit = "d09d48e5",
            MainAssemblyHash = 358281912,
            SnapshotId = WatcherStage6Constants.SnapshotId,
            SnapshotContentSha256 = WatcherStage6Constants.SnapshotContentSha256,
            SnapshotManifestSha256 = WatcherStage6Constants.SnapshotManifestSha256,
            ModVersion = WatcherStage6Constants.ModVersion,
            Terminal = "RunVictory",
            ContentUnitCount = 1,
            CoveredContentUnitCount = 1,
            Seed = "WATCHER-STAGE5-PRIMARY",
            NativeBuildId = "native-test",
            BuildContentKey = "content-test",
            Events = ["character-selected", "initial-state", "battle-victory", "reward-boundary", "leave-combat", "cleanup", "teardown", "replay"],
            Rewards = [new("reward.card", "Card", ["CARD.WATCHER-STRIKE"], "CARD.WATCHER-STRIKE", "evidence/reward.json")],
            Teardown = new(true, true, true, true, true, 0),
            PrimaryDigest = "digest-a",
            RepeatDigest = "digest-a",
            ReplayDigest = "digest-a",
            EvidencePath = "evidence/watcher-stage5.json",
            InputDigest = new string('d', 64),
        }.WithComputedDigest();

        var pass = WatcherStage5Evaluator.Evaluate(evidence);
        check("Watcher stage 5 public seam passes complete reward/teardown evidence",
            pass.FlowGate == WatcherStage5GateStatus.Pass && pass.ContentGate == WatcherStage5GateStatus.Pass &&
            pass.StabilityGate == WatcherStage5GateStatus.Pass && pass.Overall == WatcherStage5GateStatus.Pass);

        var token = evidence with
        {
            CardCosts = [new("BECOME_ALMIGHTY", -1, true, "evidence/card-token.json")],
        };
        var tokenResult = WatcherStage5Evaluator.Evaluate(token.WithComputedDigest());
        check("Watcher negative canonical-cost token remains explicit Unsupported",
            tokenResult.ContentGate == WatcherStage5GateStatus.Unsupported &&
            tokenResult.StableErrorCode == "WATCHER-TOKEN-COST-UNSUPPORTED");

        var missingReplay = evidence with { ReplayDigest = null };
        var replayResult = WatcherStage5Evaluator.Evaluate(missingReplay.WithComputedDigest());
        check("Watcher missing replay digest cannot pass stability gate",
            replayResult.StabilityGate != WatcherStage5GateStatus.Pass && replayResult.Overall != WatcherStage5GateStatus.Pass);
    }
}
