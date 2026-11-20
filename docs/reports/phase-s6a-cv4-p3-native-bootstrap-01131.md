# S6A / CV-4 P3Makoto native bootstrap

Date: 2026-11-19 (Asia/Shanghai)

## Classification

**RUNTIME_FAILURE** with stable process crash `RUN-E-PROCESS` (`0xC0000005`). The profile-bound native runner loaded the configured closure far enough to enter `STS2-RitsuLib` initialization, then the Godot `FileAccess` static constructor crashed inside `ModDataStore`. No role selection, P3 initializer completion, teardown, Victory, or Death was observed.

The same crash was reproduced in independent fresh processes for Primary, Repeat, Replay, Failure, plus a separately dispatched native retry. No path emitted a false terminal. Stability is `PASS` for the failure classification.

## Canonical input

| Field | Value |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1`, commit `d09d48e5`, main assembly hash `358281912` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Mod | `P3MakotoMod@1.0.5` |
| Dependency selection | `STS2-RitsuLib compat/0.113.0` authorized by `native-game-full-run-01131-current-workshop` runtime evidence |
| Seed | `CV4_P3_S6A_01` |

The native config, Ready preflight, runtime-evidence resolution, and all run manifests are retained under the paths in the machine-readable evidence file [`phase-s6a-cv4-p3-native-bootstrap-01131.json`](phase-s6a-cv4-p3-native-bootstrap-01131.json).

## Fresh-process result

| Path | Run directory | Raw exit | Stop | Lifecycle boundary |
|---|---|---:|---|---|
| Primary | `.build/runs/cv4-s6a-native-manual-20261119-r5` | `-1073741819` (`0xC0000005`) | `ProcessCrashed` / `RuntimeFailure` | RitsuLib initialization crash |
| Repeat | `.build/runs/cv4-s6a-native-manual-20261119-repeat` | `-1073741819` | `ProcessCrashed` / `RuntimeFailure` | same |
| Replay | `.build/runs/cv4-s6a-native-manual-20261119-replay` | `-1073741819` | `ProcessCrashed` / `RuntimeFailure` | same, replay boundary unreachable |
| Failure | `.build/runs/cv4-s6a-native-manual-20261119-failure` | `-1073741819` | `ProcessCrashed` / `RuntimeFailure` | same, controlled failure boundary unreachable |

The independent retry at `.build/runs/cv4-s6a-native-retry-20261119-131254-983-d636d05a` reproduced the same raw exit and stack. The stderr stack ends at `Godot.FileAccess..cctor`, `STS2RitsuLib.Data.ModDataStore.InitializeGlobal`, and `STS2RitsuLib.RitsuLibFramework.Initialize`. The process also reported that `BaseLibCompatibilityHelper` was not configured in the fixture. That dependency warning is retained as an input defect, while the access violation is the observed native failure.

## Gate result

| Gate | Result | Reason |
|---|---|---|
| Foundation | `PARTIAL` | The shared foundation matrix still has unresolved BaseLib/Minion lifecycle semantics. |
| Role selection | `UNSUPPORTED` | The process crashed before a role identity was emitted. |
| Initialization | `RUNTIME_FAILURE` | RitsuLib startup reached native Godot `FileAccess` and crashed. |
| Teardown | `RUNTIME_FAILURE` | Process termination prevented teardown evidence. |
| Flow | `UNSUPPORTED` | Native action and terminal were unreachable. |
| Content | `UNSUPPORTED` | No native registration/lifecycle checkpoints were emitted. |
| Stability | `PASS` | Primary, Repeat, Replay, Failure, and retry agree on the same crash classification. |

## Runner repair

`tools/native-run/run-native-slice.ps1` now defines `Get-TextSha256` before the canonical-profile preflight path first calls it. The repair removes a deterministic script-order failure and does not change frozen inputs or runtime semantics. The native build was rebuilt as `.build/native-build/cv4-p3-s6a-runnerfix` so its manifest includes the repaired script hash.

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/cv4-s6a-native-manual-20261119/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/cv4-p3-s6a-runnerfix/build-manifest.json `
  -OutputDirectory .build/runs/cv4-s6a-native-manual-20261119-r5 `
  -Scenario foundation-fixture `
  -Seed CV4_P3_S6A_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

## Follow-up status

The `Godot.FileAccess..cctor` crash was resolved by commit `e014362` through the Headless Godot adapter. A fresh build bound to that commit and the same canonical profile reached a real `Death` in the P3 foundation fixture. The original crash remains retained as historical S6A evidence and no longer blocks later P3 execution.

Current follow-up evidence and the remaining independent `HeftyTablet` card-selection failure are recorded in [`phase-s6c-cv4-p3-stability-01131.md`](phase-s6c-cv4-p3-stability-01131.md).
