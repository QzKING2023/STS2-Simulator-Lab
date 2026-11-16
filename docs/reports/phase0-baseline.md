# Phase 0 Core baseline and workspace audit

Date: 2026-11-16 (Asia/Shanghai)

## Baseline result

Command:

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
```

Result: **PASS**; exit code `0`; `158` contract checks passed. The complete stdout/stderr capture is retained at `.build/phase0-core-baseline.log` (ignored build evidence).

The real profile was then loaded through `CanonicalInputProfileV1.FromJson` and validated through its public `Validate()` seam. Result: **PASS**, `errors=0`; capture: `.build/phase0-profile-validation.log`.

## Pre-existing workspace state

The workspace was already dirty before phase-zero integration. These paths were preserved and were not reset, cleaned, or overwritten:

- Modified: `GLOSSARY.md`, `README.md`, `docs/README.md`, `docs/adr/README.md`, `docs/mods/MOD_INTEGRATION_EXECUTION_PLAN.md`, `docs/prompts/MOD_ADAPTATION_STAGE_PROMPTS.md`, `docs/prompts/MOD_FULL_RUN_PHASE_PROMPTS.md`, `docs/prompts/NEXT_MOD_ADAPTATION_PROMPT.md`.
- Modified source/checks: `src/SimulatorLab.Core/Mods/DependencyResolver.cs`, `src/SimulatorLab.Core/Mods/ModAdapterConverter.cs`, `src/SimulatorLab.Core/Mods/ModAdapterErrors.cs`, `src/SimulatorLab.Core/RunEvidenceContract.cs`, `tests/SimulatorLab.Core.Checks/Program.cs`.
- Modified runners/maintenance: `tools/maintenance/cleanup-workspace.ps1`, `tools/maintenance/run-workspace-cleanup-task.ps1`, `tools/mod-worker/run-mod-worker.ps1`, `tools/native-run/NativeEvidence.cs`, `tools/native-run/NativePerformancePilot.cs`, `tools/native-run/NativeSearchStudy.cs`, `tools/native-run/NativeSolverCoordinator.cs`, `tools/native-run/NativeSolverGate.cs`, `tools/native-run/NativeSolverParallel.cs`, `tools/native-run/NativeSolverProfile.cs`, `tools/native-run/Program.cs`, `tools/native-run/run-native-slice.ps1`.
- Pre-existing untracked documentation/research/maintenance paths, including ADR-0006 through ADR-0008, the evidence-retention and performance documents, the 0.113.1 research and prompt files, and the maintenance/performance helper files, were also preserved.

The phase-zero additions are separate report/profile files listed in the final phase report. No local game or Workshop bytes were added to Git.

## Classification

`PASS` for the Core baseline and profile validation. No test failure, `BLOCKED`, or `Unrun` state was observed in this baseline.
