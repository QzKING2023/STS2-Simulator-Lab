using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SimulatorLab.Core;
using SimulatorLab.Core.Checks;
using SimulatorLab.Core.Mods;

if (args.Length == 2 && args[0] == "--validate-case")
{
    string json = File.ReadAllText(args[1]);
    var imported = CombatCaseImporter.Read(json);
    foreach (string error in imported.Errors) Console.Error.WriteLine($"ERROR {error}");
    if (imported.IsValid)
    {
        Console.WriteLine($"PASS {imported.CaseFile!.Schema} build={imported.CaseFile.Root.Header.GameVersion}/{imported.CaseFile.Root.Header.GameCommit} traceSteps={imported.CaseFile.Trace?.Steps.Count ?? 0}");
        return 0;
    }
    return 1;
}

if (args.Length == 2 && args[0] == "--validate-native-differential")
{
    string json = File.ReadAllText(args[1]);
    var imported = NativeGameDifferentialImporter.Read(json);
    foreach (string error in imported.Errors) Console.Error.WriteLine($"ERROR {error}");
    if (imported.IsValid)
    {
        var evidence = imported.Evidence!;
        Console.WriteLine($"PASS {evidence.Schema} build={evidence.GameVersion}/{evidence.GameCommit} action={evidence.Action.CardInstanceId} noDiff=True");
        return 0;
    }
    return 1;
}

if (args.Length == 1 && args[0] == "--validate-evidence-manifest")
    return ValidateEvidenceManifest();

if (args.Length == 1 && args[0] == "--write-baselib-evidence")
    return WriteBaseLibEvidence();

if (args.Length == 1 && args[0] == "--reevaluate-minion-evidence")
    return ReevaluateMinionEvidence();

if (args.Length == 1 && args[0] == "--validate-native-diagnostic-bundle")
    return ValidateNativeDiagnosticBundle();

if (args.Length == 1 && args[0] == "--validate-mod-worker-diagnostic-bundle")
    return ValidateModWorkerDiagnosticBundle();

if (args.Length == 1 && args[0] == "--validate-community-diagnostic-export")
    return ValidateCommunityDiagnosticExport();

if (args.Length == 1 && args[0] == "--validate-community-preview-package")
    return ValidateCommunityPreviewPackage();

int ValidateEvidenceManifest()
{
    static void CheckEvidence(string name, bool value)
    {
        if (!value) throw new InvalidOperationException($"FAIL {name}");
        Console.WriteLine($"PASS {name}");
    }

    var profile = new CanonicalInputProfileV1
    {
        ProfileId = "sts2-0.113.1-evidence-test",
        TargetGameVersion = "0.113.1",
        GameCommit = "d09d48e5",
        MainAssemblyHash = 358281912,
        GameReleaseInfoSha256 = new string('a', 64),
        SnapshotId = "workshop-snapshot-test",
        SnapshotContentSha256 = new string('b', 64),
        SnapshotManifestSha256 = new string('c', 64),
        DependencyClosure = ["BaseLib", "STS2-RitsuLib"],
        Configuration = "public-beta;single-player;offline",
        Seeds = ["PRIMARY", "REPEAT"],
        Producers = new CanonicalInputProducerLineageV1
        {
            GameInput = "game-input/v0.113.1",
            Snapshot = "workshop-snapshot/v1",
            Worker = "mod-worker-run/v1",
            Adapter = "native-run/v1",
            Collector = "native-run-collector/v1",
        },
    }.WithComputedDigest();

    var input = CanonicalRunInputV1.FromProfile(
        profile,
        "Watcher",
        "1.0.0",
        "PRIMARY",
        "SimulatorLab.NativeRun",
        profile.Configuration,
        profile.Producers.Adapter,
        profile.Producers.Collector);

    RunManifestV1 Manifest(RunEvidenceKindV1 kind) => new()
    {
        RunId = kind.ToString().ToLowerInvariant(),
        EvidenceKind = kind,
        StartedUtc = DateTimeOffset.UtcNow,
        FinishedUtc = DateTimeOffset.UtcNow,
        ProcessId = 42,
        CanonicalInput = input,
        ProfileLineage = RunEvidenceLineageV1.From(input),
        Terminal = NativeRunTerminal.Ongoing,
        Stop = NativeRunStop.RuntimeFailure,
        ErrorCode = "RUN-E-RUNTIME",
        Error = "fixture failure",
    };

    foreach (var kind in Enum.GetValues<RunEvidenceKindV1>())
        CheckEvidence($"{kind} carries profile lineage", Manifest(kind).Validate(profile).Count == 0);

    CheckEvidence("native failure stops map to stable error codes",
        RunEvidenceErrorCodes.For(NativeRunStop.RuntimeFailure) == RunEvidenceErrorCodes.RuntimeFailure &&
        RunEvidenceErrorCodes.For(NativeRunStop.EnvironmentBlocked) == RunEvidenceErrorCodes.EnvironmentBlocked &&
        RunEvidenceErrorCodes.For(NativeRunStop.BudgetExceeded) == RunEvidenceErrorCodes.BudgetExceeded);

    CheckEvidence("missing profile lineage is rejected", (Manifest(RunEvidenceKindV1.Failure) with { ProfileLineage = null })
        .Validate(profile).Any(x => x.Contains("profile lineage", StringComparison.OrdinalIgnoreCase)));
    CheckEvidence("mutated profile lineage is rejected", (Manifest(RunEvidenceKindV1.Replay) with
    {
        ProfileLineage = RunEvidenceLineageV1.From(input) with { ProfileDigest = new string('f', 64) },
    }).Validate(profile).Any(x => x.Contains("profile digest", StringComparison.OrdinalIgnoreCase)));

    var historical = Manifest(RunEvidenceKindV1.Failure) with
    {
        CanonicalInput = new CanonicalRunInputV1
        {
            SnapshotId = "historical-snapshot",
            SnapshotContentSha256 = new string('d', 64),
            SnapshotManifestSha256 = new string('e', 64),
            ModId = "vanilla",
            ModVersion = "0.111.0",
            DependencyClosure = ["BaseLib"],
            Seed = "HISTORICAL",
            WorkerIdentity = "historical-worker",
            Configuration = "offline",
            Collector = "historical-collector",
        },
        ProfileLineage = null,
    };
    CheckEvidence("historical evidence remains profile-free", historical.Validate().All(x => !x.Contains("profile lineage", StringComparison.OrdinalIgnoreCase)));

    Console.WriteLine("PASS all evidence manifest checks");
    return 0;
}

int WriteBaseLibEvidence()
{
    var root = RepositoryRoot();
    var errors = BaseLibStage5Checks.Run(root);
    if (errors.Count > 0)
    {
        foreach (var error in errors) Console.Error.WriteLine($"FAIL {error}");
        return 1;
    }

    var evidence = BaseLibStage5Checks.BuildRetainedEvidence(root);
    var outputPath = Path.Combine(root, ".build", "evidence", "phase5a", "baselib-stage5-evidence.json");
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    File.WriteAllText(outputPath, evidence.ToJson());
    Console.WriteLine($"PASS {evidence.Schema} status={evidence.Status} digest={evidence.EvidenceDigest}");
    return 0;
}

int ReevaluateMinionEvidence()
{
    var root = RepositoryRoot();
    var path = Path.Combine(root, ".build", "evidence", "phase5c", "minionlib-foundation.json");
    var evidence = MinionStage5Evidence.FromJson(File.ReadAllText(path));
    var evaluated = MinionStage5Evaluator.Evaluate(evidence);
    if (evaluated.ValidationErrors.Count > 0)
    {
        foreach (var error in evaluated.ValidationErrors) Console.Error.WriteLine(error);
        return 1;
    }

    File.WriteAllText(path, evaluated.Evidence.ToJson());
    Console.WriteLine($"PASS {evaluated.Evidence.Schema} status={evaluated.Evidence.Status} unsupported={evaluated.Evidence.FailureDenominator.Unsupported} unrun={evaluated.Evidence.FailureDenominator.Unrun} digest={evaluated.Evidence.EvidenceDigest}");
    return 0;
}

int ValidateNativeDiagnosticBundle()
{
    var checks = 0;
    try
    {
        SimulatorLab.Core.Checks.NativeRunDiagnosticBundleChecks.Run((name, condition) =>
        {
            if (!condition) throw new InvalidOperationException($"FAIL {name}");
            checks++;
            Console.WriteLine($"PASS {name}");
        });
        Console.WriteLine($"PASS native diagnostic bundle checks ({checks})");
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

int ValidateModWorkerDiagnosticBundle()
{
    var checks = 0;
    try
    {
        SimulatorLab.Core.Checks.ModWorkerDiagnosticBundleChecks.Run((name, condition) =>
        {
            if (!condition) throw new InvalidOperationException($"FAIL {name}");
            checks++;
            Console.WriteLine($"PASS {name}");
        });
        Console.WriteLine($"PASS Mod-worker diagnostic bundle checks ({checks})");
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

int ValidateCommunityDiagnosticExport()
{
    var checks = 0;
    try
    {
        SimulatorLab.Core.Checks.CommunityDiagnosticBundleExportChecks.Run((name, condition) =>
        {
            if (!condition) throw new InvalidOperationException($"FAIL {name}");
            checks++;
            Console.WriteLine($"PASS {name}");
        });
        Console.WriteLine($"PASS community diagnostic export checks ({checks})");
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

int ValidateCommunityPreviewPackage()
{
    var checks = 0;
    try
    {
        SimulatorLab.Core.Checks.PreviewPackageChecks.Run((name, condition) =>
        {
            if (!condition) throw new InvalidOperationException($"FAIL {name}");
            checks++;
            Console.WriteLine($"PASS {name}");
        });
        Console.WriteLine($"PASS community preview package checks ({checks})");
        return 0;
    }
    catch (Exception error)
    {
        Console.Error.WriteLine(error.Message);
        return 1;
    }
}

string RepositoryRoot() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));

int checks = 0;
void Check(string name, bool condition)
{
    if (!condition) throw new InvalidOperationException($"FAIL {name}");
    checks++;
    Console.WriteLine($"PASS {name}");
}

bool RejectsRunAction(Action action)
{
    try { action(); return false; }
    catch (InvalidOperationException) { return true; }
}

CombatCaseHeaderV1 Header() => new()
{
    CharacterModelId = "IRONCLAD",
    EncounterModelId = "FUZZY_WURM_CRAWLER_WEAK",
};

CombatRootV1 Root() => new()
{
    Header = Header(),
    CombatId = "combat-001",
    Phase = CombatPhase.PlayerAction,
    TurnNumber = 1,
    CurrentActorId = "player-001",
    IsStableDecisionBoundary = true,
    Combatants =
    [
        new CombatantStateV1
        {
            CombatantId = "player-001", ModelId = "IRONCLAD", IsPlayer = true, CurrentHp = 80, MaxHp = 80,
            Resources = new CombatantResourcesV1 { Energy = 3, Stars = 0, Orbs = [], Counters = new(StringComparer.Ordinal) { ["burn"] = 0 } },
        },
        new CombatantStateV1
        {
            CombatantId = "monster-001", ModelId = "FUZZY_WURM", CurrentHp = 35, MaxHp = 35,
            IntentId = "BITE", IntentDamage = 6, IntentHitCount = 1,
        },
    ],
    Cards =
    [
        new CardInstanceStateV1 { InstanceId = "hand-strike", ModelId = "STRIKE_IRONCLAD", EnergyCost = 1, TargetType = "AnyEnemy", DynamicVars = new(StringComparer.Ordinal) { ["Damage"] = 6 } },
        new CardInstanceStateV1 { InstanceId = "draw-secret", ModelId = "DEFEND_IRONCLAD", EnergyCost = 1, TargetType = "Self", DynamicVars = new(StringComparer.Ordinal) { ["Block"] = 5 } },
        new CardInstanceStateV1 { InstanceId = "discard-visible", ModelId = "BASH", EnergyCost = 2, TargetType = "AnyEnemy", DynamicVars = new(StringComparer.Ordinal) { ["Damage"] = 8 } },
    ],
    Piles =
    [
        new CardPileStateV1 { Kind = PileKind.Draw, CardInstanceIds = ["draw-secret"] },
        new CardPileStateV1 { Kind = PileKind.Hand, CardInstanceIds = ["hand-strike"] },
        new CardPileStateV1 { Kind = PileKind.Discard, CardInstanceIds = ["discard-visible"] },
        new CardPileStateV1 { Kind = PileKind.Exhaust },
        new CardPileStateV1 { Kind = PileKind.Play },
    ],
    RandomStreams = Enum.GetValues<CombatRngStream>().Select(x => new RandomStreamCheckpointV1(x, "fixture-xoshiro256**", "0123456789abcdef", 0)).ToList(),
};

var root = Root();
Check("version pin", root.Header.GameVersion == "v0.111.0" && root.Header.GameCommit == "41cef1ea" && root.Header.MainAssemblyHash == 222455745);
var profile = new CanonicalInputProfileV1
{
    ProfileId = "sts2-0.113.1-cvc-20261116",
    TargetGameVersion = "0.113.1",
    GameCommit = "d09d48e5",
    MainAssemblyHash = 358281912,
    GameReleaseInfoSha256 = new string('a', 64),
    SnapshotId = "workshop-snapshot-20261116-1030",
    SnapshotContentSha256 = new string('b', 64),
    SnapshotManifestSha256 = new string('c', 64),
    DependencyClosure = ["BaseLib@3.4.7", "STS2-RitsuLib@0.6.12", "MinionLib@0.4.0"],
    Configuration = "public-beta;single-player;native-run",
    Seeds = ["LAB_PROFILE_01", "LAB_PROFILE_02"],
    Producers = new CanonicalInputProducerLineageV1
    {
        GameInput = "game-input/0.113.1",
        Snapshot = "workshop-snapshot/v1",
        Worker = "mod-worker-run/v1",
        Adapter = "native-run/v1",
        Collector = "native-run-collector/v1",
    },
}.WithComputedDigest();
Check("canonical input profile validates", profile.Validate().Count == 0);
Check("canonical input profile digest is stable", CanonicalInputProfileV1.FromJson(profile.ToJson()).ComputeDigest() == profile.ProfileDigest);
var profileRun = CanonicalRunInputV1.FromProfile(profile, "CVC", "0.10.0", "LAB_PROFILE_01", "SimulatorLab.NativeRun", profile.Configuration, "native-run/v1", "native-run-collector/v1");
Check("profile-bound canonical run accepts 0.113.1", profileRun.Validate().Count == 0 && profileRun.TargetGameVersion == "0.113.1" && profileRun.ProfileId == profile.ProfileId);
var profileLineage = RunEvidenceLineageV1.From(profileRun);
Check("profile lineage copies canonical build and producer identity", profileLineage.Validate(profileRun).Count == 0 && profileLineage.MainAssemblyHash == profile.MainAssemblyHash && profileLineage.ProducerLineage.Equals(profile.Producers));
var s1RegressionFailures = S1RegressionChecks.Run(
    profile,
    profileRun,
    profileLineage,
    File.ReadAllText(Path.Combine("tests", "fixtures", "s1-source-evidence.json")),
    File.ReadAllText(Path.Combine("tests", "fixtures", "s1-runtime-data-profiles.json")));
Check("S1A-S1C profile contract regressions", s1RegressionFailures.Count == 0);
var s2RegressionFailures = S2RegressionChecks.Run(profile);
Check("S2A-S2C rule registry, classifier, and fixture regressions", s2RegressionFailures.Count == 0);
var cv7RegressionFailures = CV7RegressionChecks.Run(
    File.ReadAllText(Path.Combine("tests", "fixtures", "cv7-patch-data-profiles.json")));
Check("CV-7 patch data profiles and regression fixtures", cv7RegressionFailures.Count == 0);
var profileManifest = new RunManifestV1
{
    RunId = "profile-fixture",
    EvidenceKind = RunEvidenceKindV1.Primary,
    StartedUtc = DateTimeOffset.UtcNow,
    FinishedUtc = DateTimeOffset.UtcNow,
    ProcessId = Environment.ProcessId,
    CanonicalInput = profileRun,
    ProfileLineage = profileLineage,
    Terminal = NativeRunTerminal.Ongoing,
    Stop = NativeRunStop.SliceBoundary,
    Error = "controlled fixture",
    CompleteStateEvidence = true,
    CompleteRngEvidence = true,
    CompleteTraceEvidence = true,
};
Check("profile-bound manifest validates with or without lineage", profileManifest.Validate(profile).Count == 0 && (profileManifest with { ProfileLineage = null }).Validate(profile).Count == 0);
var historicalManifest = profileManifest with
{
    CanonicalInput = new CanonicalRunInputV1
    {
        TargetGameVersion = "0.111.0", GameCommit = GameBuildPin.Commit, MainAssemblyHash = GameBuildPin.MainAssemblyHash,
        SnapshotId = "historical-snapshot", SnapshotContentSha256 = new string('a', 64), SnapshotManifestSha256 = new string('b', 64),
        ModId = "vanilla", ModVersion = "0.111.0", Seed = "historical-seed", WorkerIdentity = "historical-worker", Configuration = "historical", Collector = "historical-collector"
    },
    ProfileLineage = null,
};
Check("historical manifest remains unbound to current profile", historicalManifest.Validate().Count == 0 && historicalManifest.Validate(profile).Any(x => x.Contains("profile ID", StringComparison.OrdinalIgnoreCase)));
Check("profile validates without forcing digest recomputation", (profile with { TargetGameVersion = "0.113.0" }).Validate().Count == 0);
Check("profile source mutation changes digest", (profile with { TargetGameVersion = "0.113.0" }).ComputeDigest() != profile.ProfileDigest);
Check("profile allows custom seed", CanonicalRunInputV1.FromProfile(profile, "CVC", "0.10.0", "CUSTOM-SEED", "SimulatorLab.NativeRun", profile.Configuration, "native-run/v1", "native-run-collector/v1").Seed == "CUSTOM-SEED");
Check("profile allows custom configuration", CanonicalRunInputV1.FromProfile(profile, "CVC", "0.10.0", "LAB_PROFILE_01", "SimulatorLab.NativeRun", "custom-configuration", "native-run/v1", "native-run-collector/v1").Configuration == "custom-configuration");
var unboundMinionEvidence = MinionStage5Evaluator.BindProbes(null, null, null, null, "UNBOUND", "evidence/minion.json", "input/minion.json");
Check("unbound Minion evidence does not invent a game identity", string.IsNullOrWhiteSpace(unboundMinionEvidence.TargetGameVersion) && string.IsNullOrWhiteSpace(unboundMinionEvidence.GameCommit) && unboundMinionEvidence.MainAssemblyHash == 0 && string.IsNullOrWhiteSpace(unboundMinionEvidence.SnapshotId));
var missingRitsuTarget = new RitsuLibFoundationEvidence { ModVersion = "0.1.0", EvidencePath = "evidence/ritsu.json", Variants = [new("0.111.0", "compat/0.111.0", "a", "b", false, "evidence/variant")], Status = RitsuLibFoundationStatus.Unsupported, StableErrorCode = "STOP", ReproductionInput = "input", FollowUpScope = "follow-up" };
Check("Ritsu evidence requires an explicit target variant", missingRitsuTarget.Validate().Any(x => x.Contains("target variant directory", StringComparison.OrdinalIgnoreCase)));
var allowedWorkerRoot = Path.Combine(Path.GetTempPath(), "simulatorlab-worker-check", Guid.NewGuid().ToString("N"));
Check("worker output boundary accepts a child of the allowed root", ModWorkerOutputBoundary.Validate(allowedWorkerRoot, Path.Combine(allowedWorkerRoot, "run-1")).Count == 0);
Check("worker output boundary rejects a path outside the allowed root", ModWorkerOutputBoundary.Validate(allowedWorkerRoot, Path.Combine(Path.GetTempPath(), "other-output")).Any(x => x.Contains("allowed root", StringComparison.OrdinalIgnoreCase)));
var realProfilePath = Path.Combine("docs", "reports", "phase0-canonical-input-profile.json");
var realProfile = CanonicalInputProfileV1.FromJson(File.ReadAllText(realProfilePath));
var realProfileRun = CanonicalRunInputV1.FromProfile(realProfile, "CVC", "0.10.0", realProfile.Seeds[0], "SimulatorLab.NativeRun", realProfile.Configuration, realProfile.Producers.Adapter, realProfile.Producers.Collector);
Check("real 0.113.1 profile produces valid canonical input", realProfile.Validate().Count == 0 && realProfileRun.Validate(realProfile).Count == 0 && realProfileRun.TargetGameVersion == "0.113.1");
var realSnapshotRoot = Path.Combine("local-mods", realProfile.SnapshotId);
var realSnapshotManifest = realSnapshotRoot + ".manifest.json";
var realCatalog = ModCatalogParser.Parse(realSnapshotRoot, realSnapshotManifest, realProfile);
Check("real profile catalog binds target and snapshot", realCatalog.TargetGameVersion == realProfile.TargetGameVersion && realCatalog.SnapshotId == realProfile.SnapshotId && realCatalog.SnapshotContentSha256 == realProfile.SnapshotContentSha256 && realCatalog.Errors.All(e => e.Code is not ModCatalogErrorCode.InvalidValue));
Check("real profile catalog retains profile lineage", realCatalog.ProfileId == realProfile.ProfileId && realCatalog.ProfileDigest == realProfile.ProfileDigest && realCatalog.Validate(realProfile).Count == 0);
var realResolution = DependencyResolver.Resolve(realCatalog, ["Watcher"], realProfile);
Check("real profile resolver retains lineage", realResolution.ProfileId == realProfile.ProfileId && realResolution.ProfileDigest == realProfile.ProfileDigest && realResolution.SnapshotManifestSha256 == realProfile.SnapshotManifestSha256 && realResolution.TargetGameVersion == realProfile.TargetGameVersion);
var realFoundationIds = new[] { "BaseLib", "BaseLibCompatibilityHelper", "STS2-RitsuLib", "MinionLib", "CombatSolver", "RandomForeseer" };
var realFoundationResolution = DependencyResolver.Resolve(realCatalog, realFoundationIds, realProfile);
Check("real profile foundation closure has no missing dependencies", realFoundationIds.All(realFoundationResolution.DependencyClosure.Contains) && realFoundationResolution.Diagnostics.All(d => d.Code != ModCatalogErrorCode.DependencyMissing));
Check("real profile falls back for RitsuLib variant", realFoundationResolution.IsSuccess && realFoundationResolution.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.SelectionMode == "fallback-variant"));
Check("real profile falls back for RandomForeseer variant", realFoundationResolution.IsSuccess && realFoundationResolution.SelectedVariants.Any(v => v.ModId == "RandomForeseer" && v.SelectionMode == "fallback-variant"));
var historicalProfilePath = Path.Combine("docs", "reports", "phase0-canonical-input-profile-01131-current.json");
var historicalProfile = CanonicalInputProfileV1.FromJson(File.ReadAllText(historicalProfilePath));
var s1ProfilePath = Path.Combine("docs", "reports", "phase1-canonical-input-profile-01131-s1.json");
var s1Profile = CanonicalInputProfileV1.FromJson(File.ReadAllText(s1ProfilePath));
var activeProfile = s1Profile;
Check("S0 and S1 profiles retain distinct lineage", historicalProfile.Validate().Count == 0 && activeProfile.Validate().Count == 0 && historicalProfile.ProfileId != activeProfile.ProfileId && historicalProfile.ProfileDigest != activeProfile.ProfileDigest);
Check("S1 profile carries family/data/adapter lineage", s1Profile.Validate().Count == 0 && s1Profile.RuntimeFamilyId == "sts2-0.113.x" && s1Profile.DataProfileId == "sts2-data-0.113.1" && s1Profile.AdapterVersion == "native-run/0.113.x");
var currentSnapshotRoot = Path.Combine("local-mods", activeProfile.SnapshotId);
var currentSnapshotManifest = currentSnapshotRoot + ".manifest.json";
var currentCatalog = ModCatalogParser.Parse(currentSnapshotRoot, currentSnapshotManifest, activeProfile);
var runtimeEvidence = ModRuntimeCompatibilityEvidenceV1.Load(Path.Combine("docs", "reports", "mod-runtime-compatibility-01131.json"));
Check("runtime compatibility evidence covers the active catalog", runtimeEvidence.ValidateAgainstCatalog(currentCatalog, activeProfile).Count == 0 && runtimeEvidence.Observations.Count == activeProfile.DependencyClosure.Count);
Check("current 0.113.1 profile validates", activeProfile.Validate().Count == 0 && currentCatalog.Errors.Count == 0 && currentCatalog.Manifests.Any(m => m.ModId == "P3MakotoMod"));
Check("current catalog digest lineage is profile-bound", currentCatalog.ProfileId == activeProfile.ProfileId && currentCatalog.ProfileDigest == activeProfile.ProfileDigest && currentCatalog.Validate(activeProfile).Count == 0);
var currentFoundationResolution = DependencyResolver.Resolve(currentCatalog, realFoundationIds.Append("P3MakotoMod"), activeProfile);
Check("current profile closure includes P3MakotoMod without missing dependencies", currentFoundationResolution.DependencyClosure.Contains("P3MakotoMod") && currentFoundationResolution.Diagnostics.All(d => d.Code != ModCatalogErrorCode.DependencyMissing));
Check("current profile falls back for missing exact variants", currentFoundationResolution.IsSuccess && currentFoundationResolution.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.SelectionMode == "fallback-variant"));
var observedFoundationResolution = DependencyResolver.Resolve(currentCatalog, realFoundationIds.Append("P3MakotoMod"), activeProfile, runtimeEvidence);
Check("runtime evidence selects authorized family variants", observedFoundationResolution.IsSuccess && observedFoundationResolution.Diagnostics.Count == 0 &&
    observedFoundationResolution.SelectedVariants.Where(x => x.SelectionMode == "runtime-evidence").Select(x => x.ModId).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "RandomForeseer", "STS2-RitsuLib" }));
Check("runtime evidence preserves source variant identity", observedFoundationResolution.SelectedVariants.Any(x => x.ModId == "STS2-RitsuLib" && x.TargetGameVersion == "0.113.1" && x.SourceVariantTargetGameVersion == "0.113.0" && x.RelativeDirectory == "compat/0.113.0"));
var loadOnlyEvidence = runtimeEvidence with
{
    Observations = runtimeEvidence.Observations.Select(x => x.ModId == "STS2-RitsuLib"
        ? x with { Status = ModRuntimeCompatibilityObservation.LoadObserved, ParticipatedInCompletedRun = false }
        : x).ToArray()
};
var loadOnlyResolution = DependencyResolver.Resolve(currentCatalog, ["P3MakotoMod"], activeProfile, loadOnlyEvidence);
Check("load-only evidence falls back to nearest variant instead of blocking", loadOnlyResolution.IsSuccess && loadOnlyResolution.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.SelectionMode == "fallback-variant"));
var profileClosureResolution = DependencyResolver.Resolve(currentCatalog, activeProfile);
Check("profile closure resolver uses fallback for non-exact variants", profileClosureResolution.IsSuccess && profileClosureResolution.SelectedVariants.All(v => v.TargetGameVersion == activeProfile.TargetGameVersion));
var p3StaticIntake = P3MakotoStaticIntake.Build(currentSnapshotRoot, currentSnapshotManifest, activeProfile);
var p3StaticIntakeRepeat = P3MakotoStaticIntake.Build(currentSnapshotRoot, currentSnapshotManifest, activeProfile);
using var p3FixtureDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine("tests", "fixtures", "p3-intake", "p3-makoto-static-intake.json")));
var p3Fixture = p3FixtureDocument.RootElement;
var p3ExpectedIssues = p3Fixture.GetProperty("expectedStableIssues").EnumerateArray().Select(x => x.GetString()!).ToArray();
Check("P3 static intake binds the current profile and fixture Mod", p3StaticIntake.ModId == p3Fixture.GetProperty("modId").GetString() && p3StaticIntake.ModVersion == p3Fixture.GetProperty("modVersion").GetString() && p3StaticIntake.ProfileId == activeProfile.ProfileId && p3StaticIntake.ProfileDigest == activeProfile.ProfileDigest);
Check("P3 static intake discovers deterministic content identities", p3StaticIntake.ContentUnits.Count == 867 && p3StaticIntake.ContentUnits.Select(x => x.ContentUnitId).Distinct(StringComparer.Ordinal).Count() == 867 && p3StaticIntake.ContentUnits.Select(x => x.ContentUnitId).SequenceEqual(p3StaticIntake.ContentUnits.Select(x => x.ContentUnitId).OrderBy(x => x, StringComparer.Ordinal)));
Check("P3 static intake discovers deterministic PCK resource paths", p3StaticIntake.PckResourcePaths.Count == 3855 && p3StaticIntake.PckResourcePaths.SequenceEqual(p3StaticIntake.PckResourcePaths.OrderBy(x => x, StringComparer.Ordinal)));
Check("P3 static intake preserves source stop without blocking dependency fallback", p3StaticIntake.Outcome.ToString() == p3Fixture.GetProperty("expectedOutcome").GetString() && p3StaticIntake.Issues.Select(x => x.StableCode).SequenceEqual(["P3-INTAKE-SOURCE-UNSUPPORTED"]) && !p3StaticIntake.SourceVersionEvidence.IsKnown);
Check("P3 static intake honors all fixture boundary fields", p3StaticIntake.DependencyClosure.Contains(p3Fixture.GetProperty("expectedDependency").GetString()!, StringComparer.Ordinal) && p3Fixture.GetProperty("staticDiscoveryRequired").GetBoolean() && !p3StaticIntake.SatisfiesFlowGate && !p3StaticIntake.SatisfiesContentGate && !p3Fixture.GetProperty("flowGate").GetBoolean() && !p3Fixture.GetProperty("contentGate").GetBoolean() && p3StaticIntake.ContentUnits.All(x => x.LifecycleStatus == "Unrun"));
Check("P3 static intake validates and repeats deterministically", p3StaticIntake.Validate(activeProfile).Count == 0 && p3StaticIntake.ReportDigest == p3StaticIntakeRepeat.ReportDigest && p3StaticIntake.ContentUnits.Count == p3StaticIntakeRepeat.ContentUnits.Count);
var observedP3StaticIntake = P3MakotoStaticIntake.Build(currentSnapshotRoot, currentSnapshotManifest, activeProfile, runtimeEvidence);
Check("P3 runtime evidence clears source and variant preflight stops", observedP3StaticIntake.Issues.All(x => x.StableCode != "P3-INTAKE-SOURCE-UNSUPPORTED" && x.StableCode != "P3-INTAKE-DEPENDENCY-UNSUPPORTED"));
GodotApiDependencyPredictionChecks.Run(Check, activeProfile, currentSnapshotRoot, currentSnapshotManifest, p3StaticIntake, observedP3StaticIntake);
var p3Preflight = JsonSerializer.Deserialize<ModCompatibilityPreflightV1>(File.ReadAllText(Path.Combine(".build", "evidence", "phase6a", "p3-preflight-s1.json")), new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } })!;
var promotedP3Preflight = p3Preflight.PromoteRuntimeEvidence(runtimeEvidence, activeProfile);
Check("runtime evidence promotes only the explicit P3 directory/source stops", promotedP3Preflight is not null && promotedP3Preflight.Outcome == ModCompatibilityOutcomeV1.Ready && ModCompatibilityClassifierV1.CanContinue(promotedP3Preflight, activeProfile));
Check("assembly profile target accepts profile-driven build identity", AssemblyProfileTargetV1.Validate(activeProfile).Count == 0);
var assemblyRules = ModCompatibilityRuleSetV1.FromJson(File.ReadAllText(Path.Combine("tests", "fixtures", "stage3-assembly-rules.json"))).WithComputedDigest();
Check("assembly rule set validates source/target pair deterministically", assemblyRules.Validate(activeProfile).Count == 0 && assemblyRules.Rules.Count == 2 && assemblyRules.RuleSetDigest == assemblyRules.Normalize().WithComputedDigest().RuleSetDigest);
var rejectsRulePair = false;
try { ModCompatibilityRuleSetV1.Load(File.ReadAllText(Path.Combine("tests", "fixtures", "stage3-assembly-rules.json")), new AssemblyVersionPairV1("0.110.0", activeProfile.TargetGameVersion), activeProfile); }
catch (InvalidDataException) { rejectsRulePair = true; }
Check("assembly rule loader rejects a mismatched pair", rejectsRulePair);
var compatibilityTable = ModCompatibilityRuleTableV1.Load(File.ReadAllText(Path.Combine("tests", "fixtures", "mod-compatibility-rules-01131.json")), activeProfile);
Check("compatibility rule table covers all required rule kinds", compatibilityTable.Validate(activeProfile).Count == 0 && compatibilityTable.Rules.Select(x => x.Kind).Distinct().Count() == 7);
Check("compatibility rule table round-trip is deterministic", ModCompatibilityRuleTableV1.FromJson(compatibilityTable.ToJson()).ToJson() == compatibilityTable.ToJson());

var foundationEvidence = new FoundationSmokeEvidenceV1
{
    ProfileId = activeProfile.ProfileId,
    ProfileDigest = activeProfile.ProfileDigest,
    TargetGameVersion = activeProfile.TargetGameVersion,
    GameCommit = activeProfile.GameCommit,
    MainAssemblyHash = activeProfile.MainAssemblyHash,
    ModId = "BaseLib",
    TargetAssembly = "BaseLib",
    DependencyClosure = ["BaseLib"],
    LoadOrder = ["BaseLib"],
    AssemblyOwnership = [new FoundationAssemblyOwnershipV1("BaseLib", "BaseLib", "default", "snapshot/3737335127/BaseLib/BaseLib.dll")],
    MinimalAction = "model-registration-and-native-combat-boundary",
    Cleanup = new FoundationCleanupEvidenceV1(true, true, true, true, 0),
    Status = FoundationSmokeStatus.Pass,
    EvidencePath = ".build/runs/phase4-foundation/base-lib/foundation-fixture.json",
    InputDigest = new string('a', 64),
}.WithComputedDigest();
Check("foundation smoke evidence validates canonical seam", foundationEvidence.Validate(activeProfile).Count == 0);
Check("foundation smoke evidence round-trip is deterministic", FoundationSmokeEvidenceV1.FromJson(foundationEvidence.ToJson()).ToJson() == foundationEvidence.ToJson());
Check("foundation smoke evidence rejects missing ownership", foundationEvidence with { AssemblyOwnership = [] } is var missingOwnership && missingOwnership.Validate(activeProfile).Any(x => x.Contains("ownership", StringComparison.OrdinalIgnoreCase)));
Check("foundation smoke evidence rejects ownership that misses the target assembly", (foundationEvidence with
{
    AssemblyOwnership = [new FoundationAssemblyOwnershipV1("Other", "OtherMod", "default", "snapshot/other.dll")],
}).WithComputedDigest().Validate(activeProfile).Any(x => x.Contains("target assembly", StringComparison.OrdinalIgnoreCase)));
var unsupportedFoundation = foundationEvidence with
{
    Status = FoundationSmokeStatus.Unsupported,
    StableErrorCode = "FOUNDATION-VARIANT-001",
    ReproductionInput = "target=0.113.1;mod=STS2-RitsuLib;variant=compat/0.113.1",
    FollowUpScope = "capture exact 0.113.1 compatibility variant",
};
unsupportedFoundation = unsupportedFoundation.WithComputedDigest();
Check("non-pass foundation status carries reproducible stop", unsupportedFoundation.Validate(activeProfile).Count == 0);
Check("non-pass foundation status rejects missing stop evidence", (unsupportedFoundation with { EvidencePath = "" }).Validate(activeProfile).Any(x => x.Contains("evidence path", StringComparison.OrdinalIgnoreCase)));

var cacheRoot = Path.Combine(Path.GetTempPath(), "simulatorlab-stage3-" + Guid.NewGuid().ToString("N"));
var cacheSourcePath = Path.GetFullPath(Path.Combine("tests", "fixtures", "stage3-cache", "harmless-api-drift.source"));
var sourceBefore = File.ReadAllBytes(cacheSourcePath);
var cacheRequest = new RepairedCopyRequestV1
{
    ProfileId = activeProfile.ProfileId,
    ProfileDigest = activeProfile.ProfileDigest,
    ModId = "fixture-harmless-api-drift",
    SourcePath = cacheSourcePath,
    SourceLabel = "tests/fixtures/stage3-cache/harmless-api-drift.source",
    RuleId = "fixture-renamed-api",
};
using var harmlessFixtureDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine("tests", "fixtures", "stage3-cache", "harmless-api-drift.json")));
var harmlessFixture = harmlessFixtureDocument.RootElement;
var harmlessRule = new ModCompatibilityRuleV1(
    harmlessFixture.GetProperty("ruleId").GetString()!, "0.111.0", activeProfile.TargetGameVersion,
    ModCompatibilityIssueKindV1.RenamedApi,
    harmlessFixture.GetProperty("sourceToken").GetString()!, harmlessFixture.GetProperty("targetToken").GetString()!);
var harmlessRepair = ModCompatibilityRuleExecutorV1.ApplyUtf8Fixture(sourceBefore, harmlessRule);
Check("harmless API drift executor applies the fixture rename", harmlessRepair.IsSuccess && Encoding.UTF8.GetString(harmlessRepair.RepairedBytes!) == "new.api.member\n");
var cache = new RepairedCopyCacheV1(cacheRoot);
var cacheFirst = cache.Materialize(activeProfile, cacheRequest, bytes => ModCompatibilityRuleExecutorV1.ApplyUtf8Fixture(bytes, harmlessRule).RepairedBytes ?? throw new InvalidOperationException("fixture rule was not applied"));
var cacheReplay = cache.Materialize(activeProfile, cacheRequest, _ => throw new InvalidOperationException("cache replay must not invoke repair"));
var cacheLabelMismatch = cache.Materialize(activeProfile, cacheRequest with { SourceLabel = "changed-label" }, _ => throw new InvalidOperationException("mismatched cache must not invoke repair"));
var sourceAfter = File.ReadAllBytes(cacheSourcePath);
var repairedPath = cacheFirst.Artifact is null ? "" : Path.Combine(cacheRoot, cacheFirst.Artifact.RepairedRelativePath.Replace('/', Path.DirectorySeparatorChar));
Check("harmless API drift writes a repaired copy with source/repaired digests", cacheFirst.IsSuccess && cacheFirst.Artifact!.Validate().Count == 0 && cacheFirst.Artifact.SourceAssemblySha256 != cacheFirst.Artifact.RepairedAssemblySha256 && File.Exists(repairedPath));
Check("repaired-copy cache records recovery pointer and cache provenance", cacheFirst.IsSuccess && cacheFirst.Artifact!.CacheKey.Length == 64 && cacheFirst.Artifact.RecoveryPointer == cacheFirst.Artifact.RepairedRelativePath && cacheFirst.Artifact.SourceProvenance == "read-only-source/v1");
Check("repaired-copy cache replay is deterministic", cacheReplay.IsSuccess && cacheReplay.Artifact!.ReportDigest == cacheFirst.Artifact!.ReportDigest && cacheReplay.Errors.Count == 0);
Check("repaired-copy cache rejects provenance label mismatch", !cacheLabelMismatch.IsSuccess && cacheLabelMismatch.Errors.Any(x => x.Code == "CACHE-013"));
Check("repaired-copy cache preserves original bytes", sourceBefore.SequenceEqual(sourceAfter));
Directory.Delete(cacheRoot, recursive: true);

foreach (var unsupportedPath in Directory.GetFiles(Path.Combine("tests", "fixtures", "preflight-unsupported"), "*.json").OrderBy(x => x, StringComparer.Ordinal))
{
    using var unsupportedDocument = JsonDocument.Parse(File.ReadAllText(unsupportedPath));
    var unsupportedRoot = unsupportedDocument.RootElement;
    var fixtureId = unsupportedRoot.GetProperty("fixtureId").GetString()!;
    var kind = Enum.Parse<ModCompatibilityIssueKindV1>(unsupportedRoot.GetProperty("kind").GetString()!, ignoreCase: false);
    var issue = new ModCompatibilityIssueV1(
        fixtureId, kind, ModCompatibilityOutcomeV1.Unsupported,
        unsupportedRoot.GetProperty("member").GetString()!, unsupportedRoot.GetProperty("message").GetString()!,
        EvidenceRef: $"fixture/{fixtureId}",
        StableCode: unsupportedRoot.GetProperty("stableCode").GetString()!,
        ReproductionInput: unsupportedRoot.GetProperty("reproductionInput").GetString()!,
        EvidencePath: unsupportedRoot.GetProperty("evidencePath").GetString()!,
        FollowUpScope: unsupportedRoot.GetProperty("followUpScope").GetString()!);
    var unsupported = new ModCompatibilityPreflightV1
    {
        ProfileId = activeProfile.ProfileId,
        ProfileDigest = activeProfile.ProfileDigest,
        ModId = $"fixture-{fixtureId}",
        ModVersion = "0.1.0",
        SourceAssemblySha256 = new string('f', 64),
        Outcome = ModCompatibilityOutcomeV1.Unsupported,
        Issues = [issue],
        OriginalBytesPreserved = true,
    }.WithComputedDigest();
    Check($"unsupported fixture {fixtureId} has stable stop evidence", unsupported.Validate(activeProfile).Count == 0 && !unsupported.IsLoadable && !unsupported.SatisfiesFlowGate && !unsupported.SatisfiesContentGate && unsupported.Issues.Single().StableCode.StartsWith("PREFLIGHT-", StringComparison.Ordinal));
}
var mismatchedRun = realProfileRun with { TargetGameVersion = "0.113.0" };
Check("canonical input target mismatch is rejected", mismatchedRun.Validate(realProfile).Any(x => x.Contains("target game version", StringComparison.OrdinalIgnoreCase)));
var customSeedRun = realProfileRun with { Seed = "CUSTOM-SEED" };
Check("canonical input allows arbitrary seed", customSeedRun.Validate(realProfile).Count == 0);
var preflight = new ModCompatibilityPreflightV1
{
    ProfileId = profile.ProfileId,
    ProfileDigest = profile.ProfileDigest,
    ModId = "fixture-independent-drift",
    ModVersion = "0.10.0",
    SourceAssemblySha256 = new string('d', 64),
    RepairedAssemblySha256 = new string('e', 64),
    Outcome = ModCompatibilityOutcomeV1.Repaired,
    Rules = [new("api-0113-merchant", "0.111.0", "0.113.1", ModCompatibilityIssueKindV1.RenamedApi, "CardSelection.old", "CardSelection.new", "fixture/independent-drift")],
    Issues = [],
    OriginalBytesPreserved = true,
}.WithComputedDigest();
Check("profile-bound compatibility preflight validates", preflight.Validate(profile).Count == 0 && preflight.IsLoadable);
Check("compatibility preflight accepts any valid profile target version", AssemblyProfileTargetV1.Validate(profile with { TargetGameVersion = "0.113.0" }).Count == 0);
Check("repaired compatibility preflight requires explicit rule identities", (preflight with { Rules = [] }).Validate(profile).Any(x => x.Contains("explicit rule identities", StringComparison.OrdinalIgnoreCase)));
Check("compatibility preflight rejects unresolved promotion", (preflight with
{
    Outcome = ModCompatibilityOutcomeV1.Ready,
    RepairedAssemblySha256 = null,
    Issues = [new("unsupported-transpiler", ModCompatibilityIssueKindV1.Transpiler, ModCompatibilityOutcomeV1.Unsupported, "old.il", "old IL layout is not safely portable")],
}).Validate(profile).Any(x => x.Contains("successful compatibility outcome", StringComparison.Ordinal)));
var nullCollectionsFailClosed = true;
try { _ = (preflight with { Rules = null!, Issues = null! }).Validate(profile); _ = new ModCompatibilityRuleSetV1 { Rules = null! }.Normalize(); }
catch (NullReferenceException) { nullCollectionsFailClosed = false; }
Check("compatibility preflight null collections fail closed", nullCollectionsFailClosed);
Check("compatibility preflight keeps original bytes", preflight.OriginalBytesPreserved && preflight.SourceAssemblySha256 != preflight.RepairedAssemblySha256);
var watcherManifest = currentCatalog.Manifests.Single(x => x.ModId == "BaseLib");
var watcherAssemblyDigest = watcherManifest.PackageFiles
    .Where(x => x.RelativePath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
    .Select(x => x.Sha256)
    .FirstOrDefault(x => x.Length == 64 && x.All(Uri.IsHexDigit)) ?? "";
var catalogBoundPreflight = preflight with
{
    ProfileId = activeProfile.ProfileId,
    ProfileDigest = activeProfile.ProfileDigest,
    ModId = watcherManifest.ModId,
    ModVersion = watcherManifest.Version,
    SourceAssemblySha256 = watcherAssemblyDigest,
    RepairedAssemblySha256 = null,
    Outcome = ModCompatibilityOutcomeV1.Ready,
    Rules = [],
    ReportDigest = "",
};
catalogBoundPreflight = catalogBoundPreflight.WithComputedDigest();
Check("compatibility preflight binds catalog Mod identity", catalogBoundPreflight.ValidateAgainstCatalog(currentCatalog, activeProfile).Count == 0);
var catalogSourceDrift = catalogBoundPreflight with { SourceAssemblySha256 = new string('f', 64) };
Check("compatibility preflight does not block on assembly digest drift", catalogSourceDrift.ValidateAgainstCatalog(currentCatalog, activeProfile).Count == 0);
var measurement = new RunMeasurementV1
{
    Provenance = new RunMeasurementProvenanceV1
    {
        GameVersion = "0.111.0", GameCommit = "41cef1ea", SourceRevision = "fixture-source",
        BuildId = "fixture-build", BuildManifestSha256 = new string('a', 64), InputDigest = new string('b', 64),
        Seed = "fixture-seed", Scenario = "core-fork", Observation = "detailed", DegreeOfParallelism = 1, RunOrder = 0,
    },
    Scopes = [
        new RunMeasurementScopeV1 { Name = "startup", Kind = "inclusive", OverlapGroup = "process", WallMilliseconds = 1 },
        new RunMeasurementScopeV1 { Name = "fork", Kind = "exclusive", OverlapGroup = "core", WallMilliseconds = 2 },
    ],
    Metrics = new RunMeasurementMetricsV1 { ProcessCpuMilliseconds = 3, PeakWorkingSetBytes = 4, AllocatedBytes = 5, ConfirmedActions = 2, Queries = 1, ExpandedNodes = 4, Candidates = 8, EvidenceBytes = 16 },
    Correctness = new RunMeasurementCorrectnessV1 { ActionDigest = "actions", Terminal = "Death", StateDigest = "state", RngDigest = "rng", TraceDigest = "trace", ParentDigest = "parent", ParentBranchUnchanged = true },
    Statistics = new RunMeasurementStatisticsV1 { PairId = "pair-1", Variant = "baseline", RepetitionCount = 3, Interleaving = "A-B-A-B", PairedMedianWallReduction = 0, Bootstrap95Lower = -0.1, Bootstrap95Upper = 0.1 },
};
Check("benchmark measurement contract accepts complete provenance", measurement.Validate().Count == 0);
Check("benchmark measurement normalizes per action/query/node", measurement.Metrics.PerAction(10) == 5 && measurement.Metrics.PerQuery(10) == 10 && measurement.Metrics.PerExpandedNode(8) == 2);
Check("benchmark measurement rejects missing parent proof", (measurement with { Correctness = measurement.Correctness with { ParentBranchUnchanged = false } }).Validate().Any(x => x.Contains("parent-branch", StringComparison.Ordinal)));
Check("benchmark measurement rejects duplicate scope names", (measurement with { Scopes = [measurement.Scopes[0], measurement.Scopes[0]] }).Validate().Any(x => x.Contains("scope names", StringComparison.Ordinal)));
Check("benchmark measurement accepts different game commit", (measurement with { Provenance = measurement.Provenance with { GameCommit = "0.114.0-commit" } }).Validate().Count == 0);
var searchTelemetry = new SearchQueryTelemetryV1
{
    Query = 1, RootDigest = new string('c', 64), DegreeOfParallelism = 1,
    WallMilliseconds = 3, CpuMilliseconds = 2, AllocatedBytes = 128,
    ExpandedNodes = 4, Candidates = 8, CancellationReason = SearchCancellationReasonV1.Completed,
    StopReason = "none", Members = [new SearchMemberTelemetryV1
    {
        Member = "PrimaryBeam", Calls = 2, WallMilliseconds = 1, CpuMilliseconds = 1,
        AllocatedBytes = 64, ExpandedNodes = 4, Candidates = 8,
        CancellationReason = SearchCancellationReasonV1.Completed,
    }],
    ActionDigest = "actions", StateDigest = "state", RngDigest = "rng", ParentDigest = "parent", ParentBranchUnchanged = true,
};
Check("search telemetry accepts unified query/member record", searchTelemetry.Validate().Count == 0);
Check("search telemetry accepts DOP4 evidence", (searchTelemetry with { DegreeOfParallelism = 4 }).Validate().Count == 0);
Check("search telemetry rejects unknown cancellation reason", (searchTelemetry with { CancellationReason = "mystery" }).Validate().Any(x => x.Contains("cancellation", StringComparison.OrdinalIgnoreCase)));
Check("search telemetry rejects missing parent proof", (searchTelemetry with { ParentBranchUnchanged = false }).Validate().Any(x => x.Contains("parent", StringComparison.OrdinalIgnoreCase)));
Check("search telemetry rejects duplicate member names", (searchTelemetry with { Members = [searchTelemetry.Members[0], searchTelemetry.Members[0]] }).Validate().Any(x => x.Contains("Member telemetry names", StringComparison.Ordinal)));
Check("complete exact capture accepted", CombatCaptureValidator.ValidateExactReady(root).IsExactReady);

var fork = root.Fork();
fork.Piles.Single(x => x.Kind == PileKind.Hand).CardInstanceIds.Add("fork-only");
fork.Cards.Single(x => x.InstanceId == "hand-strike").DynamicVars["Damage"] = 99;
fork.Combatants.Single(x => x.IsPlayer).Resources!.Counters["burn"] = 4;
Check("fork pile isolation", root.Piles.Single(x => x.Kind == PileKind.Hand).CardInstanceIds.SequenceEqual(["hand-strike"]));
Check("fork dynamic-var isolation", root.Cards.Single(x => x.InstanceId == "hand-strike").DynamicVars["Damage"] == 6);
Check("fork nested custom-state isolation", root.Combatants.Single(x => x.IsPlayer).Resources!.Counters["burn"] == 0);
var snapshot = CombatSnapshots.Read(root);
snapshot.Piles.Single(x => x.Kind == PileKind.Hand).CardInstanceIds.Clear();
Check("read snapshot is detached", root.Piles.Single(x => x.Kind == PileKind.Hand).CardInstanceIds.SequenceEqual(["hand-strike"]));

var observation = CombatObservationProjector.Project(root);
var observedJson = JsonSerializer.Serialize(observation, ProtocolJson.Options);
Check("player view hides draw identity", !observedJson.Contains("draw-secret", StringComparison.Ordinal));
Check("player view hides RNG state", !observedJson.Contains("fixture-xoshiro", StringComparison.Ordinal) && !observedJson.Contains("0123456789abcdef", StringComparison.Ordinal));
Check("player view keeps draw count", observation.DrawPileCount == 1);

var jsonA = JsonDocument.Parse("{\"a\":1,\"nested\":{\"x\":2,\"y\":3}}").RootElement.Clone();
var jsonB = JsonDocument.Parse("{\"nested\":{\"y\":3,\"x\":2},\"a\":1}").RootElement.Clone();
var payloadA = root with { Extensions = [new ModelExtensionStateV1 { ModId = "fixture", TypeId = "state", SchemaVersion = 1, Payload = jsonA, HasForkAdapter = true }] };
var payloadB = root with { Extensions = [new ModelExtensionStateV1 { ModId = "fixture", TypeId = "state", SchemaVersion = 1, Payload = jsonB, HasForkAdapter = true }] };
Check("canonical digest ignores JSON object key order", StateDigest.Compute(payloadA) == StateDigest.Compute(payloadB));
var reorderedPile = root.Fork();
reorderedPile.Piles.Single(x => x.Kind == PileKind.Draw).CardInstanceIds.Add("another-draw-card");
Check("digest includes ordered combat state", StateDigest.Compute(root) != StateDigest.Compute(reorderedPile));

var missingStream = root with { RandomStreams = root.RandomStreams.Where(x => x.Stream != CombatRngStream.Niche).ToList() };
Check("missing RNG stream rejects exact replay", !CombatCaptureValidator.ValidateExactReady(missingStream).IsExactReady);
var unknownEffect = root with { Gaps = [new PredictionGapV1 { EffectId = "MOD_EFFECT_1", SourceModelId = "mod-card", Reason = "no adapter", Impact = GapImpact.CombatOutcome }] };
Check("unmodeled gameplay gap rejects exact replay", !CombatCaptureValidator.ValidateExactReady(unknownEffect).IsExactReady);

var digest = StateDigest.Compute(root);
var trace = new CombatTraceV1
{
    Header = root.Header with { Mods = root.Header.Mods.ToList() },
    RootStateDigest = digest,
    Steps =
    [
        new CombatTraceStepV1(digest, new CombatActionV1 { Kind = CombatActionKind.PlayCard, CardInstanceId = "hand-strike", TargetCombatantId = "monster-001" }, new string('a', 64), []),
    ],
};
Check("consistent action trace validates", CombatTraceValidator.Validate(root, trace).Count == 0);
var brokenTrace = trace with { Steps = [trace.Steps[0] with { BeforeStateDigest = new string('b', 64) }] };
Check("trace discontinuity is reported", CombatTraceValidator.Validate(root, brokenTrace).Any(x => x.Contains("does not continue", StringComparison.Ordinal)));

var hostCall = HostProbeActionBridge.TryCreateManualPlayCall(root,
    new CombatActionV1 { Kind = CombatActionKind.PlayCard, CardInstanceId = "hand-strike", TargetCombatantId = "monster-001" },
    "live-token-001");
Check("HostProbe bridge maps card and target to captured order", hostCall.IsSupported && hostCall.Call is { HandIndex: 0, EnemyIndex: 0, ExpectedHostToken: "live-token-001" });
var staleOrUnsupported = HostProbeActionBridge.TryCreateManualPlayCall(root,
    new CombatActionV1 { Kind = CombatActionKind.PlayCard, CardInstanceId = "draw-secret" },
    "live-token-001");
Check("HostProbe bridge rejects a card outside the hand", !staleOrUnsupported.IsSupported && staleOrUnsupported.Call is null);
var unknownTargetRoot = root with
{
    Cards = root.Cards.Select(x => x.InstanceId == "hand-strike" ? x with { TargetType = "RandomEnemy" } : x).ToList(),
};
var unknownTarget = HostProbeActionBridge.TryCreateManualPlayCall(unknownTargetRoot,
    new CombatActionV1 { Kind = CombatActionKind.PlayCard, CardInstanceId = "hand-strike", TargetCombatantId = "monster-001" },
    "live-token-001");
Check("HostProbe bridge refuses unknown targeting semantics", !unknownTarget.IsSupported && unknownTarget.Call is null);

var sameObservation = CombatObservationComparer.Compare(observation, observation with { Hand = observation.Hand.ToList() });
Check("observation replay comparison accepts identical visible state", sameObservation.IsMatch && sameObservation.MismatchedFields.Count == 0);
var changedObservation = CombatObservationComparer.Compare(observation, observation with { DrawPileCount = observation.DrawPileCount + 1 });
Check("observation replay comparison reports field-level drift", !changedObservation.IsMatch && changedObservation.MismatchedFields.SequenceEqual(["drawPileCount"]));

var caseFile = new CombatCaseFileV1 { Root = root, Trace = trace };
var caseJson = CombatCaseImporter.Write(caseFile);
var importedCase = CombatCaseImporter.Read(caseJson);
Check("combat case round-trips strict root and trace schema", importedCase.IsValid && importedCase.CaseFile?.Trace?.Steps.Count == 1);
var unknownFieldCase = caseJson.Replace("\"combatId\":\"combat-001\"", "\"combatId\":\"combat-001\",\"unexpectedField\":true", StringComparison.Ordinal);
Check("combat case importer rejects unknown fields", !CombatCaseImporter.Read(unknownFieldCase).IsValid);
var wrongCaseVersion = caseJson.Replace("combat-case-file/v1", "combat-case-file/v9", StringComparison.Ordinal);
Check("combat case importer rejects unknown schema versions", !CombatCaseImporter.Read(wrongCaseVersion).IsValid);

var rootStamp = NativeGameDifferentialImporter.Stamp("native root fixture");
var afterStamp = NativeGameDifferentialImporter.Stamp("after strike fixture");
var nativeFixture = new NativeGameActionDifferentialFileV1
{
    CaptureMethod = "fixture-only",
    ScenarioId = "fixture/ironclad-strike",
    CharacterModelId = "IRONCLAD",
    EncounterModelId = "FUZZY_WURM_CRAWLER_WEAK",
    TargetCombatantId = "enemy-001",
    TestMode = true,
    SteamInitialized = false,
    SaveStore = "Fixture.MemorySaveStore",
    MyModLoaded = false,
    UsesPresentationClockShim = true,
    Action = new CombatActionV1
    {
        Kind = CombatActionKind.PlayCard,
        CardInstanceId = "hand:2:STRIKE_IRONCLAD",
        CardHandIndex = 2,
        TargetCombatantId = "enemy-001",
    },
    NativeRoot = rootStamp,
    SimulatorRoot = rootStamp,
    SimulatorAfter = afterStamp,
    NativeAfter = afterStamp,
};
var nativeFixtureJson = NativeGameDifferentialImporter.Write(nativeFixture);
var importedNativeFixture = NativeGameDifferentialImporter.Read(nativeFixtureJson);
Check("native differential schema round-trips full state stamps", importedNativeFixture.IsValid);
var divergentNativeFixture = nativeFixture with { NativeAfter = NativeGameDifferentialImporter.Stamp("native differs") };
Check("native differential importer rejects post-action state drift", !NativeGameDifferentialImporter.Read(NativeGameDifferentialImporter.Write(divergentNativeFixture)).IsValid);
var invalidNativeHandIndex = nativeFixture with { Action = nativeFixture.Action with { CardHandIndex = -1 } };
Check("native differential importer rejects an invalid hand index", !NativeGameDifferentialImporter.Read(NativeGameDifferentialImporter.Write(invalidNativeHandIndex)).IsValid);
var unknownNativeField = nativeFixtureJson.Replace("\"targetCombatantId\": \"enemy-001\"", "\"targetCombatantId\": \"enemy-001\", \"unexpectedField\": true", StringComparison.Ordinal);
Check("native differential importer rejects unknown fields", !NativeGameDifferentialImporter.Read(unknownNativeField).IsValid);

var progressRoot = RunProgressStateV1.AfterCombat(
    RunCombatOutcomeV1.Victory,
    "0,0",
    [
        new RunRewardOfferV1 { RewardId = "gold", Kind = "Gold" },
        new RunRewardOfferV1 { RewardId = "card", Kind = "Card", ChoiceIds = ["STRIKE", "DEFEND"] },
    ],
    canSkipPendingRewards: true,
    [
        new RunRouteNodeV1 { NodeId = "0,0", Column = 0, Row = 0, MapPointType = "Monster", ChildNodeIds = ["0,1", "1,1"] },
        new RunRouteNodeV1 { NodeId = "0,1", Column = 0, Row = 1, MapPointType = "Unknown", ResolvedRoomType = "Event" },
        new RunRouteNodeV1 { NodeId = "1,1", Column = 1, Row = 1, MapPointType = "Monster", ResolvedRoomType = "Monster" },
    ]);
Check("defeat cannot enter victory rewards", RejectsRunAction(() => RunProgressRulesV1.Apply(
    progressRoot with { Outcome = RunCombatOutcomeV1.Defeat }, new RunProgressActionV1 { Kind = RunProgressActionKindV1.BeginRewards })));
var progress = RunProgressRulesV1.Apply(progressRoot, new RunProgressActionV1 { Kind = RunProgressActionKindV1.BeginRewards });
Check("victory opens the reward selection phase", progress.Phase == RunProgressPhaseV1.Rewards);
Check("pending rewards block route transition", RejectsRunAction(() => RunProgressRulesV1.Apply(progress,
    new RunProgressActionV1 { Kind = RunProgressActionKindV1.ProceedToRoute })));
Check("card reward requires an offered choice", RejectsRunAction(() => RunProgressRulesV1.Apply(progress,
    new RunProgressActionV1 { Kind = RunProgressActionKindV1.SelectReward, RewardId = "card", ChoiceId = "BASH" })));
progress = RunProgressRulesV1.Apply(progress, new RunProgressActionV1 { Kind = RunProgressActionKindV1.SelectReward, RewardId = "gold" });
progress = RunProgressRulesV1.Apply(progress, new RunProgressActionV1 { Kind = RunProgressActionKindV1.SkipPendingRewards });
Check("reward set records selected and skipped rewards", progress.Rewards[0].Disposition == RunRewardDispositionV1.Selected
    && progress.Rewards[1].Disposition == RunRewardDispositionV1.Skipped);
progress = RunProgressRulesV1.Apply(progress, new RunProgressActionV1 { Kind = RunProgressActionKindV1.ProceedToRoute });
Check("route exposes only current node children", progress.Phase == RunProgressPhaseV1.Route
    && progress.LegalNextNodeIds.SequenceEqual(["0,1", "1,1"]));
Check("route rejects a non-child node", RejectsRunAction(() => RunProgressRulesV1.Apply(progress,
    new RunProgressActionV1 { Kind = RunProgressActionKindV1.EnterNode, NodeId = "9,9" })));
var unresolvedUnknown = progress with
{
    RouteNodes = progress.RouteNodes.Select(node => node.NodeId == "0,1" ? node with { ResolvedRoomType = null } : node).ToList(),
};
Check("unknown map point needs a game-resolved room type", RejectsRunAction(() => RunProgressRulesV1.Apply(unresolvedUnknown,
    new RunProgressActionV1 { Kind = RunProgressActionKindV1.EnterNode, NodeId = "0,1" })));
progress = RunProgressRulesV1.Apply(progress, new RunProgressActionV1 { Kind = RunProgressActionKindV1.EnterNode, NodeId = "0,1" });
Check("legal child entry completes minimum run loop", progress.Phase == RunProgressPhaseV1.NodeEntered
    && progress.CurrentNodeId == "0,1" && progress.EnteredNodeId == "0,1");
Check("reward choice lists remain detached across transitions", progressRoot.Rewards[1].ChoiceIds.SequenceEqual(["STRIKE", "DEFEND"]));

var deathResult = new ValidationOutcomeV1 { CaseId="death", ReasonCode="native-pending-loss", NativeOutcome=NativeOutcome.Death,
    SimulatorOutcome=NativeOutcome.Death, Comparison=ComparisonOutcome.Exact, Coverage=CoverageOutcome.Complete,
    StopReason=ValidationStop.Completed, VerificationPassed=true };
Check("matched actual death is valid independently of victory", deathResult.Validate().Count==0);
Check("predicted death is not actual death", (deathResult with {NativeOutcome=NativeOutcome.Unknown}).Validate().Count>0);
Check("mismatch cannot become a successful verification", (deathResult with {Comparison=ComparisonOutcome.Mismatch}).Validate().Count>0);
Check("exact prefix cannot complete unsupported coverage", (deathResult with {Coverage=CoverageOutcome.Unsupported}).Validate().Count>0);
Check("unsupported requires a coverage gap", (deathResult with {StopReason=ValidationStop.Unsupported}).Validate().Count>0);
foreach(var reason in Enum.GetValues<ValidationStop>())
{
    var value=new ValidationOutcomeV1 {CaseId="reason-contract",ReasonCode=reason.ToString(),StopReason=reason,
        Coverage=reason==ValidationStop.Unsupported?CoverageOutcome.Unsupported:CoverageOutcome.NotRun,
        Comparison=reason==ValidationStop.DifferentialMismatch?ComparisonOutcome.Mismatch:ComparisonOutcome.NotCompared};
    var roundtrip=JsonSerializer.Deserialize<ValidationOutcomeV1>(JsonSerializer.Serialize(value))!;
    Check($"outcome classification preserves {reason}",roundtrip.StopReason==reason);
}
Check("decision budget stops before another query",new DecisionBounds(1).Reached(1,1,0)=="decision-limit");
Check("turn budget stops after declared turn",new DecisionBounds(MaxTurns:1).Reached(0,2,0)=="turn-limit");
Check("elapsed boundary is inclusive",new DecisionBounds(ElapsedSeconds:1).Reached(0,1,1)=="elapsed-limit");
Check("elapsed boundary permits earlier query",new DecisionBounds(ElapsedSeconds:1).Reached(0,1,0.99)==null);
Check("independent shield base has five block without mana",EleanorV041Contracts.ManaShield(false,0)==(1,0,5));
Check("independent shield upgraded has thirteen block with mana",EleanorV041Contracts.ManaShield(true,2)==(1,1,13));
Check("independent contract rejects shared wrong observed block",EleanorV041Contracts.ManaShield(true,1).Block!=12);
Check("budget with no candidate retains budget reason",QueryDisposition.Stop(false,true,0)==ValidationStop.BudgetExceeded);
Check("empty result without budget is not unsupported",QueryDisposition.Stop(false,false,0)==ValidationStop.NoCandidate);
Check("known gap remains unsupported",QueryDisposition.Stop(true,false,0)==ValidationStop.Unsupported);
Check("candidate can proceed without a stop",QueryDisposition.Stop(false,false,1)==null);
foreach(var reason in Enum.GetValues<ValidationStop>().Where(r=>r!=ValidationStop.Completed))
    Check($"typed stop survives outer status mapping: {reason}",ValidationOutcomeV1.FromStatus("mapping",ValidationOutcomeV1.StatusForStop(reason)).StopReason==reason);
var confirmedStep=JsonSerializer.SerializeToElement(new {nativeAccepted=true,simulatedAccepted=true,exactStateMatch=true,parentBranchUnchanged=true,nativeContinuation="same",simulatorContinuation="same"});
JsonElement BoundaryFixture(string status="boundary",int count=1) => JsonSerializer.SerializeToElement(new {status,stopReason="controlled fixture",steps=Enumerable.Repeat(confirmedStep,count),
    outcome=new ValidationOutcomeV1 {CaseId="fixture",ReasonCode=status,NativeOutcome=status=="passed"?NativeOutcome.Victory:NativeOutcome.Ongoing,SimulatorOutcome=status=="passed"?NativeOutcome.Victory:NativeOutcome.Ongoing,
        Comparison=status=="differential-mismatch"?ComparisonOutcome.Mismatch:ComparisonOutcome.Exact,Coverage=status=="unsupported"?CoverageOutcome.Unsupported:CoverageOutcome.Complete,StopReason=ValidationOutcomeV1.FromStatus("fixture",status).StopReason,
        VerificationPassed=status is "boundary" or "passed",ConfirmedActions=count}});
ReplayVerification.RequireBoundary(BoundaryFixture(),1);
Check("real boundary gate accepts one confirmed step",true);
foreach(var bad in new[]{BoundaryFixture("boundary",0),BoundaryFixture("engine-error"),BoundaryFixture("unsupported"),BoundaryFixture("invalid-action"),BoundaryFixture("differential-mismatch")})
{
    bool rejected=false;try{ReplayVerification.RequireBoundary(bad,1);}catch(ValidationStopException ex){rejected=ex.Reason==(bad.GetProperty("status").GetString()=="boundary"?ValidationStop.DifferentialMismatch:ReplayVerification.Outcome(bad).StopReason);}
    Check("boundary gate rejects empty or failed inner replay: "+bad.GetProperty("status").GetString(),rejected);
}
var nine=Enumerable.Repeat(BoundaryFixture(),9).ToArray();
Check("aggregate keeps nine confirmed actions",ReplayVerification.Aggregate("second-battle",nine,"budget-exceeded","decision-limit").ConfirmedActions==9);
var interruptedPrefix=ReplayVerification.Aggregate("second-battle",nine.Take(2).ToArray(),"engine-error","injected query fault");
Check("query failure retains two confirmed actions and uncertain current states",interruptedPrefix.ConfirmedActions==2&&interruptedPrefix.NativeOutcome==NativeOutcome.Unknown&&interruptedPrefix.SimulatorOutcome==NativeOutcome.Unknown&&interruptedPrefix.ExecutionState=="OutcomeUncertain");
var lastVictory=BoundaryFixture("passed");
Check("last chunk does not replace cumulative action count",ReplayVerification.Aggregate("second-battle",nine.Take(8).Append(lastVictory).ToArray(),"passed",null).ConfirmedActions==9);
var nativeSlice=new NativeRunResultV1{Terminal=NativeRunTerminal.Ongoing,Stop=NativeRunStop.SliceBoundary,Dispatched=5,Confirmed=5,DataComplete=true,LastBoundary="next-combat"};
Check("native-only slice has no invented simulator outcome",nativeSlice.Validate().Count==0&&nativeSlice.ExitCode==0&&nativeSlice.Comparison==ComparisonOutcome.NotCompared);
Check("battle victory is not a complete run",(nativeSlice with{Stop=NativeRunStop.Completed}).ExitCode==1);
Check("empty slice cannot pass",(nativeSlice with{Dispatched=0,Confirmed=0}).ExitCode==1);
Check("native data gap cannot pass",(nativeSlice with{DataComplete=false}).ExitCode==1);
Check("native pending dispatch cannot pass",(nativeSlice with{Dispatched=6}).ExitCode==1);
Check("native mismatch cannot pass",(nativeSlice with{Comparison=ComparisonOutcome.Mismatch}).ExitCode==1);
Check("native death is valid without fake simulation",(nativeSlice with{Stop=NativeRunStop.Completed,Terminal=NativeRunTerminal.Death}).ExitCode==0);
Check("native budget is noncompletion",(nativeSlice with{Stop=NativeRunStop.BudgetExceeded}).ExitCode==3);
Check("native unsupported retains own exit",(nativeSlice with{Stop=NativeRunStop.Unsupported}).ExitCode==2);
Check("native unknown result fails closed",(nativeSlice with{Stop=(NativeRunStop)999}).ExitCode==1);
object source=new();
var nativeTicket=new NativeDecisionTicket(source,1,"state-a","PlayCard");
nativeTicket.Consume(source,1,"state-a","PlayCard");
Check("native ticket one-use",RejectsRunAction(()=>nativeTicket.Consume(source,1,"state-a","PlayCard")));
Check("native action equality ignores only JSON formatting",NativeDecisionTicket.SameActionJson("{\"kind\":\"EndTurn\"}","{ \"kind\": \"EndTurn\" }"));
Check("native action equality rejects additional fields",!NativeDecisionTicket.SameActionJson("{\"kind\":\"EndTurn\"}","{\"kind\":\"EndTurn\",\"NestedChoices\":[0]}"));
foreach(var invalid in new Action[]{()=>new NativeDecisionTicket(source,1,"state-a","PlayCard").Consume(new object(),1,"state-a","PlayCard"),()=>new NativeDecisionTicket(source,1,"state-a","PlayCard").Consume(source,2,"state-a","PlayCard"),()=>new NativeDecisionTicket(source,1,"state-a","PlayCard").Consume(source,1,"state-b","PlayCard"),()=>new NativeDecisionTicket(source,1,"state-a","PlayCard").Consume(source,1,"state-a","EndTurn")})
    Check("native ticket rejects source/sequence/state/action mismatch",RejectsRunAction(invalid));
var snapshotRoot = Path.GetFullPath("local-mods/workshop-snapshot-20261106-163352");
var snapshotManifest = snapshotRoot + ".manifest.json";
var modCatalogA = ModCatalogParser.Parse(snapshotRoot, snapshotManifest);
var modCatalogB = ModCatalogParser.Parse(snapshotRoot, snapshotManifest);
Check("mod catalog discovers 21 sources and 24 manifests", modCatalogA.Sources.Count == 21 && modCatalogA.Manifests.Count == 24 && modCatalogA.Errors.Count == 0);
Check("mod catalog fixes target game version", modCatalogA.TargetGameVersion == "0.111.0");
Check("mod catalog recognizes BaseLib RitsuLib MinionLib Watcher", new[] { "BaseLib", "STS2-RitsuLib", "MinionLib", "Watcher" }.All(id => modCatalogA.Manifests.Any(m => m.ModId == id)));
Check("mod catalog selects all RitsuLib compatibility directories", modCatalogA.Manifests.Single(m => m.ModId == "STS2-RitsuLib").CompatibilityVariants.Select(v => v.TargetGameVersion).SequenceEqual(new[] { "0.107.1", "0.109.0", "0.110.0", "0.111.0" }));
Check("mod catalog recognizes YukiMakoto exact target variant", modCatalogA.Manifests.Single(m => m.ModId == "YukiMakoto").CompatibilityVariants.Any(v => v.TargetGameVersion == "0.111.0"));
var historicalRitsuEvidence = modCatalogA.Manifests.Single(m => m.ModId == "STS2-RitsuLib").SourceVersionEvidence;
Check("catalog source evidence keeps ambiguous compat targets Unsupported", historicalRitsuEvidence.Kind == ModSourceVersionEvidence.CompatTargetKind && !historicalRitsuEvidence.IsKnown && historicalRitsuEvidence.StableCode == ModSourceVersionEvidence.UnsupportedCode);
Check("catalog exposes unknown source as stable Unsupported diagnostic", !modCatalogA.HasCompleteSourceVersionEvidence && modCatalogA.SourceVersionDiagnostics.All(e => e.Code == ModCatalogErrorCode.UnsupportedVersion));
Check("mod catalog repeat parse is deterministic", modCatalogA.ModelSummary == modCatalogB.ModelSummary && modCatalogA.InputHash == modCatalogB.InputHash && modCatalogA.Errors.Select(e => e.ToString()).SequenceEqual(modCatalogB.Errors.Select(e => e.ToString())));
var dependencyResolution = DependencyResolver.Resolve(modCatalogA);
Check("dependency resolver closes BaseLib RitsuLib MinionLib", new[] { "BaseLib", "STS2-RitsuLib", "MinionLib" }.All(dependencyResolution.DependencyClosure.Contains));
Check("dependency resolver selects exact RitsuLib and YukiMakoto variants", dependencyResolution.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.RelativeDirectory == "compat/0.111.0") && dependencyResolution.SelectedVariants.Any(v => v.ModId == "YukiMakoto" && v.RelativeDirectory == "lib/0.111.0"));
var loadOrder = dependencyResolution.LoadOrder.ToList();
Check("dependency resolver keeps dependency before dependent", loadOrder.IndexOf("BaseLib") < loadOrder.IndexOf("Watcher") && loadOrder.IndexOf("STS2-RitsuLib") < loadOrder.IndexOf("YukiMakoto"));
Check("dependency resolver reports no errors for required graph", dependencyResolution.IsSuccess);
var watcher = modCatalogA.Manifests.Single(m => m.ModId == "Watcher");
var missingWatcher = watcher with { Dependencies = [new ModDependency("NoSuchMod", null, null)] };
var missingCatalog = modCatalogA with { Manifests = modCatalogA.Manifests.Select(m => m.ModId == "Watcher" ? missingWatcher : m).ToList() };
Check("dependency resolver reports missing dependency", DependencyResolver.Resolve(missingCatalog, ["Watcher"]).Diagnostics.Any(d => d.Code == ModCatalogErrorCode.DependencyMissing));
var cycleBase = modCatalogA.Manifests.Single(m => m.ModId == "BaseLib");
var cycleCatalog = modCatalogA with { Manifests = modCatalogA.Manifests.Select(m => m.ModId == "BaseLib" ? cycleBase with { Dependencies = [new ModDependency("Watcher", null, null)] } : m).ToList() };
var cycleResolution = DependencyResolver.Resolve(cycleCatalog, ["Watcher"]);
Check("dependency resolver reports cycle as runtime failure", cycleResolution.Cycles.Count > 0 && cycleResolution.Diagnostics.Any(d => d.Code == ModCatalogErrorCode.RuntimeFailure));
var minimumCatalog = modCatalogA with { Manifests = modCatalogA.Manifests.Select(m => m.ModId == "Watcher" ? watcher with { Dependencies = [new ModDependency("BaseLib", "99.0.0", "99.0.0")] } : m).ToList() };
Check("dependency resolver reports minimum version mismatch", DependencyResolver.Resolve(minimumCatalog, ["Watcher"]).Diagnostics.Any(d => d.Code == ModCatalogErrorCode.UnsupportedVersion));
var noCompatCatalog = modCatalogA with { Manifests = modCatalogA.Manifests.Select(m => m.ModId == "STS2-RitsuLib" ? m with { CompatibilityVariants = m.CompatibilityVariants.Where(v => v.TargetGameVersion != "0.111.0").ToList() } : m).ToList() };
var noCompatRes = DependencyResolver.Resolve(noCompatCatalog, ["STS2-RitsuLib"]);
Check("dependency resolver falls back to nearest compatibility variant", noCompatRes.IsSuccess && noCompatRes.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.SelectionMode == "fallback-variant"));
var perturbedCatalog = modCatalogA with { Manifests = modCatalogA.Manifests.Reverse().ToList() };
var perturbedResolution = DependencyResolver.Resolve(perturbedCatalog);
Check("dependency graph output is stable under manifest order perturbation", JsonSerializer.Serialize(dependencyResolution) == JsonSerializer.Serialize(perturbedResolution));
var profileCatalog = modCatalogA with
{
    TargetGameVersion = profile.TargetGameVersion,
    SnapshotManifestSha256 = new string('d', 64),
    Manifests = modCatalogA.Manifests.Select(m => m with
    {
        CompatibilityVariants = m.CompatibilityVariants.Select(v => v with { TargetGameVersion = profile.TargetGameVersion }).ToList(),
    }).ToList(),
};
var profileResolution = DependencyResolver.Resolve(profileCatalog, ["Watcher"], profile.TargetGameVersion);
Check("dependency resolver accepts explicit profile target", profileResolution.TargetGameVersion == profile.TargetGameVersion && profileResolution.Diagnostics.All(d => d.Code != ModCatalogErrorCode.UnsupportedVersion));
var profileForCatalog = (profile with
{
    SnapshotId = modCatalogA.SnapshotId,
    SnapshotContentSha256 = modCatalogA.SnapshotContentSha256,
    SnapshotManifestSha256 = new string('d', 64),
}).WithComputedDigest();
var profileResolutionBound = DependencyResolver.Resolve(profileCatalog, ["Watcher"], profileForCatalog);
Check("dependency resolver binds profile snapshot and target", profileResolutionBound.TargetGameVersion == profileForCatalog.TargetGameVersion && profileResolutionBound.Diagnostics.Count == 0);
var noCompatProfileResolution = DependencyResolver.Resolve(profileCatalog with
{
    Manifests = profileCatalog.Manifests.Select(m => m.ModId == "STS2-RitsuLib"
        ? m with { CompatibilityVariants = modCatalogA.Manifests.Single(x => x.ModId == "STS2-RitsuLib").CompatibilityVariants }
        : m).ToList(),
}, ["LexNinja2"], profileForCatalog);
Check("profile resolver falls back when exact variant is missing", noCompatProfileResolution.IsSuccess && noCompatProfileResolution.SelectedVariants.Any(v => v.ModId == "STS2-RitsuLib" && v.SelectionMode == "fallback-variant"));
var invalidTargetResolution = DependencyResolver.Resolve(modCatalogA, ["Watcher"], "");
Check("dependency resolver fails closed on invalid explicit target", invalidTargetResolution.Diagnostics.Any(d => d.Code == ModCatalogErrorCode.UnsupportedVersion));
var missingFileCatalog = ModCatalogParser.Parse(Path.Combine(".build", "missing-mod-snapshot"), Path.Combine(".build", "missing-mod-snapshot.manifest.json"));
Check("mod catalog reports missing files with stable code", missingFileCatalog.Errors.All(e => e.Code == ModCatalogErrorCode.MissingFile));
var adapterFixtureRoot = Path.Combine("tests", "fixtures", "mods");
var adapterRegistry = new ModDefinitionRegistry();
var normalAdapter = ModAdapterConverter.ConvertJson(File.ReadAllText(Path.Combine(adapterFixtureRoot, "normal.json")), "fixture/normal.json", adapterRegistry);
Check("adapter normal fixture enters all standard models", normalAdapter.IsSuccess && normalAdapter.Model is { Characters.Count: 1, Cards.Count: 1, Relics.Count: 1, Powers.Count: 1, Enemies.Count: 1, Encounters.Count: 1, Events.Count: 1, Rewards.Count: 1 } && normalAdapter.Model.ResourceResults.Count == 3);
Check("adapter normal fixture commits atomically", normalAdapter.Report.RegistryCommitted && adapterRegistry.PackageCount == 1 && adapterRegistry.DefinitionCount == 8);
Check("adapter normal fixture sorts definition ids", normalAdapter.Model is not null && normalAdapter.Model.AllIds.SequenceEqual(normalAdapter.Model.AllIds.OrderBy(x => x, StringComparer.Ordinal)));
var profileAdapterDocument = ModAdapterDocumentParser.Parse(File.ReadAllText(Path.Combine(adapterFixtureRoot, "normal.json")), "fixture/profile-normal.json").Document! with { TargetGameVersion = profile.TargetGameVersion, CompatibilityVariant = profile.TargetGameVersion };
var profileAdapter = ModAdapterConverter.ConvertForProfile(profileAdapterDocument, profile, new ModDefinitionRegistry());
Check("adapter accepts explicit profile target", profileAdapter.IsSuccess && profileAdapter.Report.TargetGameVersion == profile.TargetGameVersion && profileAdapter.Report.ProfileId == profile.ProfileId && profileAdapter.Report.ProfileDigest == profile.ProfileDigest && profileAdapter.Report.CompatibilityVariant == profile.TargetGameVersion);
var realProfileAdapterDocument = profileAdapterDocument with { TargetGameVersion = realProfile.TargetGameVersion, CompatibilityVariant = realProfile.TargetGameVersion };
var realProfileAdapter = ModAdapterConverter.ConvertForProfile(realProfileAdapterDocument, realProfile, new ModDefinitionRegistry());
Check("adapter report binds real profile lineage", realProfileAdapter.IsSuccess && realProfileAdapter.Report.TargetGameVersion == realProfile.TargetGameVersion && realProfileAdapter.Report.ProfileId == realProfile.ProfileId && realProfileAdapter.Report.ProfileDigest == realProfile.ProfileDigest && realProfileAdapter.Report.CompatibilityVariant == realProfile.TargetGameVersion);
var missingVariantAdapter = ModAdapterConverter.ConvertForProfile(profileAdapterDocument with { CompatibilityVariant = null }, profile, new ModDefinitionRegistry());
Check("adapter allows missing compatibility variant", missingVariantAdapter.IsSuccess);
var otherVariantAdapter = ModAdapterConverter.ConvertForProfile(profileAdapterDocument with { CompatibilityVariant = "0.113.0" }, profile, new ModDefinitionRegistry());
Check("adapter allows non-exact compatibility variant", otherVariantAdapter.IsSuccess);
var differentDigestAdapter = ModAdapterConverter.ConvertForProfile(profileAdapterDocument with { ProfileDigest = new string('f', 64) }, profile, new ModDefinitionRegistry());
Check("adapter ignores profile digest difference", differentDigestAdapter.IsSuccess);
var generatedToken = ModAdapterConverter.Convert(new ModAdapterDocument(
    "Watcher", "Watcher", "1.5.14", "0.111.0", "fixture/generated-token",
    [new AdapterFileInput("Watcher.dll", true)], [], [],
    [new AdapterObjectInput("Card", "CARD.WATCHER-TOKEN", "Generated token", Cost: -1, IsGeneratedCard: true)], [], 1), new ModDefinitionRegistry());
Check("adapter preserves canonical generated-card cost sentinel", generatedToken.IsSuccess && generatedToken.Model!.Cards.Single().Cost == -1);
var unclassifiedNegative = ModAdapterConverter.Convert(new ModAdapterDocument(
    "Watcher", "Watcher", "1.5.14", "0.111.0", "fixture/unclassified-negative",
    [new AdapterFileInput("Watcher.dll", true)], [], [],
    [new AdapterObjectInput("Card", "CARD.WATCHER-UNCLASSIFIED", "Unclassified card", Cost: -1)], [], 1), new ModDefinitionRegistry());
Check("adapter rejects unclassified generated-card sentinel", !unclassifiedNegative.IsSuccess && unclassifiedNegative.Errors.Any(x => x.Code == AdapterErrorCode.InvalidValue));
var malformedNegative = ModAdapterConverter.Convert(new ModAdapterDocument(
    "Watcher", "Watcher", "1.5.14", "0.111.0", "fixture/malformed-negative",
    [new AdapterFileInput("Watcher.dll", true)], [], [],
    [new AdapterObjectInput("Card", "CARD.WATCHER-BAD", "Malformed card", Cost: -2)], [], 1), new ModDefinitionRegistry());
Check("adapter rejects noncanonical negative card cost", !malformedNegative.IsSuccess && malformedNegative.Errors.Any(x => x.Code == AdapterErrorCode.InvalidValue));
var shuffledAdapter = ModAdapterConverter.ConvertJson(File.ReadAllText(Path.Combine(adapterFixtureRoot, "normal-shuffled.json")), "fixture/normal-shuffled.json", new ModDefinitionRegistry());
Check("adapter shuffled fixture is normalized deterministically", shuffledAdapter.IsSuccess && shuffledAdapter.Model is not null && shuffledAdapter.Model.AllIds.SequenceEqual(shuffledAdapter.Model.AllIds.OrderBy(x => x, StringComparer.Ordinal)) && shuffledAdapter.Model.Events.Single().OptionIds.SequenceEqual(["accept", "leave"]));
var normalRepeatA = ModAdapterConverter.ConvertJson(File.ReadAllText(Path.Combine(adapterFixtureRoot, "normal.json")), "fixture/normal.json", new ModDefinitionRegistry());
var normalRepeatB = ModAdapterConverter.ConvertJson(File.ReadAllText(Path.Combine(adapterFixtureRoot, "normal.json")), "fixture/normal.json", new ModDefinitionRegistry());
Check("adapter repeated conversion summary is stable", normalRepeatA.Summary == normalRepeatB.Summary && normalRepeatA.Report.DeterminismDigest == normalRepeatB.Report.DeterminismDigest);
var adapterFailures = new Dictionary<string, AdapterErrorCode>(StringComparer.Ordinal)
{
    ["missing-file.json"] = AdapterErrorCode.MissingFile,
    ["invalid-format.json"] = AdapterErrorCode.InvalidFormat,
    ["unsupported-version.json"] = AdapterErrorCode.UnsupportedVersion,
    ["missing-field.json"] = AdapterErrorCode.MissingField,
    ["invalid-value.json"] = AdapterErrorCode.InvalidValue,
    ["duplicate-id.json"] = AdapterErrorCode.DuplicateId,
    ["dependency-missing.json"] = AdapterErrorCode.DependencyMissing
};
foreach (var fixture in adapterFailures)
{
    var registryBefore = new ModDefinitionRegistry();
    var fixtureText = File.ReadAllText(Path.Combine(adapterFixtureRoot, fixture.Key));
    var resultA = ModAdapterConverter.ConvertJson(fixtureText, $"fixture/{fixture.Key}", registryBefore);
    var resultB = ModAdapterConverter.ConvertJson(fixtureText, $"fixture/{fixture.Key}", new ModDefinitionRegistry());
    Check($"adapter failure {fixture.Key} has stable classification", resultA.Errors.Any(e => e.Code == fixture.Value) && resultA.Errors.Select(e => e.StableSummary).SequenceEqual(resultB.Errors.Select(e => e.StableSummary)));
    Check($"adapter failure {fixture.Key} does not pollute registry", !resultA.IsSuccess && registryBefore.Count == 0);
}
var allAdapterCodes = AdapterErrorCatalog.AllCodes.Select(AdapterErrorCatalog.StableCode).ToArray();
Check("adapter error codes are stable and complete", allAdapterCodes.Length == 13 && allAdapterCodes.Distinct(StringComparer.Ordinal).Count() == 13 && AdapterErrorCatalog.AllCodes.Contains(AdapterErrorCode.RuntimeFailure));
SimulatorLab.Core.Checks.WatcherStage5RewardTeardownChecks.Run(Check);
SimulatorLab.Core.Checks.WatcherStage6Checks.Run(Check);
SimulatorLab.Core.Checks.CommunityDiagnosticBundleChecks.Run(Check);
SimulatorLab.Core.Checks.NativeRunDiagnosticBundleChecks.Run(Check);
SimulatorLab.Core.Checks.ModWorkerDiagnosticBundleChecks.Run(Check);
SimulatorLab.Core.Checks.CommunityDiagnosticBundleExportChecks.Run(Check);
SimulatorLab.Core.Checks.PreviewPackageChecks.Run(Check);
SimulatorLab.Core.Checks.FoundationGateRollupChecks.Run(Check);
foreach (var failure in SimulatorLab.Core.Checks.BaseLibStage5Checks.Run(Path.GetFullPath(".")))
    Check($"S5A BaseLib evidence {failure}", false);
SimulatorLab.Core.Checks.RitsuLibStage5Checks.Run(Check);
foreach (var failure in SimulatorLab.Core.Checks.MinionStage5Checks.Run())
    Check($"S5C MinionLib evidence {failure}", false);
var tripwireInner = new GodotNativeUnavailableException("godotsharp_string_new_with_utf16_chars", "headless tripwire");
var wrappedTypeInit = new TypeInitializationException("Godot.FileAccess", new System.Reflection.TargetInvocationException(tripwireInner));
var wrappedAggregate = new AggregateException(new InvalidOperationException("other"), wrappedTypeInit);
Check("GodotNativeUnavailableException unwraps nested TypeInitializationException/AggregateException",
    ReferenceEquals(GodotNativeUnavailableException.Find(wrappedAggregate), tripwireInner)
    && GodotNativeUnavailableException.Find(new InvalidOperationException("plain")) is null);
Check("GodotNativeUnavailableException maps RuntimeFailure to RUN-E-GODOT-NATIVE",
    RunEvidenceErrorCodes.For(NativeRunStop.RuntimeFailure, wrappedAggregate) == RunEvidenceErrorCodes.GodotNativeUnavailable
    && RunEvidenceErrorCodes.For(NativeRunStop.RuntimeFailure, new InvalidOperationException("plain")) == RunEvidenceErrorCodes.RuntimeFailure);

static string? FindLabRootForHeadlessGodotChecks()
{
    foreach (var seed in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(seed)); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GLOSSARY.md"))
                && Directory.Exists(Path.Combine(dir.FullName, "docs", "adr")))
                return dir.FullName;
        }
    }
    return null;
}

static (int ExitCode, string StdOut, string StdErr) RunHeadlessHarnessCheck(string labRoot, string harnessDll, string flag)
{
    using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("dotnet", $"\"{harnessDll}\" {flag}")
    {
        WorkingDirectory = labRoot,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    })!;
    string stdout = proc.StandardOutput.ReadToEnd();
    string stderr = proc.StandardError.ReadToEnd();
    proc.WaitForExit();
    return (proc.ExitCode, stdout, stderr);
}

var headlessChecksLabRoot = FindLabRootForHeadlessGodotChecks();
Check("ADR-0011 and Glossary define Headless Godot adapter",
    headlessChecksLabRoot is not null
    && File.Exists(Path.Combine(headlessChecksLabRoot, "docs", "adr", "0011-headless-godot-adapter-and-per-run-user-isolation.md"))
    && File.ReadAllText(Path.Combine(headlessChecksLabRoot, "GLOSSARY.md")).Contains("Headless Godot adapter", StringComparison.Ordinal));

if (headlessChecksLabRoot is not null)
{
    var headlessHarnessDll = Path.Combine(headlessChecksLabRoot, ".build", "native-build", "headless-godot-01131", "bin", "Release", "net9.0", "OfflineSearchHarness.dll");
    if (File.Exists(headlessHarnessDll))
    {
        var tripwireCheck = RunHeadlessHarnessCheck(headlessChecksLabRoot, headlessHarnessDll, "--check-godot-native-tripwire");
        Check("OfflineSearchHarness --check-godot-native-tripwire exits 0 with HeadlessGodot changes",
            tripwireCheck.ExitCode == 0 && tripwireCheck.StdOut.Contains("godot-native-tripwire", StringComparison.Ordinal));

        var headlessGodotCheck = RunHeadlessHarnessCheck(headlessChecksLabRoot, headlessHarnessDll, "--check-headless-godot");
        Check("OfflineSearchHarness --check-headless-godot passes and isolates user:// under .build/runs/_headless-godot-check/user",
            headlessGodotCheck.ExitCode == 0
            && headlessGodotCheck.StdOut.Contains("headless-godot ok", StringComparison.Ordinal)
            && Directory.Exists(Path.Combine(headlessChecksLabRoot, ".build", "runs", "_headless-godot-check", "user")));
    }
}

Console.WriteLine($"PASS all {checks} contract checks");
return 0;
