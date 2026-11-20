# S6B / CV-4 P3Makoto first battle boundary

Date: 2026-11-20 (Asia/Shanghai)

## Classification

**PARTIAL**. The fresh canonical S6B process crossed registration and initialization, entered the first combat, and emitted a real native `Death` at `EndTurn:12`. The fixed end-turn policy reached the terminal before a battle victory, so reward generation and leave-combat were `UNSUPPORTED` for this input. Cleanup cleared the registry, pending task state, host references, and residual patch ownership. Observer detachment and collectible runtime teardown remained `RUNTIME_FAILURE` with a retained cleanup record.

## Historical S6B crash

The pre-Headless-Godot pair remains retained at `.build/runs/cv4-s6b-native-primary-20261119/run-manifest.json` and `.build/runs/cv4-s6b-native-repeat-20261119/run-manifest.json`. Both used `CV4_P3_S6B_01`, exited `0xC0000005` during `Godot.FileAccess` initialization, and are historical `RUNTIME_FAILURE` evidence.

## Current canonical run

| Field | Result |
|---|---|
| Build | `.build/native-build/s6b-cv4-p3-20261120/build-manifest.json` |
| Build source revision | `6492bd1c2beac557a5b6978613d0ec31ef1f3f2f` |
| Run | `.build/runs/s6b-cv4-p3-20261120-primary/` |
| Seed | `CV4_P3_S6B_01` |
| Raw exit / stop | `0` / `Completed` |
| Terminal | `Death` |
| First-battle boundary | `PASS`, `first-battle-opening` and combat history recorded |
| Actions | `12` dispatched, `12` confirmed |
| State/RNG/trace | `RUNTIME_FAILURE`, run flags are complete but the direct reviewer rejects the fixture projection with `Runtime RNG inventory mismatch` |
| Reward boundary | `UNSUPPORTED`, no victory before the real terminal |
| Leave combat | `UNSUPPORTED`, combat loss ended the slice |
| Cleanup | `PARTIAL`, registry/pending-task/host cleanup passed, observer/ALC teardown failed |

The trace records `battle-loss-start`, `battle-loss-confirmed`, `death`, `terminal-stamp`, and `terminal-contract`. The terminal contract confirms a real native Death and zero additional dispatch after the terminal. The direct evidence review remains a typed runtime failure for the foundation fixture RNG projection.

## Direct evidence review

`	ext
dotnet .build/native-build/s6b-cv4-p3-20261120/bin/Release/net9.0/SimulatorLab.NativeRun.dll --review .build/runs/s6b-cv4-p3-20261120-primary
Runtime RNG inventory mismatch
`

The run retains complete state, RNG, and trace files. The reviewer failure is recorded as a fixture projection defect and remains in scope for S6C lineage aggregation.

## Evidence paths

- Run manifest and result `.build/runs/s6b-cv4-p3-20261120-primary/run-manifest.json` and `result.json`
- Native trace `.build/runs/s6b-cv4-p3-20261120-primary/trace.jsonl`
- Final state `.build/runs/s6b-cv4-p3-20261120-primary/final-state.json`
- Cleanup `.build/runs/s6b-cv4-p3-20261120-primary/foundation-cleanup.json`
- Canonical input `.build/runs/s6b-cv4-p3-20261120-primary/canonical-input.json`

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/hefty-tablet-regression-fixed-20261120-config/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/s6b-cv4-p3-20261120/build-manifest.json `
  -OutputDirectory .build/runs/s6b-cv4-p3-20261120-primary `
  -Scenario foundation-fixture -Seed CV4_P3_S6B_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

## Follow-up scope

Carry the stable teardown classification and the explicit reward/leave-combat stops into S6C lifecycle and interaction-risk aggregation. A later input can exercise a real victory reward boundary without changing this retained S6B result.
