# S6A / CV-4 P3Makoto native bootstrap (2026-11-20)

Date: 2026-11-20 (Asia/Shanghai)

## Classification

**PARTIAL**. A fresh 0.113.1 process loaded the profile-bound dependency closure, selected `CHARACTER.MAKOTO_YUKI`, initialized the P3 content registry, and completed a real native `Death`. Teardown retained registry cleanup and host/task state cleanup, while observer detachment and collectible runtime teardown remained `RUNTIME_FAILURE`. The process exited normally and emitted no false terminal.

## Canonical input

| Field | Value |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1`, commit `d09d48e5` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Mod | `P3MakotoMod@1.0.5` |
| Dependency closure | `BaseLib@v3.4.8`, `STS2-RitsuLib@0.6.14 compat/0.113.0`, `P3MakotoMod@1.0.5`, `BaseLibCompatibilityHelper` |
| Seed | `CV4_P3_HEADLESS_E014362_01` |
| Build | `.build/native-build/s6a-selector-probe-20261120-r4/build-manifest.json` |
| NativeChoices source hash | `F287B105B18C25664F39652F2489794E5554AE290B8411B98165A0432720CAFC` |

## Lifecycle result

| Boundary | Result |
|---|---|
| Registration | `PASS`, 453 Powers, 395 Cards, 48 Relics, 1 Character loaded |
| Role selection | `PASS`, `CHARACTER.MAKOTO_YUKI` |
| Initialization | `PASS`, 12 actions dispatched and confirmed, trace `DataComplete=true` |
| HeftyTablet choice | `PASS`, native `FromChooseACardScreen` request/resolved/returned recorded |
| Terminal observed | `Death`, raw exit `0`, last boundary `EndTurn:12` |
| Teardown | `RUNTIME_FAILURE`, `observerDetached=false`, `runtimeAlcTeardown=false`; registry, pending-task, host references and residual patch ownership checks passed |
| S6A stage | `PARTIAL` |

## Evidence

- Run manifest and process record `.build/runs/s6a-selector-probe-20261120-r4/run-manifest.json` and `process.json`
- Lifecycle fixture `.build/runs/s6a-selector-probe-20261120-r4/foundation-fixture.json`
- Cleanup evidence `.build/runs/s6a-selector-probe-20261120-r4/foundation-cleanup.json`
- Native trace `.build/runs/s6a-selector-probe-20261120-r4/trace.jsonl`
- Build manifest `.build/native-build/s6a-selector-probe-20261120-r4/build-manifest.json`

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/hefty-tablet-regression-fixed-20261120-config/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/s6a-selector-probe-20261120-r4/build-manifest.json `
  -OutputDirectory .build/runs/s6a-selector-probe-20261120-r4 `
  -Scenario foundation-fixture -Seed CV4_P3_HEADLESS_E014362_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

## Follow-up scope

Carry the stable teardown failure into S6C interaction-risk and lineage reporting. Keep the HeftyTablet selector fix in the S6A build lineage. The next stage exercises first battle, one reward boundary, leave-combat, and cleanup with a real terminal result.

