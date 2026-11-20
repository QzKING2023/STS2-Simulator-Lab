using SimulatorLab.Core;

namespace SimulatorLab.Core.Checks;

public static class CV7RegressionChecks
{
    public static IReadOnlyList<string> Run(string json)
    {
        var failures = new List<string>();
        void Require(bool value, string name) { if (!value) failures.Add(name); }

        var catalog = PatchDataProfileCatalogV1.FromJson(json);
        Require(catalog.Validate().Count == 0, "CV-7 patch data catalog validates");
        var roundTrip = PatchDataProfileCatalogV1.FromJson(catalog.ToJson());
        Require(roundTrip.Validate().Count == 0 && roundTrip.ToJson() == catalog.ToJson(),
            "CV-7 patch data catalog round-trips deterministically");
        var malformed = PatchDataProfileCatalogV1.FromJson("{\"schema\":\"patch-data-profile-catalog/v1\",\"profiles\":null,\"differences\":null,\"regressionFixtures\":null,\"report\":null}");
        Require(malformed.Validate().Count > 0, "CV-7 malformed catalog returns validation errors");
        Require(catalog.Profiles.Count == 2, "CV-7 keeps one profile per patch");
        Require(catalog.Profiles.Select(x => x.RuntimeFamilyId).Distinct(StringComparer.Ordinal).Count() == 1,
            "CV-7 profiles share runtime family");
        Require(catalog.Differences.Select(x => x.Category).Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(["card", "content", "value"]),
            "CV-7 inventories card value and content differences");
        Require(catalog.Differences.All(x => x.ProfileValues.Values.Distinct(StringComparer.Ordinal).Count() > 1),
            "CV-7 differences retain changed profile values");
        Require(catalog.RegressionFixtures.All(x => x.Independent && x.ExpectedValue == x.ObservedValue),
            "CV-7 fixtures bind independent expected observations");

        var profile = new CanonicalInputProfileV1
        {
            ProfileId = "fixture-cv7-0.113.1",
            TargetGameVersion = "0.113.1",
            RuntimeFamily = new RuntimeCompatibilityFamilyV1
            {
                FamilyId = catalog.RuntimeFamilyId,
                AdapterVersion = "fixture/cv7-family",
                TargetGameVersions = ["0.113.0", "0.113.1"],
            },
            DataProfile = new DataProfileV1
            {
                ProfileId = catalog.Profiles.Single(x => x.TargetGameVersion == "0.113.1").ProfileId,
                TargetGameVersion = "0.113.1",
                ContentDigest = catalog.Profiles.Single(x => x.TargetGameVersion == "0.113.1").ContentDigest,
                DifferenceDigest = catalog.DifferenceDigest,
                EvidenceRefs = ["fixture/cv7-patch-data"],
            },
        }.WithComputedDigest();
        Require(catalog.ValidateSelection(profile).Count == 0, "CV-7 selected data profile binds to canonical profile");
        Require(catalog.ValidateSelection(profile with { TargetGameVersion = "0.113.0" }).Count > 0,
            "CV-7 rejects a patch target mismatch");
        Require(catalog.ValidateSelection(profile with
        {
            DataProfile = profile.DataProfile! with { ContentDigest = "different-data-input" },
        }).Count > 0, "CV-7 rejects a data identity mismatch");
        Require(catalog.Report.Profiles.SequenceEqual(catalog.Profiles.Select(x => x.ProfileId), StringComparer.Ordinal),
            "CV-7 report lists profile identities");
        Require(catalog.Report.DifferenceCount == catalog.Differences.Count &&
                catalog.Report.RegressionFixtureCount == catalog.RegressionFixtures.Count,
            "CV-7 report counts match catalog");

        return failures;
    }
}
