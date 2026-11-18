namespace SimulatorLab.Core;

public static class SearchCancellationReasonV1
{
    public const string None = "none";
    public const string Completed = "completed";
    public const string TimeBudget = "time-budget";
    public const string NodeBudget = "node-budget";
    public const string ExternalCancellation = "external-cancellation";
    public const string ProcessWatchdog = "process-watchdog";
    public const string Unsupported = "unsupported";
    public const string DataError = "data-error";
    public const string EnvironmentBlocked = "environment-blocked";
    public const string NoCandidate = "no-candidate";
    public const string RuntimeFailure = "runtime-failure";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        None, Completed, TimeBudget, NodeBudget, ExternalCancellation,
        ProcessWatchdog, Unsupported, DataError, EnvironmentBlocked,
        NoCandidate, RuntimeFailure,
    };
}

public sealed record SearchMemberTelemetryV1
{
    public string Member { get; init; } = "";
    public long Calls { get; init; }
    public double WallMilliseconds { get; init; }
    public double CpuMilliseconds { get; init; }
    public long AllocatedBytes { get; init; }
    public long Gen0Collections { get; init; }
    public long Gen1Collections { get; init; }
    public long Gen2Collections { get; init; }
    public long ExpandedNodes { get; init; }
    public long Candidates { get; init; }
    public string CancellationReason { get; init; } = SearchCancellationReasonV1.None;
}

public sealed record SearchQueryTelemetryV1
{
    public string Schema { get; init; } = "search-query-telemetry/v1";
    public int Query { get; init; }
    public string RootDigest { get; init; } = "";
    public int DegreeOfParallelism { get; init; } = 1;
    public double WallMilliseconds { get; init; }
    public double CpuMilliseconds { get; init; }
    public long AllocatedBytes { get; init; }
    public long Gen0Collections { get; init; }
    public long Gen1Collections { get; init; }
    public long Gen2Collections { get; init; }
    public long ExpandedNodes { get; init; }
    public long Candidates { get; init; }
    public string CancellationReason { get; init; } = SearchCancellationReasonV1.None;
    public string StopReason { get; init; } = "";
    public IReadOnlyList<SearchMemberTelemetryV1> Members { get; init; } = [];
    public string ActionDigest { get; init; } = "";
    public string StateDigest { get; init; } = "";
    public string RngDigest { get; init; } = "";
    public string ParentDigest { get; init; } = "";
    public bool ParentBranchUnchanged { get; init; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != "search-query-telemetry/v1") errors.Add("Unsupported query telemetry schema.");
        if (Query < 1 || string.IsNullOrWhiteSpace(RootDigest) || DegreeOfParallelism < 1) errors.Add("Query identity is incomplete.");
        if (WallMilliseconds < 0 || CpuMilliseconds < 0 || AllocatedBytes < 0 || Gen0Collections < 0 || Gen1Collections < 0 || Gen2Collections < 0 || ExpandedNodes < 0 || Candidates < 0)
            errors.Add("Query telemetry metrics cannot be negative.");
        if (!SearchCancellationReasonV1.All.Contains(CancellationReason)) errors.Add("Unknown cancellation reason.");
        if (Members.Any(m => string.IsNullOrWhiteSpace(m.Member) || m.Calls < 0 || m.WallMilliseconds < 0 || m.CpuMilliseconds < 0 || m.AllocatedBytes < 0 || m.Gen0Collections < 0 || m.Gen1Collections < 0 || m.Gen2Collections < 0 || m.ExpandedNodes < 0 || m.Candidates < 0 || !SearchCancellationReasonV1.All.Contains(m.CancellationReason)))
            errors.Add("Member telemetry is malformed.");
        if (Members.GroupBy(m => m.Member, StringComparer.Ordinal).Any(g => g.Count() > 1)) errors.Add("Member telemetry names must be unique per query.");
        if (string.IsNullOrWhiteSpace(ActionDigest) || string.IsNullOrWhiteSpace(StateDigest) || string.IsNullOrWhiteSpace(RngDigest) || string.IsNullOrWhiteSpace(ParentDigest) || !ParentBranchUnchanged)
            errors.Add("Query correctness digests and parent proof are required.");
        return errors;
    }
}
