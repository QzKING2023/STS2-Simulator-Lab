using System.Text.Json;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// CV-2 rule-registry, classifier, and replayable fixture contract checks.
/// These checks exercise public seams and retain explicit stop classifications.
/// </summary>
public static class S2RegressionChecks
{
    public static IReadOnlyList<string> Run(CanonicalInputProfileV1 profile)
    {
        var failures = new List<string>();
        void Require(bool value, string name)
        {
            if (!value) failures.Add(name);
        }

        var targetProfile = (profile with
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

        var rules = new[]
        {
            new CompatibilityRuleDefinitionV1
            {
                RuleId = "api.rename.card-selection",
                RuleVersion = "1.0.0",
                SourceFamily = "sts2-0.111.x",
                TargetFamily = "sts2-0.113.x",
                Kind = CompatibilityRuleKindV1.Api,
                Risk = CompatibilityRuleRiskV1.Low,
                InputDigest = new string('a', 64),
                OutputDigest = new string('b', 64),
                ChangeSummary = "Rename a harmless card-selection API member.",
                EvidenceRefs = ["fixture/preflight-harmless/harmless-api-drift.json"],
                Applicability = new CompatibilityRuleApplicabilityV1
                {
                    SourceVersions = ["0.111.0"],
                    TargetVersions = ["0.113.1"],
                    RequiredSourceEvidenceKind = "manifest",
                    Conditions = [new("api.surface", CompatibilityConditionOperatorV1.Equals, "declarative")],
                },
            },
            new CompatibilityRuleDefinitionV1
            {
                RuleId = "resource.map.asset",
                RuleVersion = "1.0.0",
                SourceFamily = "sts2-0.111.x",
                TargetFamily = "sts2-0.113.x",
                Kind = CompatibilityRuleKindV1.ResourceMapping,
                Risk = CompatibilityRuleRiskV1.High,
                InputDigest = new string('c', 64),
                OutputDigest = new string('e', 64),
                ChangeSummary = "Map a declared resource path without loading native code.",
                EvidenceRefs = ["fixture/preflight-unsupported/resource-native-extension.json"],
                Applicability = new CompatibilityRuleApplicabilityV1
                {
                    SourceVersions = ["0.111.0"],
                    TargetVersions = ["0.113.1"],
                    RequiredCapabilities = ["resource-map"],
                    RequiredSourceEvidenceKind = "manifest",
                },
            },
        };

        var registry = new CompatibilityRuleRegistryV1
        {
            RegistryId = "sts2-cross-version",
            RegistryVersion = "1.0.0",
            ProfileId = targetProfile.ProfileId,
            ProfileDigest = targetProfile.ProfileDigest,
            Rules = rules,
        }.Normalize().WithComputedDigest();
        var registryErrors = registry.Validate(targetProfile);
        Require(registryErrors.Count == 0, "S2A registry validates against profile: " + string.Join(" | ", registryErrors));
        Require(CompatibilityRuleRegistryV1.FromJson(registry.ToJson()).RegistryDigest == registry.RegistryDigest,
            "S2A registry round-trip preserves digest");
        var applicable = registry.FindApplicable(new CompatibilityRuleContextV1
        {
            SourceFamily = "sts2-0.111.x",
            TargetFamily = "sts2-0.113.x",
            SourceVersion = "0.111.0",
            TargetVersion = "0.113.1",
            SourceEvidenceKind = "manifest",
            Capabilities = ["resource-map"],
            Values = new Dictionary<string, string>(StringComparer.Ordinal) { ["api.surface"] = "declarative" },
        });
        Require(applicable.Count == 2, "S2A registry selects applicable rules");
        Require(registry.FindApplicable(new CompatibilityRuleContextV1
        {
            SourceFamily = "sts2-0.111.x",
            TargetFamily = "sts2-0.113.x",
            SourceVersion = "0.111.0",
            TargetVersion = "0.113.1",
            SourceEvidenceKind = "manifest",
            Capabilities = ["resource-map"],
        }).Count == 1, "S2A applicability conditions fail closed");
        Require(registry with { ProfileDigest = new string('f', 64) } is var mismatched &&
                mismatched.Validate(targetProfile).Any(x => x.Contains("profile digest", StringComparison.OrdinalIgnoreCase)),
            "S2A registry rejects profile digest mismatch");

        var sourceDigest = new string('1', 64);
        var ready = new ModCompatibilityPreflightV1
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            ModId = "fixture-mod",
            ModVersion = "1.0.0",
            SourceAssemblySha256 = sourceDigest,
            Outcome = ModCompatibilityOutcomeV1.Ready,
            OriginalBytesPreserved = true,
        }.WithComputedDigest();
        var readyClass = ready.Classify(profile);
        Require(readyClass.Outcome == ModCompatibilityOutcomeV1.Ready && readyClass.CanContinue,
            "S2B Ready can continue");

        var repairedRule = new ModCompatibilityRuleV1(
            "api-card-selection", "0.111.0", "0.113.1", ModCompatibilityIssueKindV1.RenamedApi,
            "CardSelection.old", "CardSelection.new", "fixture/preflight-harmless/harmless-api-drift.json");
        var repaired = new ModCompatibilityPreflightV1
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            ModId = "fixture-mod",
            ModVersion = "1.0.0",
            SourceAssemblySha256 = sourceDigest,
            RepairedAssemblySha256 = new string('2', 64),
            Outcome = ModCompatibilityOutcomeV1.Repaired,
            Rules = [repairedRule],
            OriginalBytesPreserved = true,
        }.WithComputedDigest();
        var repairedClass = repaired.Classify(profile);
        Require(repairedClass.Outcome == ModCompatibilityOutcomeV1.Repaired && repairedClass.CanContinue,
            "S2B Repaired can continue");

        var unsupportedFixturePath = Path.Combine("tests", "fixtures", "preflight-unsupported", "foundation-binding.json");
        using var fixture = JsonDocument.Parse(File.ReadAllText(unsupportedFixturePath));
        var unsupported = new ModCompatibilityPreflightV1
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            ModId = "fixture-mod",
            ModVersion = "1.0.0",
            SourceAssemblySha256 = sourceDigest,
            Outcome = ModCompatibilityOutcomeV1.Unsupported,
            Issues =
            [
                new ModCompatibilityIssueV1(
                    fixture.RootElement.GetProperty("fixtureId").GetString()!,
                    Enum.Parse<ModCompatibilityIssueKindV1>(fixture.RootElement.GetProperty("kind").GetString()!, true),
                    ModCompatibilityOutcomeV1.Unsupported,
                    fixture.RootElement.GetProperty("member").GetString()!,
                    fixture.RootElement.GetProperty("message").GetString()!,
                    StableCode: fixture.RootElement.GetProperty("stableCode").GetString()!,
                    ReproductionInput: fixture.RootElement.GetProperty("reproductionInput").GetString()!,
                    EvidencePath: fixture.RootElement.GetProperty("evidencePath").GetString()!,
                    FollowUpScope: fixture.RootElement.GetProperty("followUpScope").GetString()!),
            ],
            OriginalBytesPreserved = true,
        }.WithComputedDigest();
        var unsupportedClass = unsupported.Classify(profile);
        Require(unsupportedClass.Outcome == ModCompatibilityOutcomeV1.Unsupported && !unsupportedClass.CanContinue &&
                unsupportedClass.StableCode == "PREFLIGHT-FOUNDATION-001" &&
                !string.IsNullOrWhiteSpace(unsupportedClass.ReproductionInput),
            "S2C Unsupported fixture retains stable stop evidence: " + unsupportedClass.StableCode + " / " + unsupportedClass.ReproductionInput);
        var fixturePaths = new[]
        {
            Path.Combine("tests", "fixtures", "preflight-harmless", "harmless-api-drift.json"),
            Path.Combine("tests", "fixtures", "preflight-unsupported", "legacy-il-transpiler.json"),
            Path.Combine("tests", "fixtures", "preflight-unsupported", "foundation-binding.json"),
            Path.Combine("tests", "fixtures", "preflight-unsupported", "resource-native-extension.json"),
            Path.Combine("tests", "fixtures", "preflight-unsupported", "major-gameplay-change.json"),
            Path.Combine("tests", "fixtures", "preflight-unsupported", "missing-rule.json"),
            Path.Combine("tests", "fixtures", "preflight-stops", "runtime-failure.json"),
            Path.Combine("tests", "fixtures", "preflight-stops", "blocked.json"),
        };
        foreach (var path in fixturePaths)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var expected = root.GetProperty("expectedOutcome").GetString();
            var canContinue = root.GetProperty("canContinue").GetBoolean();
            Require(root.GetProperty("schema").GetString() == "mod-compatibility-fixture/v1" &&
                    !string.IsNullOrWhiteSpace(root.GetProperty("stableCode").GetString()) &&
                    !string.IsNullOrWhiteSpace(root.GetProperty("reproductionInput").GetString()) &&
                    !string.IsNullOrWhiteSpace(root.GetProperty("evidencePath").GetString()) &&
                    !string.IsNullOrWhiteSpace(root.GetProperty("followUpScope").GetString()) &&
                    (expected == "Repaired" ? canContinue : !canContinue),
                "S2C replayable fixture metadata: " + path);
        }
        var invalidSuccess = ready with { ReportDigest = new string('f', 64) };
        var invalidClass = invalidSuccess.Classify(profile);
        Require(invalidClass.Outcome == ModCompatibilityOutcomeV1.RuntimeFailure && !invalidClass.CanContinue,
            "S2B invalid success is RuntimeFailure");
        Require(ModCompatibilityClassifierV1.Classify(null, profile).Outcome == ModCompatibilityOutcomeV1.Blocked &&
                ModCompatibilityClassifierV1.Classify(ready, null).Outcome == ModCompatibilityOutcomeV1.Blocked,
            "S2B missing report/profile is Blocked");

        return failures;
    }
}
