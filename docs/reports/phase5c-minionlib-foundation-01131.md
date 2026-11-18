# S5C / CV-5 MinionLib foundation

## Classification

**PARTIAL** with stable code `MINION-S5C-LIFECYCLE-INCOMPLETE`.

The current `0.113.1` profile contains MinionLib `0.7.0`. A fresh worker process proved profile-bound discovery, assembly ownership, approved snapshot reads, collectible load-context teardown, and write isolation. The minimum native MinionLib action remains unsupported with stable code `MINION-S5C-NATIVE-UNOBSERVED`. The rerun stopped before discovery with `EnvironmentBlocked/MOD-W009` because the profile-bound preflight report was not supplied. No historical `0.111.0` Minion/Shadowverse probe is promoted to current evidence. The overall S5C slice remains partial because isolation is covered while native lifecycle capabilities are unsupported.

The rerun manifest is `.build/runs/mod-worker-20261118-043642-412-19f97555269f4a2aa04dabf496bb0190/run-manifest.json`. The retained discovery/isolation manifest is `.build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/run-manifest.json`.

## Canonical input

- Profile `sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- Game `0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Snapshot `workshop-snapshot-20261116-135113`
- MinionLib `0.7.0`, Workshop ID `3747595039`
- Collector `isolated NativeRun/GameProbe; minion-stage5/v1`

## Capability result

| Capability | Status | Evidence |
| --- | --- | --- |
| Minion registration and summon | Unsupported | `.build/evidence/phase5c/minionlib-foundation.json` |
| Component-card result | Unsupported | `.build/evidence/phase5c/minionlib-foundation.json` |
| Cross-room persistence and rehydration | Unsupported | `.build/evidence/phase5c/minionlib-foundation.json` |
| Combat-end cleanup | Unsupported | `.build/evidence/phase5c/minionlib-foundation.json` |
| Fresh-process dependency and write isolation | Covered | `.build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/run-manifest.json` |

Failure denominator is `5 total = 1 covered + 4 unsupported + 0 runtime failure`, with `0` evaluator errors. The unsupported lifecycle classification uses stable code `MINION-S5C-NATIVE-UNOBSERVED`. The separate fresh-process rerun stop is retained as `RUNTIME_FAILURE/MOD-W009` and does not become a lifecycle success.

## Reproduction

```powershell
pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 `
  -InputFile .build/phase4-minionlib-input.json `
  -BuildManifest .build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/build-manifest.json `
  -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json `
  -Seed S5C-CURRENT-PRIMARY

dotnet build src/SimulatorLab.Core/SimulatorLab.Core.csproj -c Release --no-restore --nologo
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

The focused checks are exposed through `SimulatorLab.Core.Checks.MinionStage5Checks.Run()`. The scalar contract covers the complete lifecycle shape and the explicit unsupported native stop without loading MinionLib into the Core process.
