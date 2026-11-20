# S6C / CV-4 P3Makoto lifecycle and stability gate

Date: 2026-11-20 (Asia/Shanghai)

## Canonical input

- HEAD `9203dc9fe9cfdeb619b954a5bc1f7b3e37f0a232`
- Build `.build/native-build/s6c-cv4-p3-head-9203dc9/build-manifest.json`, source-bound to current HEAD
- Profile `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1`
- Seed `CV4_P3_S6C_01`
- Fixture `.build/runs/hefty-tablet-regression-fixed-20261120-config/foundation-config.json`

## Four-path matrix

| Path | Stop | Terminal | Exit | Boundary | Evidence |
|---|---|---|---:|---|---|
| Primary | `Completed` | `Death` | 0 | `EndTurn:10` | `.build/runs/s6c-cv4-p3-head-9203dc9-primary` |
| Repeat | `Completed` | `Death` | 0 | `EndTurn:10` | `.build/runs/s6c-cv4-p3-head-9203dc9-repeat` |
| Replay | `Completed` | `Death` | 0 | `EndTurn:10` | `.build/runs/s6c-cv4-p3-head-9203dc9-replay` |
| Failure | `RuntimeFailure` / `RUN-E-RUNTIME` | `Unknown` | 1 | `boot` | `.build/runs/s6c-cv4-p3-head-9203dc9-failure` |

Primary, Repeat, and Replay agree on terminal, boundary, and complete state/RNG/trace evidence. Failure is an intentional boot-stop control and emitted no false terminal.

## Gate classification

Foundation is `PARTIAL`. Flow is `PARTIAL` because a real native `Death` was reached. Content is `UNSUPPORTED` for reward, leave-combat, and full P3 content coverage. Stability is `PASS` for the completed three-path cohort and the distinct controlled failure classification.

Lifecycle, interaction-risk, and state/RNG/trace lineage details are in the companion JSON artifacts. Cleanup evidence was emitted for all four runs. Successful paths clear registry, pending-task, and host references, while observer detachment and collectible ALC teardown remain false, so cleanup is `PARTIAL`. Visible-policy compatibility remains unsupported because this is an execution fixture. The successful result guards record `ProgressWrites=3`, `ReplayWrites=0`, and `TelemetryCalls=0`; `ProgressWrites` is the `SkipProgress` interception counter, while isolation evidence reports `shouldSave=false` and `MemorySaveStore`.

## Reproduction

```powershell
$env:SIMULATORLAB_FOUNDATION_FIXTURE='1'
$env:SIMULATORLAB_FOUNDATION_CONFIG=(Resolve-Path '.build/runs/hefty-tablet-regression-fixed-20261120-config/foundation-config.json').Path
pwsh -NoProfile -ExecutionPolicy Bypass -File tools/native-run/run-native-slice.ps1 `
  -BuildManifest .build/native-build/s6c-cv4-p3-head-9203dc9/build-manifest.json `
  -OutputDirectory .build/runs/s6c-cv4-p3-head-9203dc9-primary `
  -Scenario foundation-fixture -Seed CV4_P3_S6C_01 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -PreflightPath .build/evidence/phase6a/cv4-p3-s6a-preflight-ready.json `
  -ResolutionPath .build/evidence/phase6a/cv4-p3-s6a-resolution-runtime-evidence.json `
  -ModId P3MakotoMod -RunKind primary -ProcessTimeoutSeconds 120
```

Failure reproduction adds `-RunKind failure -Control runtime-failure`. Replay uses `-RunKind replay -ReplayPath .build/runs/s6c-cv4-p3-head-9203dc9-primary/route.json`.


## Direct evidence review

The native reviewer returns a typed RNG projection failure for the canonical primary foundation fixture. The three successful raw runs retain complete state/RNG/trace files, but the reviewer gate is `RUNTIME_FAILURE`. The report schema v3 extends the historical v1 record with source-bound build, four-path, cleanup, and reviewer fields.

`	ext
dotnet .build/native-build/s6c-cv4-p3-head-9203dc9/bin/Release/net9.0/SimulatorLab.NativeRun.dll --review .build/runs/s6c-cv4-p3-head-9203dc9-primary
Runtime RNG inventory mismatch
`
