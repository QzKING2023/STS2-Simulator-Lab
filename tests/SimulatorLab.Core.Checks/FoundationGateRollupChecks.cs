using SimulatorLab.Core;

namespace SimulatorLab.Core.Checks;

public static class FoundationGateRollupChecks
{
    public static void Run(Action<string, bool> check)
    {
        // This rollup validates the retained S0/S5 evidence package. Current
        // S1 evidence uses the profile-bound S6 reports instead.
        var profile = CanonicalInputProfileV1.FromJson(File.ReadAllText("docs/reports/phase0-canonical-input-profile-01131-current.json"));
        var capabilities = new[]
        {
            new FoundationCapabilityEvidenceV1("registration-initialization-action-cleanup", "BaseLib", FoundationRollupLineage.Current, FoundationRollupStatus.RuntimeFailure, "RUN-E-PROCESS", ".build/evidence/phase5a/baselib-stage5-evidence.json", "dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore -- --write-baselib-evidence", true, false, "0.113.1 BaseLibMain.Initialize reached; Godot native construction crashed before action and cleanup."),
            new FoundationCapabilityEvidenceV1("exact-variant-hook-registration-persistence-cleanup", "STS2-RitsuLib", FoundationRollupLineage.Current, FoundationRollupStatus.Unsupported, "MOD-W003", ".build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json", "pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 -InputFile .build/phase4-ritsulib-input.json", true, false, "No exact compat/0.113.1 variant in the current snapshot."),
            new FoundationCapabilityEvidenceV1("minion-component-cross-room-isolation", "MinionLib", FoundationRollupLineage.Current, FoundationRollupStatus.Partial, "FOUNDATION-ACTION-UNOBSERVED", ".build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/run-manifest.json", "pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 -InputFile .build/phase4-minionlib-input.json", true, false, "Fresh worker discovery and collectible isolation passed; native lifecycle action remains unobserved."),
            new FoundationCapabilityEvidenceV1("historical-foundation-baseline", "BaseLib/RitsuLib/MinionLib", FoundationRollupLineage.Historical, FoundationRollupStatus.Pass, "HISTORICAL-0.111.0", "docs/reports/phase4-foundation-smoke.md", "dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore", false, false, "Retained 0.111.0 evidence only."),
            new FoundationCapabilityEvidenceV1("watcher-stage5-and-stage6-regression", "Watcher", FoundationRollupLineage.Regression, FoundationRollupStatus.Unsupported, "MOD-010", "docs/reports/phase5-watcher-primary-repeat-failure-01131.md", "dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore", false, false, "Current snapshot omits Watcher; historical evidence is affected."),
            new FoundationCapabilityEvidenceV1("minion-stage9-stage10-regression", "MinionLib/Shadowverse", FoundationRollupLineage.Regression, FoundationRollupStatus.Pass, "STAGE10-PASS", "docs/mods/stage-reports/10-full-compatibility-matrix.md", "dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore", false, false, "Historical 0.111.0 lifecycle evidence retained as regression context."),
            new FoundationCapabilityEvidenceV1("adapter-contract-regression", "CrossVersionCompat", FoundationRollupLineage.Regression, FoundationRollupStatus.Pass, "PREFLIGHT-CONTRACT-PASS", "tests/SimulatorLab.Core.Checks/Program.cs", "dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore", false, false, "Existing profile-bound adapter and preflight checks pass."),
        };
        var rollup = FoundationGateRollupV1.Evaluate(profile, capabilities);
        check("S5D foundation rollup is partial with explicit current failures", rollup.GateStatus == FoundationRollupStatus.Partial && rollup.StableErrorCode == "FOUNDATION-GATE-PARTIAL");
        check("S5D failure denominator counts current capabilities", rollup.FailureDenominator.CurrentRequired == 3 && rollup.FailureDenominator.CurrentPartial == 1 && rollup.FailureDenominator.CurrentUnsupported == 1 && rollup.FailureDenominator.CurrentRuntimeFailure == 1);
        check("S5D keeps historical and regression evidence outside current gate", rollup.FailureDenominator.Historical == 1 && rollup.FailureDenominator.Regression == 3);
        check("S5D rollup has no unresolved unrun or blocked entries", rollup.FailureDenominator.Unrun == 0 && rollup.FailureDenominator.Blocked == 0 && rollup.Validate(profile).Count == 0);
        check("S5D rollup digest is deterministic", FoundationGateRollupV1.FromJson(rollup.ToJson()).ToJson() == rollup.ToJson());
    }
}
