using SimulatorLab.Core;

static void Check(string name, bool value)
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
    Check($"{kind} carries profile lineage", Manifest(kind).Validate(profile).Count == 0);

Check("native failure stops map to stable error codes",
    RunEvidenceErrorCodes.For(NativeRunStop.RuntimeFailure) == RunEvidenceErrorCodes.RuntimeFailure &&
    RunEvidenceErrorCodes.For(NativeRunStop.EnvironmentBlocked) == RunEvidenceErrorCodes.EnvironmentBlocked &&
    RunEvidenceErrorCodes.For(NativeRunStop.BudgetExceeded) == RunEvidenceErrorCodes.BudgetExceeded);

Check("missing profile lineage is rejected", (Manifest(RunEvidenceKindV1.Failure) with { ProfileLineage = null })
    .Validate(profile).Any(x => x.Contains("profile lineage", StringComparison.OrdinalIgnoreCase)));
Check("mutated profile lineage is rejected", (Manifest(RunEvidenceKindV1.Replay) with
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
Check("historical evidence remains profile-free", historical.Validate().All(x => !x.Contains("profile lineage", StringComparison.OrdinalIgnoreCase)));

Console.WriteLine("PASS all evidence manifest checks");
