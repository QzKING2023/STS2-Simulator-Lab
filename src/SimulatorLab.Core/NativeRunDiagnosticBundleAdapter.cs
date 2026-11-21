using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimulatorLab.Core;

/// <summary>
/// The small process record retained by the native runner. The adapter uses
/// only these outcome and reproduction fields; stdout, stderr, and arbitrary
/// process metadata remain local evidence.
/// </summary>
public sealed record NativeRunProcessRecordV1
{
    public string Schema { get; init; } = "native-process/v1";
    public string Seed { get; init; } = "";
    public string Scenario { get; init; } = "";
    public string Observation { get; init; } = "";
    public string Control { get; init; } = "";
    public int RawExit { get; init; }
    public bool WatchdogExpired { get; init; }
    public string WatchdogReason { get; init; } = "";
    public bool ReportPresent { get; init; }
    public bool ExitConsistent { get; init; }
    public string? Stop { get; init; }
    public string? Replay { get; init; }
    public string? RunKind { get; init; }
}

/// <summary>
/// Evidence-shaped input for the native-run community projection. It keeps
/// existing native records as the source of truth and delegates redaction to
/// <see cref="CommunityDiagnosticBundleProjector"/>.
/// </summary>
public sealed record NativeRunDiagnosticInputV1
{
    public RunManifestV1 Manifest { get; init; } = new();
    public NativeRunProcessRecordV1? Process { get; init; }
    public NativeRunResultV1? Result { get; init; }
    public string? InputDigest { get; init; }
    public string? CollectorSchema { get; init; }
    public string? StableErrorCode { get; init; }
    public IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> EvidenceReferences { get; init; } = [];
    public IReadOnlyList<CommunityDiagnosticTraceEventV1> Trace { get; init; } = [];

    [JsonIgnore]
    public string? SourceRunDirectory { get; init; }

    [JsonIgnore]
    public IReadOnlyList<string> RawArtifactReferences { get; init; } = [];

    [JsonIgnore]
    public IReadOnlyDictionary<string, string> UnapprovedFields { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>
/// Translates the existing native-run evidence contract into the shared
/// community diagnostic vocabulary. This adapter does not execute a run and
/// does not introduce a second trace or classification contract.
/// </summary>
public static class NativeRunDiagnosticBundleAdapter
{
    private static readonly JsonSerializerOptions ReadOptions = CreateReadOptions();

    public static CommunityDiagnosticBundleV1 Project(NativeRunDiagnosticInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var manifest = input.Manifest ?? throw new ArgumentException("Native run manifest is required.", nameof(input));
        var canonical = BindCanonicalInput(manifest);
        if (input.Result is not null
            && (input.Result.Stop != manifest.Stop || input.Result.Terminal != manifest.Terminal))
            throw new ArgumentException("Native result and manifest terminal classifications disagree.", nameof(input));
        var stop = input.Result?.Stop ?? manifest.Stop;
        var terminal = input.Result?.Terminal ?? manifest.Terminal;
        (stop, terminal) = ResolveProcessOutcome(input.Process, input.Result is null, manifest.Stop, stop, terminal);
        var runKind = ResolveRunKind(manifest.EvidenceKind, input.Process?.RunKind);
        var scenario = FirstNonEmpty(input.Process?.Scenario, ReadScenario(canonical.Configuration), "native-run");
        var stableErrorCode = FirstNonEmpty(input.StableErrorCode, manifest.ErrorCode, RunEvidenceErrorCodes.For(stop));
        var trace = input.Trace ?? [];
        trace = AppendProcessEvidence(trace, input.Process, input.Result is null);
        if (trace.Count == 0 && !string.IsNullOrWhiteSpace(stableErrorCode)
            && ClassificationFor(stop, terminal) is CommunityDiagnosticClassificationV1.Unsupported
                or CommunityDiagnosticClassificationV1.RuntimeFailure
                or CommunityDiagnosticClassificationV1.EnvironmentBlocked)
        {
            trace =
            [
                new CommunityDiagnosticTraceEventV1(
                    0,
                    TraceKindFor(stop),
                    FirstNonEmpty(manifest.LastBoundary, "native-run"),
                    stableErrorCode,
                    manifest.Error),
            ];
        }

        var references = input.EvidenceReferences ?? [];
        var lineage = CommunityDiagnosticLineageV1.FromProducerLineage(canonical.ProducerLineage!) with
        {
            CollectorSchema = input.CollectorSchema,
        };
        var projection = new CommunityDiagnosticProjectionInputV1
        {
            Profile = CommunityDiagnosticProfileV1.FromCanonicalInput(canonical),
            Lineage = lineage,
            Mod = new CommunityDiagnosticModMetadataV1
            {
                ModId = canonical.ModId,
                ModVersion = canonical.ModVersion,
                DependencyClosure = canonical.DependencyClosure,
            },
            Reproduction = new CommunityDiagnosticReproductionV1
            {
                RunId = FirstNonEmpty(manifest.RunId, "native-run"),
                Seed = canonical.Seed,
                Scenario = scenario,
                Configuration = canonical.Configuration,
                InputDigest = input.InputDigest,
            },
            RunKind = ToCommunityRunKind(runKind),
            Classification = ClassificationFor(stop, terminal),
            StopReason = StopReasonFor(stop),
            NativeTerminal = TerminalFor(terminal),
            StableErrorCode = stableErrorCode,
            EvidenceReferences = references,
            Trace = trace,
            SourceRunDirectory = input.SourceRunDirectory,
            RawArtifactReferences = input.RawArtifactReferences,
            UnapprovedFields = input.UnapprovedFields,
        };
        var bundle = CommunityDiagnosticBundleProjector.Project(projection);
        if (ClassificationFor(stop, terminal) is CommunityDiagnosticClassificationV1.Unsupported
                or CommunityDiagnosticClassificationV1.RuntimeFailure
                or CommunityDiagnosticClassificationV1.EnvironmentBlocked
            && string.IsNullOrWhiteSpace(bundle.StableErrorCode))
        {
            // A source error string may contain a path or private token and be
            // dropped by the shared projector. Keep the stable native stop
            // code so the failure remains diagnosable without exporting it.
            bundle = CommunityDiagnosticBundleProjector.Project(projection with
            {
                StableErrorCode = RunEvidenceErrorCodes.For(stop),
            });
        }
        return bundle;
    }

    /// <summary>
    /// Reads only the existing native-run evidence records from a run folder.
    /// The folder is an input boundary, not an archive source: no file bytes
    /// other than the four selected records are copied into the bundle.
    /// </summary>
    public static CommunityDiagnosticBundleV1 ExportDirectory(string runDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(runDirectory);
        var root = Path.GetFullPath(runDirectory);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);

        var manifestPath = Path.Combine(root, "run-manifest.json");
        var manifestJson = File.ReadAllText(manifestPath);
        var manifest = JsonSerializer.Deserialize<RunManifestV1>(manifestJson, ReadOptions)
            ?? throw new InvalidOperationException("Native run manifest is empty.");
        manifest = NormalizeNativeProfileLineage(manifest, manifestJson);
        var process = TryRead<NativeRunProcessRecordV1>(Path.Combine(root, "process.json"));
        var result = TryReadResult(Path.Combine(root, "result.json"));
        var trace = ReadTrace(Path.Combine(root, "trace.jsonl"));
        var inputDigest = ReadStringProperty(manifestJson, "inputDigest");

        var selectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "run-manifest.json", "result.json", "trace.jsonl", "final-state.json",
        };
        var references = selectedFiles
            .Where(name => File.Exists(Path.Combine(root, name)))
            .Select(name => new CommunityDiagnosticEvidenceReferenceV1(
                EvidenceKindFor(name), name))
            .ToArray();
        var artifacts = Directory.EnumerateFiles(root, "*", SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(path => !selectedFiles.Contains(path))
            .ToArray();

        return Project(new NativeRunDiagnosticInputV1
        {
            Manifest = manifest,
            Process = process,
            Result = result,
            InputDigest = inputDigest,
            EvidenceReferences = references,
            Trace = trace,
            SourceRunDirectory = root,
            RawArtifactReferences = artifacts,
        });
    }

    private static CanonicalRunInputV1 BindCanonicalInput(RunManifestV1 manifest)
    {
        var canonical = manifest.CanonicalInput ?? throw new ArgumentException("Native run canonical input is required.", nameof(manifest));
        if (canonical.ProducerLineage is not null && !string.IsNullOrWhiteSpace(canonical.ProfileId))
        {
            EnsureCanonicalLineage(canonical, manifest.ProfileLineage);
            return canonical;
        }

        var lineage = manifest.ProfileLineage;
        if (lineage is null || string.IsNullOrWhiteSpace(lineage.ProfileId) || lineage.ProducerLineage is null)
            throw new ArgumentException("A profile-bound native run with producer lineage is required.", nameof(manifest));

        var bound = canonical with
        {
            ProfileId = lineage.ProfileId,
            ProfileDigest = lineage.ProfileDigest,
            TargetGameVersion = lineage.TargetGameVersion,
            GameCommit = lineage.GameCommit,
            MainAssemblyHash = lineage.MainAssemblyHash,
            SnapshotId = lineage.SnapshotId,
            SnapshotContentSha256 = lineage.SnapshotContentSha256,
            SnapshotManifestSha256 = lineage.SnapshotManifestSha256,
            RuntimeFamilyId = lineage.RuntimeFamilyId,
            DataProfileId = lineage.DataProfileId,
            DataProfileDigest = lineage.DataProfileDigest,
            AdapterVersion = lineage.AdapterVersion,
            ProducerLineage = lineage.ProducerLineage,
        };
        EnsureCanonicalLineage(bound, manifest.ProfileLineage);
        return bound;
    }

    private static RunManifestV1 NormalizeNativeProfileLineage(RunManifestV1 manifest, string json)
    {
        if (manifest.ProfileLineage is null) return manifest;
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("profileLineage", out var profileLineage)
            || profileLineage.ValueKind != JsonValueKind.Object
            || !profileLineage.TryGetProperty("producers", out var producers)
            || producers.ValueKind != JsonValueKind.Object)
            return manifest;

        var producerLineage = producers.Deserialize<CanonicalInputProducerLineageV1>(ReadOptions);
        return producerLineage is null
            ? manifest
            : manifest with { ProfileLineage = manifest.ProfileLineage with { ProducerLineage = producerLineage } };
    }

    private static void EnsureCanonicalLineage(CanonicalRunInputV1 canonical, RunEvidenceLineageV1? explicitLineage)
    {
        if (string.IsNullOrWhiteSpace(canonical.ProfileId)
            || string.IsNullOrWhiteSpace(canonical.TargetGameVersion)
            || string.IsNullOrWhiteSpace(canonical.SnapshotId)
            || canonical.ProducerLineage is null
            || canonical.ProducerLineage.Validate().Count > 0)
            throw new ArgumentException("Native run profile lineage is incomplete.", nameof(canonical));

        if (explicitLineage is null) return;
        if (string.IsNullOrWhiteSpace(explicitLineage.ProfileId)
            || string.IsNullOrWhiteSpace(explicitLineage.TargetGameVersion)
            || explicitLineage.ProducerLineage is null
            || explicitLineage.ProducerLineage.Validate().Count > 0
            || !string.Equals(explicitLineage.ProfileId, canonical.ProfileId, StringComparison.Ordinal)
            || !string.Equals(explicitLineage.TargetGameVersion, canonical.TargetGameVersion, StringComparison.Ordinal)
            || !explicitLineage.ProducerLineage.Equals(canonical.ProducerLineage))
            throw new ArgumentException("Native run profile lineage is incomplete or contradictory.", nameof(explicitLineage));
    }

    private static (NativeRunStop Stop, NativeRunTerminal Terminal) ResolveProcessOutcome(
        NativeRunProcessRecordV1? process,
        bool resultMissing,
        NativeRunStop manifestStop,
        NativeRunStop stop,
        NativeRunTerminal terminal)
    {
        if (process is null) return (stop, terminal);
        var processStop = ParseStop(process.Stop);
        if (resultMissing && manifestStop == NativeRunStop.SliceBoundary)
        {
            if (process.WatchdogExpired)
            {
                stop = NativeRunStop.BudgetExceeded;
                terminal = NativeRunTerminal.Unknown;
            }
            else if (processStop.HasValue)
            {
                stop = processStop.Value;
                terminal = NativeRunTerminal.Unknown;
            }
            else if (!process.ReportPresent && process.RawExit != 0)
            {
                stop = NativeRunStop.ProcessCrashed;
                terminal = NativeRunTerminal.Unknown;
            }
            else if (!process.ExitConsistent)
            {
                stop = NativeRunStop.DataError;
                terminal = NativeRunTerminal.Unknown;
            }
        }
        if (processStop.HasValue && processStop.Value != stop
            && !(resultMissing && manifestStop == NativeRunStop.SliceBoundary))
            throw new ArgumentException("Native process and manifest stop classifications disagree.", nameof(process));
        if (!resultMissing && (!process.ReportPresent || !process.ExitConsistent))
            throw new ArgumentException("Native process record is inconsistent with a reported result.", nameof(process));
        if (!resultMissing && process.WatchdogExpired && stop != NativeRunStop.BudgetExceeded)
            throw new ArgumentException("Native process watchdog disagrees with the result stop.", nameof(process));
        return (stop, terminal);
    }

    private static RunEvidenceKindV1 ResolveRunKind(RunEvidenceKindV1 manifestKind, string? processValue)
    {
        var processKind = ParseRunKind(processValue);
        if (processKind.HasValue && processKind.Value != manifestKind)
            throw new ArgumentException("Native process and manifest run kinds disagree.", nameof(processValue));
        return processKind ?? manifestKind;
    }

    private static IReadOnlyList<CommunityDiagnosticTraceEventV1> AppendProcessEvidence(
        IReadOnlyList<CommunityDiagnosticTraceEventV1> trace,
        NativeRunProcessRecordV1? process,
        bool resultMissing)
    {
        if (process is null) return trace;
        var additions = new List<CommunityDiagnosticTraceEventV1>();
        var sequence = trace.Count == 0 ? 0 : trace.Max(x => x.Sequence) + 1;
        if (process.WatchdogExpired)
            additions.Add(new(sequence++, "failure", "process", RunEvidenceErrorCodes.BudgetExceeded, FirstNonEmpty(process.WatchdogReason, "native process watchdog expired")));
        if (resultMissing && !process.ReportPresent && process.RawExit != 0)
            additions.Add(new(sequence++, "failure", "process", RunEvidenceErrorCodes.ProcessCrashed, "native process exited without a result"));
        if (resultMissing && !process.ExitConsistent)
            additions.Add(new(sequence, "failure", "process", RunEvidenceErrorCodes.DataError, "native process result was inconsistent"));
        return additions.Count == 0 ? trace : trace.Concat(additions).ToArray();
    }

    private static NativeRunStop? ParseStop(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Enum.TryParse<NativeRunStop>(value, ignoreCase: true, out var stop)
            ? stop
            : throw new ArgumentException($"Unknown native process stop '{value}'.", nameof(value));
    }

    private static RunEvidenceKindV1? ParseRunKind(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Enum.TryParse<RunEvidenceKindV1>(value, ignoreCase: true, out var kind)
            ? kind
            : throw new ArgumentException($"Unknown native process run kind '{value}'.", nameof(value));
    }

    private static CommunityDiagnosticClassificationV1 ClassificationFor(NativeRunStop stop, NativeRunTerminal terminal) =>
        terminal is NativeRunTerminal.RunVictory or NativeRunTerminal.Death && stop == NativeRunStop.Completed
            ? CommunityDiagnosticClassificationV1.Pass
            : stop switch
            {
                NativeRunStop.Unsupported => CommunityDiagnosticClassificationV1.Unsupported,
                NativeRunStop.EnvironmentBlocked => CommunityDiagnosticClassificationV1.EnvironmentBlocked,
                NativeRunStop.RuntimeFailure or NativeRunStop.InvalidAction or NativeRunStop.EngineError
                    or NativeRunStop.ProcessCrashed or NativeRunStop.DataError => CommunityDiagnosticClassificationV1.RuntimeFailure,
                NativeRunStop.SliceBoundary or NativeRunStop.BudgetExceeded or NativeRunStop.StrategyStopped
                    => CommunityDiagnosticClassificationV1.Partial,
                NativeRunStop.Interrupted => CommunityDiagnosticClassificationV1.RuntimeFailure,
                _ => CommunityDiagnosticClassificationV1.Unrun,
            };

    private static CommunityDiagnosticStopReasonV1 StopReasonFor(NativeRunStop stop) => stop switch
    {
        NativeRunStop.Completed => CommunityDiagnosticStopReasonV1.Completed,
        NativeRunStop.Unsupported => CommunityDiagnosticStopReasonV1.Unsupported,
        NativeRunStop.RuntimeFailure => CommunityDiagnosticStopReasonV1.RuntimeFailure,
        NativeRunStop.EnvironmentBlocked => CommunityDiagnosticStopReasonV1.EnvironmentBlocked,
        NativeRunStop.BudgetExceeded => CommunityDiagnosticStopReasonV1.BudgetExceeded,
        NativeRunStop.InvalidAction => CommunityDiagnosticStopReasonV1.InvalidAction,
        NativeRunStop.EngineError => CommunityDiagnosticStopReasonV1.EngineError,
        NativeRunStop.DataError => CommunityDiagnosticStopReasonV1.DataError,
        NativeRunStop.Interrupted => CommunityDiagnosticStopReasonV1.Interrupted,
        NativeRunStop.StrategyStopped => CommunityDiagnosticStopReasonV1.Cancelled,
        NativeRunStop.ProcessCrashed => CommunityDiagnosticStopReasonV1.RuntimeFailure,
        _ => CommunityDiagnosticStopReasonV1.None,
    };

    private static CommunityDiagnosticTerminalV1 TerminalFor(NativeRunTerminal terminal) => terminal switch
    {
        NativeRunTerminal.RunVictory => CommunityDiagnosticTerminalV1.RunVictory,
        NativeRunTerminal.Death => CommunityDiagnosticTerminalV1.Death,
        _ => CommunityDiagnosticTerminalV1.None,
    };

    private static CommunityDiagnosticRunKindV1 ToCommunityRunKind(RunEvidenceKindV1 kind) => kind switch
    {
        RunEvidenceKindV1.Primary => CommunityDiagnosticRunKindV1.Primary,
        RunEvidenceKindV1.Repeat => CommunityDiagnosticRunKindV1.Repeat,
        RunEvidenceKindV1.Replay => CommunityDiagnosticRunKindV1.Replay,
        RunEvidenceKindV1.Failure => CommunityDiagnosticRunKindV1.Failure,
        _ => CommunityDiagnosticRunKindV1.Failure,
    };

    private static string TraceKindFor(NativeRunStop stop) => stop switch
    {
        NativeRunStop.Unsupported => "unsupported",
        NativeRunStop.EnvironmentBlocked => "environment",
        _ => "failure",
    };

    private static CommunityDiagnosticEvidenceKindV1 EvidenceKindFor(string name) => name switch
    {
        "run-manifest.json" => CommunityDiagnosticEvidenceKindV1.Manifest,
        "result.json" => CommunityDiagnosticEvidenceKindV1.Result,
        "trace.jsonl" => CommunityDiagnosticEvidenceKindV1.Trace,
        "final-state.json" => CommunityDiagnosticEvidenceKindV1.State,
        _ => CommunityDiagnosticEvidenceKindV1.Summary,
    };

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";

    private static string ReadScenario(string configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration)) return "";
        try
        {
            using var document = JsonDocument.Parse(configuration);
            return document.RootElement.TryGetProperty("scenario", out var value)
                ? value.GetString() ?? ""
                : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static T? TryRead<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), ReadOptions);
    }

    private static NativeRunResultV1? TryReadResult(string path)
    {
        if (!File.Exists(path)) return null;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var element = document.RootElement.TryGetProperty("result", out var nested)
            ? nested
            : document.RootElement;
        return element.Deserialize<NativeRunResultV1>(ReadOptions);
    }

    private static string? ReadStringProperty(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static IReadOnlyList<CommunityDiagnosticTraceEventV1> ReadTrace(string path)
    {
        if (!File.Exists(path)) return [];
        var events = new List<CommunityDiagnosticTraceEventV1>();
        var sequence = 0;
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var payload = root.TryGetProperty("payload", out var nested) ? nested : root;
                var rawKind = StringProperty(payload, "kind");
                var kind = NormalizeTraceKind(rawKind);
                if (kind is null) { sequence++; continue; }
                var boundary = FirstNonEmpty(StringProperty(payload, "context"), "native-run");
                var detail = payload.TryGetProperty("detail", out var detailValue) && detailValue.ValueKind == JsonValueKind.Object
                    ? detailValue
                    : default;
                var code = FirstNonEmpty(StringProperty(detail, "errorCode"), StringProperty(detail, "code"), StringProperty(detail, "stop"));
                var summary = FirstNonEmpty(StringProperty(detail, "summary"), StringProperty(detail, "message"), StringProperty(detail, "reason"));
                var eventSequence = root.TryGetProperty("seq", out var seqValue) && seqValue.TryGetInt32(out var observed)
                    ? observed
                    : sequence;
                events.Add(new CommunityDiagnosticTraceEventV1(
                    eventSequence,
                    kind,
                    boundary,
                    string.IsNullOrWhiteSpace(code) ? null : code,
                    string.IsNullOrWhiteSpace(summary) ? null : summary));
                sequence++;
            }
            catch (JsonException)
            {
                // A malformed or unrelated trace line is excluded by the
                // allowlist; the native manifest remains the source of truth.
                sequence++;
            }
        }
        return events;
    }

    private static string? NormalizeTraceKind(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var kind = raw.Trim().ToLowerInvariant();
        if (kind.Contains("unsupported", StringComparison.Ordinal)) return "unsupported";
        if (kind.Contains("environment", StringComparison.Ordinal) || kind.Contains("offline", StringComparison.Ordinal)) return "environment";
        if (kind.Contains("failure", StringComparison.Ordinal) || kind.Contains("error", StringComparison.Ordinal)
            || kind.Contains("fault", StringComparison.Ordinal) || kind.Contains("crash", StringComparison.Ordinal)) return "failure";
        if (kind.Contains("death", StringComparison.Ordinal) || kind.Contains("loss", StringComparison.Ordinal)) return "death";
        if (kind.Contains("victory", StringComparison.Ordinal) || kind.Contains("win", StringComparison.Ordinal)) return "victory";
        if (kind.Contains("terminal", StringComparison.Ordinal)) return "terminal";
        if (kind.Contains("boundary", StringComparison.Ordinal) || kind.Contains("checkpoint", StringComparison.Ordinal)
            || kind.Contains("completed", StringComparison.Ordinal)) return "boundary";
        if (kind.Contains("classif", StringComparison.Ordinal)) return "classification";
        if (kind.Contains("collect", StringComparison.Ordinal)) return "collector";
        if (kind.Contains("preflight", StringComparison.Ordinal)) return "preflight";
        if (kind.Contains("resolv", StringComparison.Ordinal)) return "resolution";
        if (kind.Contains("discover", StringComparison.Ordinal)) return "discovery";
        if (kind.Contains("dispatch", StringComparison.Ordinal)) return "dispatch";
        if (kind.Contains("adapt", StringComparison.Ordinal)) return "adapter";
        if (kind.Contains("lifecycle", StringComparison.Ordinal)) return "lifecycle";
        if (kind.Contains("stop", StringComparison.Ordinal)) return "stop";
        return null;
    }

    private static string? StringProperty(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;

    private static JsonSerializerOptions CreateReadOptions()
    {
        var options = new JsonSerializerOptions(CommunityDiagnosticBundleJson.Options)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        };
        return options;
    }
}
