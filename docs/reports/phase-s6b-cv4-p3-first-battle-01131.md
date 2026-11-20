# S6B / CV-4 P3Makoto first battle boundary

Date: 2026-11-19 (Asia/Shanghai)

## Classification

**RUNTIME_FAILURE** with stable `RUN-E-PROCESS` (`0xC0000005`) on the fixed seed `CV4_P3_S6B_01`. The fresh native process crashes during RitsuLib startup before role selection and before any first-battle action. Primary and Repeat agree on the same stop. No Victory or Death was emitted.

## Evidence

| Path | Run directory | Raw exit | Boundary |
|---|---|---:|---|
| Primary | `.build/runs/cv4-s6b-native-primary-20261119` | `-1073741819` (`0xC0000005`) | RitsuLib initialization |
| Repeat | `.build/runs/cv4-s6b-native-repeat-20261119` | `-1073741819` (`0xC0000005`) | same |

The stderr stack ends at `Godot.FileAccess..cctor`, `STS2RitsuLib.Data.ModDataStore.InitializeGlobal`, and `STS2RitsuLib.RitsuLibFramework.Initialize`. The run manifests and retention manifests are retained as `RuntimeFailure`.

## Boundary result

| Required boundary | Result | Reason |
|---|---|---|
| Role selection | `UNSUPPORTED` | Initialization crashed before a role identity. |
| First battle | `UNSUPPORTED` | No combat room or native action was reached. |
| Reward boundary | `UNSUPPORTED` | No battle victory occurred. |
| Leave combat | `UNSUPPORTED` | No combat lifecycle was entered. |
| Cleanup | `RUNTIME_FAILURE` | Process crash prevented cleanup evidence. |
| Flow gate | `UNSUPPORTED` | There is no actual native Victory or Death. |

This stage does not promote the user-observed `RunVictory` compatibility observation into structured flow evidence. The only accepted result here is the fresh-process crash with its reproduction input.

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/cv4-s6a-native-manual-20261119/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/cv4-p3-s6a-runnerfix/build-manifest.json `
  -OutputDirectory .build/runs/cv4-s6b-native-primary-20261119 `
  -Scenario foundation-fixture -Seed CV4_P3_S6B_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

## Follow-up status

The startup crash recorded here is historical. Commit `e014362` adds the Headless Godot adapter, and a fresh build now crosses RitsuLib initialization and reaches a real P3 `Death` under the canonical profile.

Continue with the current S6C follow-up report. The remaining runtime issue is a separate `HeftyTablet` card-selection `RUN-E-ENGINE` failure on another seed.
