# Phase 4 CombatSolver + RandomForeseer foundation smoke (v0.113.1)

## Status

**RUNTIME_FAILURE** with stable code `NATIVE-BUILD-004`. Two independent build attempts bound to the canonical profile failed before a launcher process could start. No `PASS`, `BLOCKED`, or `Unrun` result is emitted.

## Canonical input

- Target game `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`.
- Profile `sts2-0.113.1-workshop-snapshot-20261116-135113`, digest `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`.
- Dependency closure `BaseLib -> BaseLibCompatibilityHelper -> STS2-RitsuLib -> CombatSolver / RandomForeseer`.
- Current manifest identifies CombatSolver `0.51.5` and RandomForeseer `0.15.2`. The only source locks available to the native build are historical CombatSolver `0.50.1` and RandomForeseer `0.13.19`, so their lineage remains affected evidence.

## Attempts

| Attempt | Result | Evidence |
| --- | --- | --- |
| attempt1 | `RuntimeFailure/NATIVE-BUILD-004` | `.build/runs/phase4-combat-solver-randomforeseer-01131/attempt1-run-manifest.json` |
| attempt2 | `RuntimeFailure/NATIVE-BUILD-004` | `.build/runs/phase4-combat-solver-randomforeseer-01131/attempt2-run-manifest.json` |

Both attempts used separate output roots and the same canonical profile. The build log records target API drift, including missing `IntentForecaster.IsKnownConstantIntent`, `CardSelectCmd.UseSelector`, merchant wrapper APIs, and `void` versus `Task` signatures. These errors occur before fresh-process startup.

## Evidence required by the slice

- Dependency closure and target profile are recorded in `evidence.json`.
- Intended load order is recorded as `BaseLib`, `STS2-RitsuLib`, `CombatSolver`, `RandomForeseer`. No runtime load event was observed because compilation failed.
- Assembly ownership is recorded. Historical solver/foreseer inputs are explicitly marked affected and are not promoted to v0.113.1 evidence.
- Cleanup and minimum action are `Unobserved` and `Not reached` due to the build prerequisite failure.

## Reproduction

```powershell
& .\tools\native-run\build-native-run.ps1 -GamePath .build/pinned-inputs/sts2-0.113.1 -HostSource .build/diag/downfall-native-run -OutputRoot <fresh-output> -SolverSnapshot .build/pinned-inputs/t2t5-combatsolver-20261114-final -ForeseerSnapshot .build/pinned-inputs/t2t5-foreseer-20261114-final -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
```

## Follow-up scope

Provide current 0.113.1 CombatSolver 0.51.5 and RandomForeseer 0.15.2 source/lock inputs or update the native host for the v0.113.1 API, then rerun two fresh-process smoke tests covering load order, ownership, one real action, and cleanup.
