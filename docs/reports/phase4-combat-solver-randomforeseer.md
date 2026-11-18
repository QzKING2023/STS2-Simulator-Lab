# Phase 4 CombatSolver + RandomForeseer foundation smoke (v0.113.1)

## Status

**PARTIAL**. The original `NATIVE-BUILD-004` was caused by the host's `0.111.0` API seams and historical source locks. The host now compiles against the `0.113.1` game assembly with current binary locks for CombatSolver `0.51.5` and RandomForeseer `0.15.2`. Runtime foundation evidence still stops before a native action because the offline process cannot construct the Godot-native logger used by the Mod initializer.

## Canonical input

- Target game `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`.
- Profile `sts2-0.113.1-workshop-snapshot-20261116-135113`, digest `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`.
- Dependency closure `BaseLib -> BaseLibCompatibilityHelper -> STS2-RitsuLib -> CombatSolver / RandomForeseer`.
- Current binary locks are staged under `.build/pinned-inputs/phase4-current-combatsolver-0.51.5` and `.build/pinned-inputs/phase4-current-foreseer-0.15.2`. The original source locks remain historical and are not reused as current evidence.

## Attempts

| Attempt | Result | Evidence |
| --- | --- | --- |
| historical attempt1 | `RuntimeFailure/NATIVE-BUILD-004` | `.build/runs/phase4-combat-solver-randomforeseer-01131/attempt1-run-manifest.json` |
| historical attempt2 | `RuntimeFailure/NATIVE-BUILD-004` | `.build/runs/phase4-combat-solver-randomforeseer-01131/attempt2-run-manifest.json` |
| current binary build | build `PASS`, native fixture `RuntimeFailure` | `.build/native-build/phase4-current-probe-r4/build-manifest.json`; `.build/runs/phase4-current-baselib-primary-r4/process.json` |

The historical attempts used separate output roots and the same canonical profile. The repaired host now handles the changed selector scope, merchant synchronizer, reward continuation, treasure callback, RunState seed, and optional solver intent-control API. The current fixture reaches Mod initialization before the offline Godot-native logger access violation.

## Evidence required by the slice

- Dependency closure and target profile are recorded in `evidence.json`.
- Intended load order remains `BaseLib`, `STS2-RitsuLib`, `CombatSolver`, `RandomForeseer`. The current build records the current binary artifact hashes.
- Cleanup and minimum action remain `Unobserved` because the Mod initializer crashes before the fixture can close its native lifecycle.

## Reproduction

```powershell
& .\tools\native-run\build-native-run.ps1 -GamePath .build/pinned-inputs/sts2-0.113.1 -HostSource .build/diag/downfall-native-run -OutputRoot <fresh-output> -SolverSnapshot .build/pinned-inputs/phase4-current-combatsolver-0.51.5 -ForeseerSnapshot .build/pinned-inputs/phase4-current-foreseer-0.15.2 -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
```

## Follow-up scope

Provide current 0.113.1 CombatSolver 0.51.5 and RandomForeseer 0.15.2 source/lock inputs or update the native host for the v0.113.1 API, then rerun two fresh-process smoke tests covering load order, ownership, one real action, and cleanup.
