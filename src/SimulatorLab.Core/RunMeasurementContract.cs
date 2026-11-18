namespace SimulatorLab.Core;

public sealed record RunMeasurementProvenanceV1
{
    public string GameVersion { get; init; } = "";
    public string GameCommit { get; init; } = "";
    public string SourceRevision { get; init; } = "";
    public string BuildId { get; init; } = "";
    public string BuildManifestSha256 { get; init; } = "";
    public string InputDigest { get; init; } = "";
    public string SolverIdentity { get; init; } = "none";
    public string ForeseerIdentity { get; init; } = "none";
    public string Seed { get; init; } = "";
    public string Scenario { get; init; } = "";
    public string Observation { get; init; } = "";
    public int DegreeOfParallelism { get; init; } = 1;
    public int RunOrder { get; init; }
}

public sealed record RunMeasurementScopeV1
{
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "inclusive";
    public string OverlapGroup { get; init; } = "";
    public double WallMilliseconds { get; init; }
}

public sealed record RunMeasurementMetricsV1
{
    public double ProcessCpuMilliseconds { get; init; }
    public long PeakWorkingSetBytes { get; init; }
    public long AllocatedBytes { get; init; }
    public long Gen0Collections { get; init; }
    public long Gen1Collections { get; init; }
    public long Gen2Collections { get; init; }
    public long ConfirmedActions { get; init; }
    public long Queries { get; init; }
    public long ExpandedNodes { get; init; }
    public long Candidates { get; init; }
    public long EvidenceBytes { get; init; }
    public string? StopReason { get; init; }

    public double PerAction(double value) => ConfirmedActions == 0 ? 0 : value / ConfirmedActions;
    public double PerQuery(double value) => Queries == 0 ? 0 : value / Queries;
    public double PerExpandedNode(double value) => ExpandedNodes == 0 ? 0 : value / ExpandedNodes;
}

public sealed record RunMeasurementCorrectnessV1
{
    public string ActionDigest { get; init; } = "";
    public string Terminal { get; init; } = "";
    public string StateDigest { get; init; } = "";
    public string RngDigest { get; init; } = "";
    public string TraceDigest { get; init; } = "";
    public string ParentDigest { get; init; } = "";
    public bool ParentBranchUnchanged { get; init; }
}

public sealed record RunMeasurementStatisticsV1
{
    public string PairId { get; init; } = "";
    public string Variant { get; init; } = "";
    public int RepetitionCount { get; init; }
    public string Interleaving { get; init; } = "";
    public double PairedMedianWallReduction { get; init; }
    public double Bootstrap95Lower { get; init; }
    public double Bootstrap95Upper { get; init; }
    public double MaxPeakMemoryIncrease { get; init; }
    public double MaxEvidenceIncrease { get; init; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(PairId) || string.IsNullOrWhiteSpace(Variant)) errors.Add("Pair and variant identities are required.");
        if (RepetitionCount < 1) errors.Add("At least one repetition is required.");
        if (Bootstrap95Lower > Bootstrap95Upper) errors.Add("Bootstrap interval is reversed.");
        if (MaxPeakMemoryIncrease < -1 || MaxEvidenceIncrease < -1) errors.Add("Increase ratios are malformed.");
        return errors;
    }
}

public sealed record RunMeasurementV1
{
    public string Schema { get; init; } = "run-measurement/v1";
    public RunMeasurementProvenanceV1 Provenance { get; init; } = new();
    public IReadOnlyList<RunMeasurementScopeV1> Scopes { get; init; } = [];
    public RunMeasurementMetricsV1 Metrics { get; init; } = new();
    public RunMeasurementCorrectnessV1 Correctness { get; init; } = new();
    public RunMeasurementStatisticsV1 Statistics { get; init; } = new();

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != "run-measurement/v1") errors.Add("Unsupported run measurement schema.");
        if (Provenance.GameVersion != "0.111.0" || Provenance.GameCommit != GameBuildPin.Commit ||
            string.IsNullOrWhiteSpace(Provenance.SourceRevision) || string.IsNullOrWhiteSpace(Provenance.BuildId) ||
            !CanonicalRunInputV1.IsSha256(Provenance.BuildManifestSha256) || !CanonicalRunInputV1.IsSha256(Provenance.InputDigest) ||
            string.IsNullOrWhiteSpace(Provenance.Seed) || string.IsNullOrWhiteSpace(Provenance.Scenario) ||
            string.IsNullOrWhiteSpace(Provenance.Observation) || Provenance.DegreeOfParallelism < 1 || Provenance.RunOrder < 0)
            errors.Add("Measurement provenance is incomplete.");
        if (Scopes.Count == 0 || Scopes.Any(s => string.IsNullOrWhiteSpace(s.Name) || s.Kind is not ("inclusive" or "exclusive") || s.WallMilliseconds < 0))
            errors.Add("Measurement scopes must be named, non-negative, and inclusive or exclusive.");
        if (Scopes.GroupBy(s => s.Name, StringComparer.Ordinal).Any(g => g.Count() > 1)) errors.Add("Measurement scope names must be unique.");
        if (Metrics.ProcessCpuMilliseconds < 0 || Metrics.PeakWorkingSetBytes < 0 || Metrics.AllocatedBytes < 0 ||
            Metrics.Gen0Collections < 0 || Metrics.Gen1Collections < 0 || Metrics.Gen2Collections < 0 ||
            Metrics.ConfirmedActions < 0 || Metrics.Queries < 0 || Metrics.ExpandedNodes < 0 || Metrics.Candidates < 0 || Metrics.EvidenceBytes < 0)
            errors.Add("Measurement metrics cannot be negative.");
        if (string.IsNullOrWhiteSpace(Correctness.ActionDigest) || string.IsNullOrWhiteSpace(Correctness.Terminal) ||
            string.IsNullOrWhiteSpace(Correctness.StateDigest) || string.IsNullOrWhiteSpace(Correctness.RngDigest) ||
            string.IsNullOrWhiteSpace(Correctness.TraceDigest) || string.IsNullOrWhiteSpace(Correctness.ParentDigest) ||
            !Correctness.ParentBranchUnchanged)
            errors.Add("Correctness digests and parent-branch proof are required.");
        errors.AddRange(Statistics.Validate());
        return errors;
    }
}
