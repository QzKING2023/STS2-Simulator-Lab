// PROTOTYPE (throwaway benchmark for Wayfinder #65)
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OfflineSearchHarness;

internal sealed record MemorySample(
    int Completed,
    double WorkingSetMb,
    double PrivateBytesMb,
    double PeakWorkingSetMb,
    double GcHeapMb,
    int Gen0,
    int Gen1,
    int Gen2);

internal sealed record DeterminismFingerprint(
    int Index,
    string Seed,
    string Outcome,
    string? FlowStopSubtype,
    int Act,
    int Floor,
    int FinalHp,
    int CombatsCompleted,
    int TurnsTotal,
    int CardsPlayed,
    int DirectDamage,
    int BlockGained,
    int UnblockedDamageTaken);

internal static partial class Program
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static int Main(string[] args)
    {
        string mode = "encounter";
        int count = 20;
        string seedPrefix = "BENCH-";
        string? encounterFilter = null;
        string? workerRoot = null;
        string? determinismSeed = null;
        int sampleEvery = 0;
        string? jsonOut = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--mode": mode = args[++i]; break;
                case "--count": count = int.Parse(args[++i]); break;
                case "--seed-prefix": seedPrefix = args[++i]; break;
                case "--encounter": encounterFilter = args[++i]; break;
                case "--worker-root": workerRoot = args[++i]; break;
                case "--determinism-seed": determinismSeed = args[++i]; break;
                case "--sample-every": sampleEvery = int.Parse(args[++i]); break;
                case "--json-out": jsonOut = args[++i]; break;
            }
        }

        if (string.IsNullOrWhiteSpace(workerRoot))
            throw new ArgumentException("--worker-root is required.");
        if (sampleEvery <= 0)
            sampleEvery = mode == "encounter" ? Math.Max(1, Math.Min(25, count)) : Math.Max(1, Math.Min(5, count));

        workerRoot = Path.GetFullPath(workerRoot);
        var processSw = Stopwatch.StartNew();
        var boot = BenchHost.BootOnce(workerRoot);

        var encounter = mode == "encounter" ? BenchDriver.ResolveEncounter(encounterFilter) : null;
        var memSamples = new List<MemorySample> { CaptureMemory(0) };
        var outcomes = new List<TaskOutcome>(count);
        var determinism = new List<DeterminismFingerprint>();

        var detIndices = new HashSet<int>();
        if (!string.IsNullOrWhiteSpace(determinismSeed))
        {
            detIndices.Add(0);
            if (count >= 3) detIndices.Add(count / 2);
            if (count >= 2) detIndices.Add(count - 1);
        }

        var workloadSw = Stopwatch.StartNew();
        for (int i = 0; i < count; i++)
        {
            string seed = detIndices.Contains(i) ? determinismSeed! : $"{seedPrefix}{i:D4}";
            TaskOutcome result = mode == "encounter"
                ? BenchDriver.RunEncounter(i, seed, encounter!, workerRoot)
                : BenchDriver.RunFullRun(i, seed, workerRoot);

            outcomes.Add(result);
            if (detIndices.Contains(i))
            {
                determinism.Add(new DeterminismFingerprint(
                    result.Index,
                    result.Seed,
                    result.Outcome,
                    result.FlowStopSubtype,
                    result.Act,
                    result.Floor,
                    result.FinalHp,
                    result.CombatsCompleted,
                    result.TurnsTotal,
                    result.CardsPlayed,
                    result.DirectDamage,
                    result.BlockGained,
                    result.UnblockedDamageTaken));
            }

            if ((i + 1) % sampleEvery == 0 || i == count - 1)
                memSamples.Add(CaptureMemory(i + 1));
        }
        workloadSw.Stop();
        processSw.Stop();

        var sortedMs = outcomes.Select(o => o.ExecMs + o.ResetMs).OrderBy(x => x).ToArray();
        var sortedExecMs = outcomes.Select(o => o.ExecMs).OrderBy(x => x).ToArray();
        var sortedResetMs = outcomes.Select(o => o.ResetMs).OrderBy(x => x).ToArray();
        double Percentile(double[] arr, double p) => arr.Length == 0 ? 0 : arr[Math.Clamp((int)Math.Ceiling(p * arr.Length) - 1, 0, arr.Length - 1)];

        var finalMem = CaptureMemory(count);
        double workloadSec = Math.Max(0.0001, workloadSw.Elapsed.TotalSeconds);
        double totalSec = Math.Max(0.0001, processSw.Elapsed.TotalSeconds);

        var payload = new
        {
            prototype = "stats-cohort-bench/v1",
            mode,
            encounterId = encounter?.Id.ToString(),
            count,
            boot,
            workloadMs = Math.Round(workloadSw.Elapsed.TotalMilliseconds, 2),
            totalWallMs = Math.Round(processSw.Elapsed.TotalMilliseconds, 2),
            steadyStateThroughputPerSec = Math.Round(count / workloadSec, 3),
            endToEndThroughputPerSec = Math.Round(count / totalSec, 3),
            msPerTask = new
            {
                mean = Math.Round(sortedMs.Length == 0 ? 0 : sortedMs.Average(), 3),
                p50 = Math.Round(Percentile(sortedMs, 0.50), 3),
                p90 = Math.Round(Percentile(sortedMs, 0.90), 3),
                p99 = Math.Round(Percentile(sortedMs, 0.99), 3),
                min = Math.Round(sortedMs.Length == 0 ? 0 : sortedMs[0], 3),
                max = Math.Round(sortedMs.Length == 0 ? 0 : sortedMs[^1], 3),
                execMean = Math.Round(sortedExecMs.Length == 0 ? 0 : sortedExecMs.Average(), 3),
                execP50 = Math.Round(Percentile(sortedExecMs, 0.50), 3),
                resetMean = Math.Round(sortedResetMs.Length == 0 ? 0 : sortedResetMs.Average(), 3),
                resetP50 = Math.Round(Percentile(sortedResetMs, 0.50), 3)
            },
            outcomes = new
            {
                victories = outcomes.Count(o => o.Outcome is "BattleVictory" or "RunVictory"),
                deaths = outcomes.Count(o => o.Outcome == "Death"),
                flowStops = outcomes.Count(o => o.Outcome == "FlowStop"),
                flowStopBySubtype = outcomes
                    .Where(o => o.Outcome == "FlowStop")
                    .GroupBy(o => o.FlowStopSubtype ?? "Unknown")
                    .ToDictionary(g => g.Key, g => g.Count()),
                sampleErrors = outcomes
                    .Where(o => o.Error is not null)
                    .GroupBy(o => o.Error!)
                    .OrderByDescending(g => g.Count())
                    .Take(5)
                    .Select(g => new { error = g.Key, count = g.Count() })
                    .ToArray(),
                avgCombats = Math.Round(outcomes.Average(o => (double)o.CombatsCompleted), 2),
                avgFloors = Math.Round(outcomes.Average(o => (double)o.Floor), 2),
                avgTurns = Math.Round(outcomes.Average(o => (double)o.TurnsTotal), 2),
                avgCardsPlayed = Math.Round(outcomes.Average(o => (double)o.CardsPlayed), 2)
            },
            memory = new
            {
                afterBoot = memSamples[0],
                final = finalMem,
                peakWorkingSetMb = Math.Round(memSamples.Append(finalMem).Max(m => m.PeakWorkingSetMb), 2),
                samples = memSamples
            },
            determinism
        };

        string json = JsonSerializer.Serialize(payload, JsonOpts);
        if (!string.IsNullOrWhiteSpace(jsonOut))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jsonOut))!);
            File.WriteAllText(jsonOut, json);
        }

        Console.WriteLine($"[bench] mode={mode} count={count} boot={boot.TotalBootMs:F0}ms work={workloadSw.Elapsed.TotalMilliseconds:F0}ms rate={count / workloadSec:F2}/s peakWS={finalMem.PeakWorkingSetMb:F1}MB priv={finalMem.PrivateBytesMb:F1}MB v={payload.outcomes.victories} d={payload.outcomes.deaths} fs={payload.outcomes.flowStops}");
        return 0;
    }

    private static MemorySample CaptureMemory(int completed)
    {
        using var proc = Process.GetCurrentProcess();
        proc.Refresh();
        return new MemorySample(
            completed,
            Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 2),
            Math.Round(proc.PrivateMemorySize64 / (1024.0 * 1024.0), 2),
            Math.Round(proc.PeakWorkingSet64 / (1024.0 * 1024.0), 2),
            Math.Round(GC.GetTotalMemory(false) / (1024.0 * 1024.0), 2),
            GC.CollectionCount(0),
            GC.CollectionCount(1),
            GC.CollectionCount(2));
    }
}
