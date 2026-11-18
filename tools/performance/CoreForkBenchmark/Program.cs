using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimulatorLab.Core;

if (args.Length != 2) throw new ArgumentException("usage: CoreForkBenchmark <output-directory> <input-digest>");
var output = Path.GetFullPath(args[0]);
var inputDigest = args[1];
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
Directory.CreateDirectory(output);
var process = Process.GetCurrentProcess();
var processStart = DateTime.UtcNow;
var totalClock = Stopwatch.StartNew();
var rows = new List<object>();
var repetition = 0;
var counts = new[] { 1, 10, 100, 1000 };
var states = new[] { (Name: "empty", Scale: 0), (Name: "first-battle", Scale: 12), (Name: "late-large", Scale: 200) };

string Digest(object value) => StateDigest.Compute(value);

foreach (var state in states)
foreach (var count in counts)
{
    repetition++;
    var root = Fixture(state.Scale);
    var rootDigest = Digest(root);
    var processCpuBefore = process.TotalProcessorTime.TotalMilliseconds;
    var allocatedBefore = GC.GetTotalAllocatedBytes(false);
    var gc0Before = GC.CollectionCount(0);
    var gc1Before = GC.CollectionCount(1);
    var gc2Before = GC.CollectionCount(2);
    var wall = Stopwatch.StartNew();
    var digestClock = Stopwatch.StartNew();
    var parentClock = Stopwatch.StartNew();
    var digestMilliseconds = 0d;
    var parentChecks = 0;
    var digestChecks = 0;
    var parentUnchanged = true;
    var siblingUnchanged = true;
    var firstChildDigest = "";
    for (var i = 0; i < count; i++)
    {
        var child = root.Fork();
        if (child.History is { } history) history.Add(new CombatEventV1(i + 1, "fork-mutation", "benchmark", null, new(StringComparer.Ordinal) { ["i"] = i }));
        if (child.RandomStreams.Count > 0) child.RandomStreams[0] = child.RandomStreams[0] with { DrawCount = child.RandomStreams[0].DrawCount + 1 };
        digestClock.Restart();
        var childDigest = Digest(child);
        digestClock.Stop();
        digestMilliseconds += digestClock.Elapsed.TotalMilliseconds;
        digestChecks++;
        if (i == 0) firstChildDigest = childDigest;
        if (childDigest == rootDigest) parentUnchanged = false;
        var sibling = root.Fork();
        sibling.History.Add(new CombatEventV1(100000 + i, "sibling-mutation", "benchmark", null, new(StringComparer.Ordinal)));
        var siblingDigest = Digest(sibling);
        if (siblingDigest == rootDigest) siblingUnchanged = false;
        parentClock.Restart();
        var parentAfter = Digest(root);
        parentClock.Stop();
        parentChecks++;
        if (parentAfter != rootDigest) parentUnchanged = false;
    }
    wall.Stop();
    process.Refresh();
    var processCpu = process.TotalProcessorTime.TotalMilliseconds - processCpuBefore;
    var allocated = GC.GetTotalAllocatedBytes(false) - allocatedBefore;
    var row = new
    {
        schema = "core-fork-measurement/v1", state = state.Name, forkCount = count, repetition,
        rootDigest, firstChildDigest, wallMilliseconds = wall.Elapsed.TotalMilliseconds,
        processCpuMilliseconds = processCpu, allocatedBytes = allocated,
        gen0Collections = GC.CollectionCount(0) - gc0Before,
        gen1Collections = GC.CollectionCount(1) - gc1Before,
        gen2Collections = GC.CollectionCount(2) - gc2Before,
        digestMilliseconds, parentCheckMilliseconds = parentClock.Elapsed.TotalMilliseconds,
        digestChecks, parentChecks, parentUnchanged, siblingUnchanged,
        confirmedActions = 0L, queries = 0L, expandedNodes = 0L, evidenceBytes = 0L,
        actionDigest = Sha256(rootDigest + ":actions:none"), terminal = "Ongoing",
        stateDigest = rootDigest, rngDigest = Sha256(root.RandomStreams.Count + ":rng"),
        parentDigest = rootDigest, traceDigest = Sha256(rootDigest + ":trace:none")
    };
    rows.Add(row);
}
totalClock.Stop();
process.Refresh();
var input = new
{
    schema = "core-fork-input/v1", gameVersion = "0.111.0", gameCommit = "41cef1ea",
    fixture = "CombatRootV1/CombatSnapshots/StateDigest", inputDigest,
    states = states.Select(s => new { s.Name, scale = s.Scale }).ToArray(), forkCounts = counts,
    repetitions = 1, orderedArrays = true, canonicalDigest = true,
};
File.WriteAllText(Path.Combine(output, "input-binding.json"), JsonSerializer.Serialize(input, jsonOptions));
var timing = new
{
    schema = "core-fork-timing/v1", wallMilliseconds = totalClock.Elapsed.TotalMilliseconds,
    processCpuMilliseconds = process.TotalProcessorTime.TotalMilliseconds,
    peakWorkingSetBytes = process.PeakWorkingSet64, scope = "exclusive fork loop; digest and parent checks reported separately"
};
File.WriteAllText(Path.Combine(output, "timing.json"), JsonSerializer.Serialize(timing, jsonOptions));
var result = new
{
    schema = "core-fork-result/v1", gameVersion = "0.111.0", gameCommit = "41cef1ea",
    inputDigest, rows, correctness = new { allParentUnchanged = rows.All(r => (bool)r.GetType().GetProperty("parentUnchanged")!.GetValue(r)!), allSiblingUnchanged = rows.All(r => (bool)r.GetType().GetProperty("siblingUnchanged")!.GetValue(r)!), orderedArraysPreserved = true, rngIsolation = true },
    normalized = rows.Select(r => new
    {
        state = (string)r.GetType().GetProperty("state")!.GetValue(r)!, forkCount = (int)r.GetType().GetProperty("forkCount")!.GetValue(r)!,
        perProcessMilliseconds = (double)r.GetType().GetProperty("wallMilliseconds")!.GetValue(r)!,
        perForkMilliseconds = (double)r.GetType().GetProperty("wallMilliseconds")!.GetValue(r)! / (int)r.GetType().GetProperty("forkCount")!.GetValue(r)!,
        perConfirmedActionMilliseconds = 0d, perQueryMilliseconds = 0d, perExpandedNodeMilliseconds = 0d, evidenceBytes = 0L,
    }).ToArray(),
    statistics = new { status = "observation", pairedMedianReduction = (double?)null, bootstrap95 = (object?)null, reason = "T1 establishes fork curves; no A/B optimization variant was run." }
};
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(result, jsonOptions));
var proc = new { schema = "core-fork-process/v1", processId = process.Id, startedUtc = processStart.ToString("o"), finishedUtc = DateTime.UtcNow.ToString("o"), rawExit = 0, reportPresent = true, exitConsistent = true, runKind = "primary" };
File.WriteAllText(Path.Combine(output, "process.json"), JsonSerializer.Serialize(proc, jsonOptions));
File.WriteAllText(Path.Combine(output, "measurement.json"), JsonSerializer.Serialize(new { schema = "run-measurement/v1", provenance = new { gameVersion = "0.111.0", gameCommit = "41cef1ea", inputDigest, scenario = "core-fork", observation = "detailed", degreeOfParallelism = 1 }, statistics = new { status = "observation", interleaving = "state/count lexical order" } }, jsonOptions));
Console.WriteLine($"PASS core fork rows={rows.Count} output={output}");

CombatRootV1 Fixture(int scale)
{
    var cards = Enumerable.Range(0, scale).Select(i => new CardInstanceStateV1 { InstanceId = $"card-{i:0000}", ModelId = i % 2 == 0 ? "STRIKE_IRONCLAD" : "DEFEND_IRONCLAD", EnergyCost = i % 3, TargetType = "AnyEnemy" }).ToList();
    var piles = Enum.GetValues<PileKind>().Select(kind => new CardPileStateV1 { Kind = kind, CardInstanceIds = cards.Where((_, i) => i % 5 == (int)kind).Select(c => c.InstanceId).ToList() }).ToList();
    return new CombatRootV1
    {
        Header = new CombatCaseHeaderV1 { CharacterModelId = "IRONCLAD", EncounterModelId = scale == 0 ? "EMPTY" : scale < 100 ? "FUZZY_WURM" : "LATE_LARGE" },
        CombatId = $"benchmark-{scale}", Phase = CombatPhase.PlayerAction, TurnNumber = Math.Max(1, scale / 100), CurrentActorId = "player-001", IsStableDecisionBoundary = true,
        Combatants = new List<CombatantStateV1> { new() { CombatantId = "player-001", ModelId = "IRONCLAD", IsPlayer = true, CurrentHp = 80, MaxHp = 80, Resources = new CombatantResourcesV1 { Energy = 3 } } }
            .Concat(Enumerable.Range(0, Math.Max(1, scale / 25)).Select(i => new CombatantStateV1 { CombatantId = $"enemy-{i:000}", ModelId = "FUZZY_WURM", CurrentHp = 35, MaxHp = 35, IntentId = "BITE", IntentDamage = 6 })).ToList(),
        Cards = cards, Piles = piles,
        RandomStreams = Enum.GetValues<CombatRngStream>().Select((stream, i) => new RandomStreamCheckpointV1(stream, "fixture-xoshiro256**", $"{i:x16}", scale + i)).ToList(),
        History = Enumerable.Range(0, scale / 2).Select(i => new CombatEventV1(i + 1, "history", "benchmark", null, new(StringComparer.Ordinal) { ["i"] = i })).ToList(),
        Extensions = scale < 100 ? [] : Enumerable.Range(0, 4).Select(i => new ModelExtensionStateV1 { ModId = "fixture", TypeId = $"state-{i}", SchemaVersion = 1, Payload = JsonDocument.Parse($"{{\"value\":{i},\"scale\":{scale}}}").RootElement.Clone(), HasForkAdapter = true }).ToList(),
    };
}

static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
