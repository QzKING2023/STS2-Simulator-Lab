# S6C / CV-4 P3Makoto lifecycle and stability matrix

Date: 2026-11-19 (Asia/Shanghai)

## Classification

**RUNTIME_FAILURE** with stable `RUN-E-PROCESS` (`0xC0000005`) across four independent fresh processes. Primary, Repeat, Replay, and Failure all terminate during the same RitsuLib `ModDataStore` path when Godot `FileAccess` is initialized. The cohort has no native Victory or Death and does not claim one.

## Canonical input and lineage

| Field | Value |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1`, `d09d48e5`, main assembly hash `358281912` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Seed | `CV4_P3_S6C_01` |
| Runtime family | `sts2-0.113.x` |
| Data profile | `sts2-data-0.113.1` |
| Runtime evidence | `native-game-full-run-01131-current-workshop` |

The state/RNG/trace and lineage summary is [`phase-s6c-cv4-p3-state-rng-trace-01131.json`](phase-s6c-cv4-p3-state-rng-trace-01131.json). All four paths carry the same canonical profile, preflight, runtime-evidence resolution, and build lineage.

## Lifecycle matrix

| Checkpoint | Status | Evidence |
|---|---|---|
| Registration | `RUNTIME_FAILURE` | RitsuLib initializer crashed before ModelDb completion |
| Role selection | `UNSUPPORTED` | no character identity emitted |
| Initialization | `RUNTIME_FAILURE` | `Godot.FileAccess..cctor` access violation |
| First battle entry/effect | `UNSUPPORTED` | combat room and action were unreachable |
| Reward boundary | `UNSUPPORTED` | no battle victory occurred |
| Leave combat | `UNSUPPORTED` | combat lifecycle was not entered |
| Teardown | `RUNTIME_FAILURE` | process crashed before cleanup |

The complete machine-readable matrix is [`phase-s6c-cv4-p3-lifecycle-matrix-01131.json`](phase-s6c-cv4-p3-lifecycle-matrix-01131.json). `UNSUPPORTED` entries are deliberate reachability stops. They are not empty or unrun rows.

## Interaction risk

The interaction table is [`phase-s6c-cv4-p3-interaction-risk-01131.json`](phase-s6c-cv4-p3-interaction-risk-01131.json). Registration ordering and cleanup are `RUNTIME_FAILURE`. Role, content, combat, reward, persistence, and visible-policy contracts are `UNSUPPORTED` because the process stopped before their execution boundary.

## Primary / Repeat / Replay / Failure

| Path | Run directory | Raw exit | Stop | Terminal |
|---|---|---:|---|---|
| Primary | `.build/runs/cv4-s6c-primary-20261119` | `-1073741819` (`0xC0000005`) | `ProcessCrashed` | none |
| Repeat | `.build/runs/cv4-s6c-repeat-20261119` | `-1073741819` (`0xC0000005`) | `ProcessCrashed` | none |
| Replay | `.build/runs/cv4-s6c-replay-20261119` | `-1073741819` (`0xC0000005`) | `ProcessCrashed` | none |
| Failure | `.build/runs/cv4-s6c-failure-20261119` | `-1073741819` (`0xC0000005`) | `ProcessCrashed` | none |

Stability is `PASS` because all four fresh processes agree on the raw exit and failure surface. State and RNG digests are deliberately absent because no run state was created. Trace status is `RUNTIME_FAILURE` because the trace file is empty after the initialization crash. No false terminal was emitted.

## Gate rollup

| Gate | Result |
|---|---|
| Foundation | `PARTIAL` |
| Flow | `UNSUPPORTED` |
| Content | `UNSUPPORTED` |
| Stability | `PASS` |

The user-observed `RunVictory` in the runtime compatibility evidence remains package/runtime observation only. It does not close the structured P3 flow or content gates.

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/cv4-s6a-native-manual-20261119/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/cv4-p3-s6a-runnerfix/build-manifest.json `
  -OutputDirectory .build/runs/cv4-s6c-primary-20261119 `
  -Scenario foundation-fixture -Seed CV4_P3_S6C_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

Run the same command in fresh output directories with `-RunKind repeat`, `-RunKind replay`, and `-RunKind failure` to reproduce the cohort.

## Issue #47

This report is the closing evidence for CV-4. The GitHub comment and close operation for issue #47 are external integration actions and are attempted after local verification.
