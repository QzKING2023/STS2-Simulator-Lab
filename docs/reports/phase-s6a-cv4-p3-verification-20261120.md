# S6A / CV-4 P3Makoto verification probe

Date: 2026-11-20 (Asia/Shanghai)

## Classification

**RUNTIME_FAILURE** with stable `RUN-E-ENGINE`. The single fresh-process foundation-fixture probe loaded `STS2-RitsuLib` and `P3MakotoMod`, then stopped during foundation initialization because `BaseLib` rejected the configured closure while `BaseLibCompatibilityHelper` was not loaded. No role selection, P3 lifecycle, action, or terminal boundary was emitted.

## Canonical input

| Field | Value |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1`, commit `d09d48e5` |
| Mod | `P3MakotoMod@1.0.5` |
| Seed | `CV4_P3_S6A_01` |
| Build | `.build/native-build/headless-godot-e014362/build-manifest.json` |
| Build source revision | `e0143622f2030e4e65871634a3c355c29b4f054f` |

The profile-bound preflight and runtime-resolution evidence were the retained S6A inputs. The build manifest is retained from the Headless Godot resolution build and predates the current working-tree revision. The run is therefore a diagnostic probe against that retained build.

## Probe result

| Item | Result |
|---|---|
| Raw exit | `1` |
| Stop | `EngineError` |
| Stable code | `RUN-E-ENGINE` |
| Last boundary | `boot` |
| Loaded assemblies | `STS2-RitsuLib` (5), `P3MakotoMod` (1) |
| Blocking error | `BaseLib` dependency rejection for missing `BaseLibCompatibilityHelper` |
| Terminal | `Unknown` |

Evidence is retained under `.build/runs/s6a-probe-20261120/`, including `run-manifest.json`, `process.json`, `stderr.log`, `foundation-fixture.json`, `foundation-lifecycle.json`, and `foundation-cleanup.json`.

The retained lineage checker also passed.

```text
PASS phase6a P3 bootstrap evidence and lineage
```

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/cv4-s6a-native-manual-20261119/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/headless-godot-e014362/build-manifest.json `
  -OutputDirectory .build/runs/s6a-probe-20261120 `
  -Scenario foundation-fixture `
  -Seed CV4_P3_S6A_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

## Follow-up scope

Repair the foundation fixture's `BaseLibCompatibilityHelper` registration/load ordering, then run one fresh S6A target slice with a build whose source manifest matches the active working tree. The retained failure is specific to the fixture dependency boundary and does not reopen the historical `Godot.FileAccess..cctor` crash.
