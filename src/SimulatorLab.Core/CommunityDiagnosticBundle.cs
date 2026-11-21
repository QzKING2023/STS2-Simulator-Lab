using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SimulatorLab.Core;

/// <summary>Stable run grouping retained in a community diagnostic bundle.</summary>
public enum CommunityDiagnosticRunKindV1 { Primary, Repeat, Replay, Failure }

/// <summary>High-level triage result. Terminal and stop reasons remain separate fields.</summary>
public enum CommunityDiagnosticClassificationV1
{
    Pass,
    Partial,
    Unsupported,
    RuntimeFailure,
    EnvironmentBlocked,
    Unrun,
}

/// <summary>Why a run stopped, including non-terminal budget and environment stops.</summary>
public enum CommunityDiagnosticStopReasonV1
{
    None,
    Completed,
    Unsupported,
    RuntimeFailure,
    EnvironmentBlocked,
    BudgetExceeded,
    InvalidAction,
    EngineError,
    DataError,
    Cancelled,
    Interrupted,
    NoCandidate,
    Unrun,
}

/// <summary>Native terminal observations are kept distinct from triage classification.</summary>
public enum CommunityDiagnosticTerminalV1 { None, RunVictory, Death }

public enum CommunityDiagnosticEvidenceKindV1
{
    Profile,
    Manifest,
    Summary,
    Trace,
    State,
    Result,
    Reproduction,
}

public sealed record CommunityDiagnosticProfileV1
{
    public const string SchemaName = "community-diagnostic-profile/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string? ProfileDigest { get; init; }
    public string TargetGameVersion { get; init; } = "";
    public string? GameCommit { get; init; }
    public long? MainAssemblyHash { get; init; }
    public string? GameReleaseInfoSha256 { get; init; }
    public string? RuntimeFamilyId { get; init; }
    public string? DataProfileId { get; init; }
    public string? DataProfileDigest { get; init; }
    public string SnapshotId { get; init; } = "";
    public string? SnapshotContentSha256 { get; init; }
    public string? SnapshotManifestSha256 { get; init; }
    public string? AdapterVersion { get; init; }

    public static CommunityDiagnosticProfileV1 FromProfile(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new()
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            TargetGameVersion = profile.TargetGameVersion,
            GameCommit = profile.GameCommit,
            MainAssemblyHash = profile.MainAssemblyHash,
            GameReleaseInfoSha256 = profile.GameReleaseInfoSha256,
            RuntimeFamilyId = profile.RuntimeFamilyId,
            DataProfileId = profile.DataProfileId,
            DataProfileDigest = profile.DataProfileDigest,
            SnapshotId = profile.SnapshotId,
            SnapshotContentSha256 = profile.SnapshotContentSha256,
            SnapshotManifestSha256 = profile.SnapshotManifestSha256,
            AdapterVersion = profile.AdapterVersion,
        };
    }

    public static CommunityDiagnosticProfileV1 FromCanonicalInput(CanonicalRunInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return new()
        {
            ProfileId = input.ProfileId ?? "",
            ProfileDigest = input.ProfileDigest,
            TargetGameVersion = input.TargetGameVersion,
            GameCommit = input.GameCommit,
            MainAssemblyHash = input.MainAssemblyHash,
            RuntimeFamilyId = input.RuntimeFamilyId,
            DataProfileId = input.DataProfileId,
            DataProfileDigest = input.DataProfileDigest,
            SnapshotId = input.SnapshotId,
            SnapshotContentSha256 = input.SnapshotContentSha256,
            SnapshotManifestSha256 = input.SnapshotManifestSha256,
            AdapterVersion = input.AdapterVersion,
        };
    }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported community diagnostic profile schema.");
        ValidateIdentity(errors, ProfileId, "Profile ID", required: true);
        ValidateIdentity(errors, TargetGameVersion, "Target game version", required: true);
        ValidateIdentity(errors, SnapshotId, "Snapshot ID", required: true);
        ValidateOptional(errors, GameCommit, "Game commit");
        if (MainAssemblyHash is < 0) errors.Add("Main assembly hash cannot be negative.");
        ValidateOptional(errors, GameReleaseInfoSha256, "Game release digest");
        ValidateOptional(errors, ProfileDigest, "Profile digest");
        ValidateOptional(errors, RuntimeFamilyId, "Runtime family ID");
        ValidateOptional(errors, DataProfileId, "Data profile ID");
        ValidateOptional(errors, DataProfileDigest, "Data profile digest");
        ValidateOptional(errors, SnapshotContentSha256, "Snapshot content digest");
        ValidateOptional(errors, SnapshotManifestSha256, "Snapshot manifest digest");
        ValidateOptional(errors, AdapterVersion, "Adapter version");
        return errors;
    }

    internal static void ValidateIdentity(List<string> errors, string? value, string label, bool required)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) errors.Add($"{label} is missing.");
            return;
        }
        if (!CommunityDiagnosticBundleSafety.IsSafeIdentity(value)) errors.Add($"{label} contains a path or private value.");
    }

    internal static void ValidateOptional(List<string> errors, string? value, string label)
    {
        if (!string.IsNullOrWhiteSpace(value) && !CommunityDiagnosticBundleSafety.IsSafeScalar(value))
            errors.Add($"{label} contains an unsafe value.");
    }
}

public sealed record CommunityDiagnosticLineageV1
{
    public string Schema { get; init; } = "community-diagnostic-lineage/v1";
    public string GameInput { get; init; } = "";
    public string Snapshot { get; init; } = "";
    public string Worker { get; init; } = "";
    public string Adapter { get; init; } = "";
    public string Collector { get; init; } = "";
    public string? CollectorSchema { get; init; }

    public static CommunityDiagnosticLineageV1 FromProfile(CanonicalInputProfileV1 profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return FromProducerLineage(profile.Producers);
    }

    public static CommunityDiagnosticLineageV1 FromProducerLineage(CanonicalInputProducerLineageV1 producers)
    {
        ArgumentNullException.ThrowIfNull(producers);
        return new()
        {
            GameInput = producers.GameInput,
            Snapshot = producers.Snapshot,
            Worker = producers.Worker,
            Adapter = producers.Adapter,
            Collector = producers.Collector,
        };
    }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != "community-diagnostic-lineage/v1") errors.Add("Unsupported community diagnostic lineage schema.");
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, GameInput, "Game input producer", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Snapshot, "Snapshot producer", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Worker, "Worker producer", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Adapter, "Adapter producer", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Collector, "Collector producer", true);
        CommunityDiagnosticProfileV1.ValidateOptional(errors, CollectorSchema, "Collector schema");
        return errors;
    }
}

public sealed record CommunityDiagnosticModMetadataV1
{
    public string ModId { get; init; } = "";
    public string ModVersion { get; init; } = "";
    public IReadOnlyList<string> DependencyClosure { get; init; } = [];
    public string? RuntimeCompatibility { get; init; }
    public string? DataProfileId { get; init; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, ModId, "Mod ID", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, ModVersion, "Mod version", true);
        if (DependencyClosure is null)
        {
            errors.Add("Dependency closure is missing.");
            return errors;
        }
        if (DependencyClosure.Any(string.IsNullOrWhiteSpace)
            || DependencyClosure.Distinct(StringComparer.Ordinal).Count() != DependencyClosure.Count)
            errors.Add("Dependency closure contains missing or duplicate identities.");
        foreach (var dependency in DependencyClosure)
            if (!string.IsNullOrWhiteSpace(dependency) && !CommunityDiagnosticBundleSafety.IsSafeIdentity(dependency))
                errors.Add("Dependency closure contains a path or private value.");
        CommunityDiagnosticProfileV1.ValidateOptional(errors, RuntimeCompatibility, "Runtime compatibility");
        CommunityDiagnosticProfileV1.ValidateOptional(errors, DataProfileId, "Mod data profile ID");
        return errors;
    }
}

public sealed record CommunityDiagnosticReproductionV1
{
    public string RunId { get; init; } = "";
    public string Seed { get; init; } = "";
    public string Scenario { get; init; } = "";
    public string Configuration { get; init; } = "";
    public string? InputDigest { get; init; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, RunId, "Run ID", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Seed, "Seed", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Scenario, "Scenario", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Configuration, "Configuration", true);
        CommunityDiagnosticProfileV1.ValidateOptional(errors, InputDigest, "Input digest");
        return errors;
    }
}

public sealed record CommunityDiagnosticEvidenceReferenceV1(
    CommunityDiagnosticEvidenceKindV1 Kind,
    string Reference,
    string? Label = null)
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (!Enum.IsDefined(Kind)) errors.Add("Evidence reference kind is unknown.");
        if (!CommunityDiagnosticBundleSafety.IsSafeEvidenceReference(Reference)) errors.Add("Evidence reference is not a permitted relative reference.");
        if (!string.IsNullOrWhiteSpace(Label) && !CommunityDiagnosticBundleSafety.IsSafeScalar(Label)) errors.Add("Evidence reference label is unsafe.");
        return errors;
    }
}

public sealed record CommunityDiagnosticTraceEventV1(
    int Sequence,
    string Kind,
    string Boundary,
    string? Code = null,
    string? Summary = null)
{
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Sequence < 0) errors.Add("Trace sequence cannot be negative.");
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Kind, "Trace kind", true);
        CommunityDiagnosticProfileV1.ValidateIdentity(errors, Boundary, "Trace boundary", true);
        CommunityDiagnosticProfileV1.ValidateOptional(errors, Code, "Trace code");
        CommunityDiagnosticProfileV1.ValidateOptional(errors, Summary, "Trace summary");
        return errors;
    }
}

public sealed record CommunityDiagnosticExclusionSummaryV1
{
    public int AbsolutePaths { get; init; }
    public int UserOrAccountIdentifiers { get; init; }
    public int SaveOrSteamData { get; init; }
    public int SourceFiles { get; init; }
    public int BinaryOrResourceArtifacts { get; init; }
    public int UnapprovedFields { get; init; }
    public int ArbitraryFiles { get; init; }

    [JsonIgnore]
    public int Total => AbsolutePaths + UserOrAccountIdentifiers + SaveOrSteamData + SourceFiles
        + BinaryOrResourceArtifacts + UnapprovedFields + ArbitraryFiles;

    public List<string> Validate() => new[]
    {
        AbsolutePaths < 0 ? "Excluded absolute path count cannot be negative." : null,
        UserOrAccountIdentifiers < 0 ? "Excluded user/account count cannot be negative." : null,
        SaveOrSteamData < 0 ? "Excluded save/Steam count cannot be negative." : null,
        SourceFiles < 0 ? "Excluded source file count cannot be negative." : null,
        BinaryOrResourceArtifacts < 0 ? "Excluded binary/resource count cannot be negative." : null,
        UnapprovedFields < 0 ? "Excluded unapproved field count cannot be negative." : null,
        ArbitraryFiles < 0 ? "Excluded arbitrary file count cannot be negative." : null,
    }.Where(x => x is not null).Cast<string>().ToList();
}

/// <summary>
/// Evidence-shaped input for the shared projection. The ignored members are
/// source-only hints used for exclusion counts; they are never serialized.
/// </summary>
public sealed record CommunityDiagnosticProjectionInputV1
{
    public CommunityDiagnosticProfileV1 Profile { get; init; } = new();
    public CommunityDiagnosticLineageV1 Lineage { get; init; } = new();
    public CommunityDiagnosticModMetadataV1 Mod { get; init; } = new();
    public CommunityDiagnosticReproductionV1 Reproduction { get; init; } = new();
    public CommunityDiagnosticRunKindV1 RunKind { get; init; }
    public CommunityDiagnosticClassificationV1 Classification { get; init; }
    public CommunityDiagnosticStopReasonV1 StopReason { get; init; }
    public CommunityDiagnosticTerminalV1 NativeTerminal { get; init; }
    public string? StableErrorCode { get; init; }
    public IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> EvidenceReferences { get; init; } = [];
    public IReadOnlyList<CommunityDiagnosticTraceEventV1> Trace { get; init; } = [];

    [JsonIgnore]
    public string? SourceRunDirectory { get; init; }
    [JsonIgnore]
    public IReadOnlyList<string> RawArtifactReferences { get; init; } = [];
    [JsonIgnore]
    public IReadOnlyDictionary<string, string> UnapprovedFields { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}

public sealed record CommunityDiagnosticBundleV1
{
    public const string SchemaName = "community-diagnostic-bundle/v1";

    public string Schema { get; init; } = SchemaName;
    public CommunityDiagnosticProfileV1 Profile { get; init; } = new();
    public CommunityDiagnosticLineageV1 Lineage { get; init; } = new();
    public CommunityDiagnosticModMetadataV1 Mod { get; init; } = new();
    public CommunityDiagnosticReproductionV1 Reproduction { get; init; } = new();
    public CommunityDiagnosticRunKindV1 RunKind { get; init; }
    public CommunityDiagnosticClassificationV1 Classification { get; init; }
    public CommunityDiagnosticStopReasonV1 StopReason { get; init; }
    public CommunityDiagnosticTerminalV1 NativeTerminal { get; init; }
    public string? StableErrorCode { get; init; }
    public IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> EvidenceReferences { get; init; } = [];
    public IReadOnlyList<CommunityDiagnosticTraceEventV1> Trace { get; init; } = [];
    public CommunityDiagnosticExclusionSummaryV1 ExcludedContent { get; init; } = new();

    [JsonIgnore]
    public IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1> PermittedEvidenceReferences => EvidenceReferences;

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported community diagnostic bundle schema.");
        if (!Enum.IsDefined(RunKind)) errors.Add("Community diagnostic run kind is unknown.");
        if (!Enum.IsDefined(Classification)) errors.Add("Community diagnostic classification is unknown.");
        if (!Enum.IsDefined(StopReason)) errors.Add("Community diagnostic stop reason is unknown.");
        if (!Enum.IsDefined(NativeTerminal)) errors.Add("Community diagnostic terminal is unknown.");
        if (Profile is null) errors.Add("Community diagnostic profile is missing.");
        else errors.AddRange(Profile.Validate());
        if (Lineage is null) errors.Add("Community diagnostic lineage is missing.");
        else errors.AddRange(Lineage.Validate());
        if (Mod is null) errors.Add("Community diagnostic Mod metadata is missing.");
        else errors.AddRange(Mod.Validate());
        if (Reproduction is null) errors.Add("Community diagnostic reproduction parameters are missing.");
        else errors.AddRange(Reproduction.Validate());
        if (!string.IsNullOrWhiteSpace(StableErrorCode) && !CommunityDiagnosticBundleSafety.IsSafeScalar(StableErrorCode))
            errors.Add("Stable error code is unsafe.");
        if (Classification is (CommunityDiagnosticClassificationV1.Unsupported
            or CommunityDiagnosticClassificationV1.RuntimeFailure
            or CommunityDiagnosticClassificationV1.EnvironmentBlocked)
            && string.IsNullOrWhiteSpace(StableErrorCode))
            errors.Add("Failure classification requires a stable error code.");
        if (NativeTerminal != CommunityDiagnosticTerminalV1.None && StopReason != CommunityDiagnosticStopReasonV1.Completed)
            errors.Add("A native terminal requires a completed stop reason.");
        if (EvidenceReferences is null || EvidenceReferences.Any(x => x is null)) errors.Add("Evidence references are missing.");
        else
            foreach (var evidence in EvidenceReferences) errors.AddRange(evidence.Validate());
        if (EvidenceReferences is not null && EvidenceReferences.GroupBy(x => (x.Kind, x.Reference)).Any(x => x.Count() > 1)) errors.Add("Evidence references must be unique.");
        if (Trace is null || Trace.Any(x => x is null)) errors.Add("Trace projection is missing.");
        else
            foreach (var entry in Trace) errors.AddRange(entry.Validate());
        if (ExcludedContent is null) errors.Add("Community diagnostic exclusion summary is missing.");
        else errors.AddRange(ExcludedContent.Validate());
        return errors;
    }

    public CommunityDiagnosticBundleV1 Normalize() => this with
    {
        EvidenceReferences = (EvidenceReferences ?? [])
            .Where(x => x is not null)
            .OrderBy(x => x.Kind)
            .ThenBy(x => x.Reference, StringComparer.Ordinal)
            .ThenBy(x => x.Label, StringComparer.Ordinal)
            .ToArray(),
        Trace = (Trace ?? [])
            .Where(x => x is not null)
            .OrderBy(x => x.Sequence)
            .ThenBy(x => x.Kind, StringComparer.Ordinal)
            .ThenBy(x => x.Boundary, StringComparer.Ordinal)
            .ToArray(),
        Mod = Mod is null ? new() : Mod with { DependencyClosure = (Mod.DependencyClosure ?? []).OrderBy(x => x, StringComparer.Ordinal).ToArray() },
    };

    public string ToJson(bool indented = true) => JsonSerializer.Serialize(Normalize(), new JsonSerializerOptions(CommunityDiagnosticBundleJson.Options) { WriteIndented = indented });

    public static CommunityDiagnosticBundleV1 FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var bundle = JsonSerializer.Deserialize<CommunityDiagnosticBundleV1>(json, CommunityDiagnosticBundleJson.Options)
            ?? throw new InvalidOperationException("Community diagnostic bundle JSON is empty.");
        var errors = bundle.Validate();
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("; ", errors));
        return bundle.Normalize();
    }

    public string ToHumanReadable()
    {
        var lines = new List<string>
        {
            $"Community Diagnostic Bundle ({Schema})",
            $"Profile: {Profile.ProfileId} / {Profile.TargetGameVersion}",
            $"Mod: {Mod.ModId} {Mod.ModVersion}",
            $"Dependencies: {(Mod.DependencyClosure.Count == 0 ? "none" : string.Join(", ", Mod.DependencyClosure))}",
            $"Lineage: worker={Lineage.Worker}; adapter={Lineage.Adapter}; collector={Lineage.Collector}",
            $"Run: {RunKind}; classification={Classification}; stop={StopReason}; nativeTerminal={NativeTerminal}",
            $"Reproduction: seed={Reproduction.Seed}; scenario={Reproduction.Scenario}; configuration={Reproduction.Configuration}",
            $"Evidence references: {EvidenceReferences.Count}; trace events: {Trace.Count}",
            $"Excluded content: {ExcludedContent.Total} item(s) (paths={ExcludedContent.AbsolutePaths}, user/account={ExcludedContent.UserOrAccountIdentifiers}, save/Steam={ExcludedContent.SaveOrSteamData}, source={ExcludedContent.SourceFiles}, binary/resource={ExcludedContent.BinaryOrResourceArtifacts}, unapproved={ExcludedContent.UnapprovedFields}, arbitrary={ExcludedContent.ArbitraryFiles})",
        };
        if (!string.IsNullOrWhiteSpace(StableErrorCode)) lines.Add($"Stable error: {StableErrorCode}");
        return string.Join(Environment.NewLine, lines);
    }

    public string ToSummary() => ToHumanReadable();
}

public static class CommunityDiagnosticBundleProjector
{
    private static readonly HashSet<string> PermittedTraceKinds = new(StringComparer.Ordinal)
    {
        "adapter", "boundary", "classification", "collector", "confirmed", "death", "dispatch", "discovery",
        "environment", "error", "failure", "lifecycle", "preflight", "resolution", "run", "stop", "terminal",
        "unsupported", "victory",
    };

    public static CommunityDiagnosticBundleV1 Project(CommunityDiagnosticProjectionInputV1 input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var excluded = CountExclusions(input);
        var sourceReferences = input.EvidenceReferences ?? [];
        var references = sourceReferences
            .Where(x => x is not null && x.Validate().Count == 0)
            .Select(x => x with { Reference = CommunityDiagnosticBundleSafety.NormalizeReference(x.Reference), Label = SanitizeOptional(x.Label) })
            .GroupBy(x => (x.Kind, x.Reference))
            .Select(x => x.OrderBy(y => y.Label, StringComparer.Ordinal).First())
            .ToArray();
        excluded = excluded with { ArbitraryFiles = excluded.ArbitraryFiles + sourceReferences.Count(x => x is not null && x.Validate().Count > 0) };

        var sourceTrace = input.Trace ?? [];
        var trace = sourceTrace
            .Where(x => x is not null && x.Validate().Count == 0 && IsPermittedTrace(x))
            .Select(SanitizeTrace)
            .ToArray();
        excluded = excluded with { UnapprovedFields = excluded.UnapprovedFields + sourceTrace.Count(x => x is not null && (!IsPermittedTrace(x) || x.Validate().Count > 0)) };

        return new CommunityDiagnosticBundleV1
        {
            Profile = SanitizeProfile(input.Profile),
            Lineage = SanitizeLineage(input.Lineage),
            Mod = SanitizeMod(input.Mod, ref excluded),
            Reproduction = SanitizeReproduction(input.Reproduction),
            RunKind = input.RunKind,
            Classification = input.Classification,
            StopReason = input.StopReason,
            NativeTerminal = input.NativeTerminal,
            StableErrorCode = SanitizeOptional(input.StableErrorCode),
            EvidenceReferences = references,
            Trace = trace,
            ExcludedContent = excluded,
        }.Normalize();
    }

    public static CommunityDiagnosticBundleV1 FromEvidence(CommunityDiagnosticProjectionInputV1 input) => Project(input);

    public static CommunityDiagnosticBundleV1 FromCanonicalInput(
        CanonicalInputProfileV1 profile,
        string modId,
        string modVersion,
        string seed,
        string scenario,
        CommunityDiagnosticRunKindV1 runKind,
        CommunityDiagnosticClassificationV1 classification,
        CommunityDiagnosticStopReasonV1 stopReason,
        CommunityDiagnosticTerminalV1 terminal = CommunityDiagnosticTerminalV1.None,
        IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1>? evidenceReferences = null,
        IReadOnlyList<CommunityDiagnosticTraceEventV1>? trace = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Project(new CommunityDiagnosticProjectionInputV1
        {
            Profile = CommunityDiagnosticProfileV1.FromProfile(profile),
            Lineage = CommunityDiagnosticLineageV1.FromProfile(profile),
            Mod = new CommunityDiagnosticModMetadataV1 { ModId = modId, ModVersion = modVersion, DependencyClosure = profile.DependencyClosure },
            Reproduction = new CommunityDiagnosticReproductionV1 { RunId = "community-run", Seed = seed, Scenario = scenario, Configuration = profile.Configuration },
            RunKind = runKind,
            Classification = classification,
            StopReason = stopReason,
            NativeTerminal = terminal,
            EvidenceReferences = evidenceReferences ?? [],
            Trace = trace ?? [],
        });
    }

    public static CommunityDiagnosticBundleV1 FromCanonicalRun(
        CanonicalRunInputV1 input,
        string scenario,
        CommunityDiagnosticRunKindV1 runKind,
        CommunityDiagnosticClassificationV1 classification,
        CommunityDiagnosticStopReasonV1 stopReason,
        CommunityDiagnosticTerminalV1 terminal = CommunityDiagnosticTerminalV1.None,
        IReadOnlyList<CommunityDiagnosticEvidenceReferenceV1>? evidenceReferences = null,
        IReadOnlyList<CommunityDiagnosticTraceEventV1>? trace = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.ProfileId) || input.ProducerLineage is null)
            throw new ArgumentException("A profile-bound canonical input with producer lineage is required.", nameof(input));
        var profile = CommunityDiagnosticProfileV1.FromCanonicalInput(input);
        return Project(new CommunityDiagnosticProjectionInputV1
        {
            Profile = profile,
            Lineage = CommunityDiagnosticLineageV1.FromProducerLineage(input.ProducerLineage),
            Mod = new CommunityDiagnosticModMetadataV1
            {
                ModId = input.ModId,
                ModVersion = input.ModVersion,
                DependencyClosure = input.DependencyClosure,
            },
            Reproduction = new CommunityDiagnosticReproductionV1
            {
                RunId = "community-run",
                Seed = input.Seed,
                Scenario = scenario,
                Configuration = input.Configuration,
            },
            RunKind = runKind,
            Classification = classification,
            StopReason = stopReason,
            NativeTerminal = terminal,
            EvidenceReferences = evidenceReferences ?? [],
            Trace = trace ?? [],
        });
    }

    private static CommunityDiagnosticProfileV1 SanitizeProfile(CommunityDiagnosticProfileV1 profile) => profile with
    {
        ProfileId = SanitizeRequiredIdentity(profile.ProfileId, "redacted-profile"),
        ProfileDigest = SanitizeOptional(profile.ProfileDigest),
        TargetGameVersion = SanitizeRequiredIdentity(profile.TargetGameVersion, "redacted-version"),
        RuntimeFamilyId = SanitizeOptional(profile.RuntimeFamilyId),
        DataProfileId = SanitizeOptional(profile.DataProfileId),
        DataProfileDigest = SanitizeOptional(profile.DataProfileDigest),
        SnapshotId = SanitizeRequiredIdentity(profile.SnapshotId, "redacted-snapshot"),
        SnapshotContentSha256 = SanitizeOptional(profile.SnapshotContentSha256),
        SnapshotManifestSha256 = SanitizeOptional(profile.SnapshotManifestSha256),
    };

    private static CommunityDiagnosticLineageV1 SanitizeLineage(CommunityDiagnosticLineageV1 lineage) => lineage with
    {
        GameInput = SanitizeRequiredIdentity(lineage.GameInput, "redacted-game-input"),
        Snapshot = SanitizeRequiredIdentity(lineage.Snapshot, "redacted-snapshot-producer"),
        Worker = SanitizeRequiredIdentity(lineage.Worker, "redacted-worker"),
        Adapter = SanitizeRequiredIdentity(lineage.Adapter, "redacted-adapter"),
        Collector = SanitizeRequiredIdentity(lineage.Collector, "redacted-collector"),
        CollectorSchema = SanitizeOptional(lineage.CollectorSchema),
    };

    private static CommunityDiagnosticModMetadataV1 SanitizeMod(CommunityDiagnosticModMetadataV1 mod, ref CommunityDiagnosticExclusionSummaryV1 excluded)
    {
        var sourceDependencies = mod.DependencyClosure ?? [];
        var dependencies = sourceDependencies.Where(CommunityDiagnosticBundleSafety.IsSafeIdentity).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        excluded = excluded with { UnapprovedFields = excluded.UnapprovedFields + sourceDependencies.Count(x => !CommunityDiagnosticBundleSafety.IsSafeIdentity(x)) };
        return mod with
        {
            ModId = SanitizeRequiredIdentity(mod.ModId, "redacted-mod"),
            ModVersion = SanitizeRequiredIdentity(mod.ModVersion, "redacted-mod-version"),
            DependencyClosure = dependencies,
            RuntimeCompatibility = SanitizeOptional(mod.RuntimeCompatibility),
            DataProfileId = SanitizeOptional(mod.DataProfileId),
        };
    }

    private static CommunityDiagnosticReproductionV1 SanitizeReproduction(CommunityDiagnosticReproductionV1 reproduction) => reproduction with
    {
        RunId = SanitizeRequiredIdentity(reproduction.RunId, "redacted-run"),
        Seed = SanitizeRequiredIdentity(reproduction.Seed, "redacted-seed"),
        Scenario = SanitizeRequiredIdentity(reproduction.Scenario, "redacted-scenario"),
        Configuration = SanitizeRequiredIdentity(reproduction.Configuration, "redacted-configuration"),
        InputDigest = SanitizeOptional(reproduction.InputDigest),
    };

    private static CommunityDiagnosticTraceEventV1 SanitizeTrace(CommunityDiagnosticTraceEventV1 entry) => entry with
    {
        Kind = SanitizeRequiredIdentity(entry.Kind, "redacted-kind"),
        Boundary = SanitizeRequiredIdentity(entry.Boundary, "redacted-boundary"),
        Code = SanitizeOptional(entry.Code),
        Summary = SanitizeOptional(entry.Summary),
    };

    private static bool IsPermittedTrace(CommunityDiagnosticTraceEventV1 entry) =>
        PermittedTraceKinds.Contains(entry.Kind)
        && CommunityDiagnosticBundleSafety.IsSafeIdentity(entry.Boundary)
        && (string.IsNullOrWhiteSpace(entry.Code) || CommunityDiagnosticBundleSafety.IsSafeScalar(entry.Code))
        && (string.IsNullOrWhiteSpace(entry.Summary) || CommunityDiagnosticBundleSafety.IsSafeScalar(entry.Summary));

    private static string SanitizeRequiredIdentity(string value, string fallback) =>
        CommunityDiagnosticBundleSafety.IsSafeIdentity(value) ? value.Trim() : fallback;

    private static string? SanitizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : CommunityDiagnosticBundleSafety.IsSafeScalar(value) ? value.Trim() : null;

    private static CommunityDiagnosticExclusionSummaryV1 CountExclusions(CommunityDiagnosticProjectionInputV1 input)
    {
        var count = new CommunityDiagnosticExclusionSummaryV1
        {
            AbsolutePaths = input.SourceRunDirectory is not null && CommunityDiagnosticBundleSafety.ContainsAbsolutePath(input.SourceRunDirectory) ? 1 : 0,
        };
        foreach (var field in (input.UnapprovedFields?.Keys ?? []).Select(x => x.ToLowerInvariant()))
        {
            if (field.Contains("steam", StringComparison.Ordinal) || field.Contains("account", StringComparison.Ordinal)
                || field.Contains("user", StringComparison.Ordinal) || field.Any(char.IsDigit))
                count = count with { UserOrAccountIdentifiers = count.UserOrAccountIdentifiers + 1 };
            else if (field.Contains("save", StringComparison.Ordinal) || field.Contains("cloud", StringComparison.Ordinal))
                count = count with { SaveOrSteamData = count.SaveOrSteamData + 1 };
            else count = count with { UnapprovedFields = count.UnapprovedFields + 1 };
        }
        foreach (var artifact in input.RawArtifactReferences ?? [])
        {
            var lower = artifact.ToLowerInvariant();
            if (CommunityDiagnosticBundleSafety.ContainsAbsolutePath(artifact)) count = count with { AbsolutePaths = count.AbsolutePaths + 1 };
            if (lower.Contains("steam", StringComparison.Ordinal) || lower.Contains("save", StringComparison.Ordinal)
                || lower.Contains("account", StringComparison.Ordinal) || lower.Contains("user", StringComparison.Ordinal))
                count = count with { SaveOrSteamData = count.SaveOrSteamData + 1 };
            else if (lower.EndsWith(".cs", StringComparison.Ordinal) || lower.EndsWith(".csproj", StringComparison.Ordinal) || lower.Contains("source", StringComparison.Ordinal))
                count = count with { SourceFiles = count.SourceFiles + 1 };
            else if (lower.EndsWith(".dll", StringComparison.Ordinal) || lower.EndsWith(".exe", StringComparison.Ordinal)
                || lower.EndsWith(".pck", StringComparison.Ordinal) || lower.EndsWith(".res", StringComparison.Ordinal)
                || lower.EndsWith(".tres", StringComparison.Ordinal) || lower.EndsWith(".bin", StringComparison.Ordinal))
                count = count with { BinaryOrResourceArtifacts = count.BinaryOrResourceArtifacts + 1 };
            else count = count with { ArbitraryFiles = count.ArbitraryFiles + 1 };
        }
        return count;
    }
}

public static class CommunityDiagnosticBundleJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(ProtocolJson.Options)
        {
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}

internal static class CommunityDiagnosticBundleSafety
{
    private static readonly Regex AbsolutePath = new(
        @"(?:^[A-Za-z]:[\\/])|(?:^|[\s=:(])[A-Za-z]:[\\/]|(?:^|[\s=:(])/|(?:^|[\s])\\\\|(?:^|[\s])(?:user|res)://",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex PrivateToken = new(
        @"(?:steam(?:id)?|account|user(name)?|save|cloud|source\s+code|\b\d{15,20}\b|\.(?:dll|pck|exe|cs|csproj|sln|fs|fsx|vb|cpp|h|hpp|py|java|res|tres|sav|bin|pak|so|dylib|png|jpg|jpeg|ogg|wav|mp3|atlas|tscn|scn)\b)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly HashSet<string> AllowedReferenceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "profile.json", "run-manifest.json", "summary.json", "trace.jsonl", "final-state.json", "result.json",
        "reproduction.json", "failure.json", "discovery.json", "preflight.json", "resolution.json", "isolation.json", "evidence.json",
    };

    public static bool IsSafeIdentity(string? value) => IsSafeScalar(value)
        && value!.IndexOf('\\') < 0
        && !value.Split('/').Any(segment => segment is "" or "." or "..");

    public static bool IsSafeScalar(string? value) => !string.IsNullOrWhiteSpace(value)
        && value!.IndexOfAny(['\0', '\r', '\n']) < 0
        && !ContainsAbsolutePath(value)
        && !PrivateToken.IsMatch(value);

    public static bool ContainsAbsolutePath(string? value) => !string.IsNullOrWhiteSpace(value) && AbsolutePath.IsMatch(value);

    public static bool IsSafeEvidenceReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || ContainsAbsolutePath(value) || PrivateToken.IsMatch(value)) return false;
        var normalized = value.Replace('\\', '/');
        var hashIndex = normalized.IndexOf('#');
        var path = hashIndex < 0 ? normalized : normalized[..hashIndex];
        var anchor = hashIndex < 0 ? "" : normalized[(hashIndex + 1)..];
        if (path.Length == 0 || anchor.Contains('/', StringComparison.Ordinal) || anchor.Contains('\\', StringComparison.Ordinal)) return false;
        if (path.Split('/').Any(segment => segment is "" or "." or "..")) return false;
        var fileName = path[(path.LastIndexOf('/') + 1)..];
        return AllowedReferenceNames.Contains(fileName) && IsSafeScalar(anchor.Length == 0 ? "reference" : anchor);
    }

    public static string NormalizeReference(string value) => value.Replace('\\', '/');
}
