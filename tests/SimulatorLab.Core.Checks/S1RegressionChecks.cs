using System.Text.Json;
using SimulatorLab.Core;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// S1A-S1C regression checks.  The host runner can call <see cref="Run"/>
/// after loading the canonical profile; keeping this seam separate lets the
/// checks be adopted without changing the existing top-level Program yet.
/// </summary>
public static class S1RegressionChecks
{
    public static IReadOnlyList<string> Run(
        CanonicalInputProfileV1 profile,
        CanonicalRunInputV1 run,
        RunEvidenceLineageV1 lineage,
        string sourceEvidenceJson,
        string runtimeProfilesJson)
    {
        var failures = new List<string>();
        void Require(bool value, string name) { if (!value) failures.Add(name); }

        // S1A: source evidence must be ordered manifest > compat-target > assembly.
        using var source = JsonDocument.Parse(sourceEvidenceJson);
        var evidence = source.RootElement.GetProperty("evidence");
        Require(evidence.EnumerateArray().Select(x => x.GetProperty("kind").GetString())
            .SequenceEqual(new[] { "manifest", "compat-target", "assembly" }), "S1A source evidence priority");
        Require(source.RootElement.GetProperty("unknownOutcome").GetString() == "Unsupported", "S1A unknown source is Unsupported");

        // S1B: every identity that can change a run is profile-bound and copied
        // into both canonical input and evidence lineage.
        Require(profile.Validate().Count == 0, "S1B profile validates");
        Require(run.Validate(profile).Count == 0, "S1B canonical run validates");
        Require(lineage.Validate(run).Count == 0, "S1B evidence lineage validates");
        Require(run.TargetGameVersion == profile.TargetGameVersion && run.GameCommit == profile.GameCommit && run.MainAssemblyHash == profile.MainAssemblyHash, "S1B target build snapshot");
        Require(run.SnapshotId == profile.SnapshotId && run.DependencyClosure.SequenceEqual(profile.DependencyClosure), "S1B snapshot dependency closure");
        Require(profile.Seeds.Contains(run.Seed, StringComparer.Ordinal) && run.Configuration == profile.Configuration, "S1B seed configuration");
        Require(run.Collector == profile.Producers.Collector && run.Adapter == profile.Producers.Adapter, "S1B collector adapter");
        Require(run.ProfileDigest == profile.ProfileDigest && lineage.ProfileDigest == profile.ProfileDigest, "S1B digest lineage");

        var expandedProfile = (profile with
        {
            RuntimeFamily = new RuntimeCompatibilityFamilyV1
            {
                FamilyId = "sts2-0.113.x",
                AdapterVersion = "native-run/0.113.x",
                TargetGameVersions = ["0.113.0", "0.113.1"],
            },
            DataProfile = new DataProfileV1
            {
                ProfileId = "sts2-data-0.113.1",
                TargetGameVersion = profile.TargetGameVersion,
                ContentDigest = new string('d', 64),
                EvidenceRefs = ["fixture/patch-data-0.113.1"],
            },
            AdapterVersion = "native-run/0.113.x",
        }).WithComputedDigest();
        var expandedRun = CanonicalRunInputV1.FromProfile(
            expandedProfile, run.ModId, run.ModVersion, run.Seed, run.WorkerIdentity,
            run.Configuration, run.Adapter, run.Collector);
        var expandedLineage = RunEvidenceLineageV1.From(expandedRun);
        Require(expandedProfile.Validate().Count == 0 && expandedRun.Validate(expandedProfile).Count == 0 &&
                expandedLineage.Validate(expandedProfile).Count == 0, "S1B/S1C expanded profile lineage");
        Require((expandedRun with { DataProfileId = "sts2-data-0.113.0" }).Validate(expandedProfile)
            .Any(x => x.Contains("data profile", StringComparison.OrdinalIgnoreCase)), "S1C patch data mismatch is rejected");

        // S1C: runtime family is shared, while patch data profiles remain
        // distinct and are never collapsed by family membership.
        using var runtime = JsonDocument.Parse(runtimeProfilesJson);
        var rows = runtime.RootElement.GetProperty("profiles").EnumerateArray().ToArray();
        Require(rows.Length >= 2, "S1C has patch data profiles");
        Require(rows.Select(x => x.GetProperty("runtimeFamily").GetString()).Distinct().Count() == 1, "S1C shared runtime family");
        Require(rows.Select(x => x.GetProperty("dataProfile").GetString()).Distinct().Count() == rows.Length, "S1C patch data profiles remain distinct");
        Require(rows.Select(x => x.GetProperty("targetGameVersion").GetString()).Distinct().Count() == rows.Length, "S1C patch targets remain distinct");
        return failures;
    }
}
