using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Focused S5C contract checks.  They exercise the scalar seam and explicit
/// stop classifications without loading MinionLib in the Core process.
/// </summary>
public static class MinionStage5Checks
{
    public static IReadOnlyList<string> Run()
    {
        var failures = new List<string>();
        void Require(bool condition, string name)
        {
            if (!condition) failures.Add(name);
        }

        var success = BuildEvidence();
        Require(success.Validate().Count == 0, "S5C complete evidence validates");
        Require(MinionStage5Evidence.FromJson(success.ToJson()).ComputeDigest() == success.EvidenceDigest,
            "S5C evidence round-trip preserves digest");
        var evaluated = MinionStage5Evaluator.Evaluate(success);
        Require(evaluated.IsPass && evaluated.Evidence.StableCode == "" && evaluated.Evidence.FailureDenominator.IsBalanced,
            "S5C complete lifecycle and isolation pass");

        var missingCrossRoom = success with
        {
            Events = success.Events.Where(x => x != "cross-room-persist").ToArray(),
            CrossRoom = success.CrossRoom! with { StatePersisted = false },
            Status = MinionStage5Status.Partial,
            StableCode = "MINION-S5C-LIFECYCLE-INCOMPLETE",
            StopMessage = "cross-room persistence was not observed",
            FollowUpScope = "repeat the fresh-process cross-room probe",
        };
        missingCrossRoom = missingCrossRoom.WithComputedDigest();
        var partial = MinionStage5Evaluator.Evaluate(missingCrossRoom);
        Require(partial.Evidence.Status == MinionStage5Status.Partial &&
                partial.Evidence.StableCode == "MINION-S5C-LIFECYCLE-INCOMPLETE" &&
                partial.Evidence.FailureDenominator.IsBalanced,
            "S5C missing cross-room checkpoint remains Partial");

        var absentNative = success with
        {
            Minion = null,
            Component = null,
            CrossRoom = null,
            Isolation = null,
            Events = [],
            Status = MinionStage5Status.Unsupported,
            StableCode = "MINION-S5C-NATIVE-UNOBSERVED",
            StopMessage = "fresh-process native probe was not supplied",
            FollowUpScope = "run a profile-bound MinionLib native probe",
        };
        absentNative = absentNative.WithComputedDigest();
        var unsupported = MinionStage5Evaluator.Evaluate(absentNative);
        Require(unsupported.Evidence.Status == MinionStage5Status.Unsupported &&
                unsupported.Evidence.StableCode == "MINION-S5C-NATIVE-UNOBSERVED",
            "S5C native-unobserved classification is explicit");

        return failures;
    }

    private static MinionStage5Evidence BuildEvidence()
    {
        var minion = new MinionLifecycleObservation(
            "MINION.S5C.FIXTURE", "S5C Fixture Minion", "MINIONLIB", "MINION.S5C.FIXTURE#1",
            12, 8, true, true, true, true, true, "s5c/minion-lifecycle");
        var component = new MinionComponentObservation(
            "CARD.S5C.COMPONENT", "COMPONENT.S5C.STRIKE", "damage", 4, "s5c/component-result");
        var crossRoom = new MinionStage5CrossRoomObservation(
            true, true, true, true, true, minion.UniqueIdentity, "s5c/cross-room");
        var isolation = new MinionStage5IsolationObservation(
            true, 4242, true, true, true, true, true, true, 0, "s5c/isolation");
        var capabilities = new MinionStage5Capability[]
        {
            new("Minion", minion.Id, MinionStage5CapabilityStatus.Covered, minion.EvidenceRef),
            new("Component", component.CardId, MinionStage5CapabilityStatus.Covered, component.EvidenceRef),
            new("CrossRoom", minion.UniqueIdentity, MinionStage5CapabilityStatus.Covered, crossRoom.EvidenceRef),
            new("Cleanup", "combat-end", MinionStage5CapabilityStatus.Covered, minion.EvidenceRef),
            new("Isolation", "fresh-process", MinionStage5CapabilityStatus.Covered, isolation.EvidenceRef),
        };
        var evidence = new MinionStage5Evidence
        {
            ProfileId = MinionStage5Constants.ProfileId,
            ProfileDigest = MinionStage5Constants.ProfileDigest,
            TargetGameVersion = MinionStage5Constants.TargetGameVersion,
            GameCommit = MinionStage5Constants.GameCommit,
            MainAssemblyHash = MinionStage5Constants.MainAssemblyHash,
            SnapshotId = MinionStage5Constants.SnapshotId,
            SnapshotContentSha256 = MinionStage5Constants.SnapshotContentSha256,
            SnapshotManifestSha256 = MinionStage5Constants.SnapshotManifestSha256,
            Seed = "S5C-CHECK",
            Status = MinionStage5Status.Pass,
            EvidencePath = ".build/evidence/phase5c/check.json",
            ReproductionInput = ".build/evidence/phase5c/input.json",
            DependencyClosure = [MinionStage5Constants.ModId],
            LoadOrder = [MinionStage5Constants.ModId],
            Events = [
                "native-loader", "minion-register", "minion-summon", "component-result",
                "cross-room-enter", "cross-room-exit", "cross-room-persist", "combat-end", "cleanup"
            ],
            Minion = minion,
            Component = component,
            CrossRoom = crossRoom,
            Isolation = isolation,
            Capabilities = capabilities,
            FailureDenominator = new(capabilities.Length, capabilities.Length, 0, 0, 0, 0),
            PrimaryDigest = "s5c-digest",
            RepeatDigest = "s5c-digest",
            ReplayDigest = "s5c-digest",
        };
        return evidence.WithComputedDigest();
    }
}
