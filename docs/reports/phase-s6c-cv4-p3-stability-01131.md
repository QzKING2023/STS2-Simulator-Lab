# S6C / CV-4 P3Makoto lifecycle and stability update

Date: 2026-11-19 (Asia/Shanghai)

## Historical S6C failure

The original S6C cohort used profile `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1`, profile digest `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067`, game `0.113.1` commit `d09d48e5`, snapshot `workshop-snapshot-20261116-135113`, seed `CV4_P3_S6C_01`, runtime family `sts2-0.113.x`, data profile `sts2-data-0.113.1`, and runtime evidence `native-game-full-run-01131-current-workshop`.

Primary, Repeat, Replay, and Failure all exited with `-1073741819` (`0xC0000005`) during `Godot.FileAccess..cctor` from `STS2RitsuLib.Data.ModDataStore.InitializeGlobal`. The retained run directories are:

| Path | Run directory | Stop |
|---|---|---|
| Primary | `.build/runs/cv4-s6c-primary-20261119` | `ProcessCrashed` |
| Repeat | `.build/runs/cv4-s6c-repeat-20261119` | `ProcessCrashed` |
| Replay | `.build/runs/cv4-s6c-replay-20261119` | `ProcessCrashed` |
| Failure | `.build/runs/cv4-s6c-failure-20261119` | `ProcessCrashed` |

The historical gate result was Foundation `PARTIAL`, Flow `UNSUPPORTED`, Content `UNSUPPORTED`, and Stability `PASS`. Registration, initialization, and teardown were `RUNTIME_FAILURE`; role selection, combat, reward, and leave-combat were `UNSUPPORTED`.

This evidence remains the historical record for the pre-`e014362` runner. Its machine-readable files remain unchanged: [`phase-s6c-cv4-p3-lifecycle-matrix-01131.json`](phase-s6c-cv4-p3-lifecycle-matrix-01131.json), [`phase-s6c-cv4-p3-interaction-risk-01131.json`](phase-s6c-cv4-p3-interaction-risk-01131.json), and [`phase-s6c-cv4-p3-state-rng-trace-01131.json`](phase-s6c-cv4-p3-state-rng-trace-01131.json).

## Resolution verification

Commit `e0143622f2030e4e65871634a3c355c29b4f054f` adds the Headless Godot adapter and native tripwire. A fresh build bound to that commit completed with 0 errors and 12 warnings. Its manifest records `sourceRevision=e0143622f2030e4e65871634a3c355c29b4f054f` at `.build/native-build/headless-godot-e014362/build-manifest.json`.

The Core suite passed all 260 contract checks, including the Headless Godot and native tripwire checks.

Using the same canonical profile and seed `CV4_P3_HEADLESS_01`, the new primary and repeat runs both completed without the old crash:

| Path | Run directory | Terminal | Stop | Raw exit | Last boundary |
|---|---|---|---|---:|---|
| Primary | `.build/runs/verify-headless-p3-e014362-same-seed-20261119` | `Death` | `Completed` | `0` | `EndTurn:11` |
| Repeat | `.build/runs/verify-headless-p3-e014362-same-seed-repeat-20261119` | `Death` | `Completed` | `0` | `EndTurn:11` |

Both runs contain complete state, RNG, and trace evidence. Their stderr contains no `FileAccess`, `0xC0000005`, native tripwire, or crash signal.

## Current classification

| Area | Status | Evidence |
|---|---|---|
| `Godot.FileAccess..cctor` startup crash | `RESOLVED` | e014362 build and same-seed primary/repeat |
| P3 narrow flow slice | `REAL DEATH` | `EndTurn:11`, raw exit `0` |
| Foundation gate | `PARTIAL` | Existing CV-5 foundation matrix |
| Complete content gate | `OPEN` | Full P3 content matrix remains to be run |

A different seed, `CV4_P3_HEADLESS_E014362_01`, reached a separate `RUN-E-ENGINE` failure in `HeftyTablet → CardSelectCmd.FromChooseACardScreen`. Its evidence is retained at `.build/runs/verify-headless-p3-e014362-primary-20261119`. This is the current runtime issue for that path and does not reopen the resolved `Godot.FileAccess..cctor` crash.

## Next entry

Continue P3 content and interaction coverage, then isolate the `HeftyTablet` card-selection failure on its own seed. The old `Godot.FileAccess..cctor` crash is retained for lineage and no longer blocks subsequent work.
