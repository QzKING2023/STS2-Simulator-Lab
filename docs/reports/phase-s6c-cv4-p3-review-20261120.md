# S6C / CV-4 review notes

Date: 2026-11-20 (Asia/Shanghai)

## Canonical matrix review

The valid gate matrix uses `.build/native-build/s6c-cv4-p3-head-9203dc9/build-manifest.json`, source revision `9203dc9fe9cfdeb619b954a5bc1f7b3e37f0a232`, profile digest `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067`, and seed `CV4_P3_S6C_01`.

Primary, Repeat, and Replay are independent successful runs with raw exit `0`, `Completed`, real `Death`, `EndTurn:10`, and matching state/RNG/trace digests. Failure is the labelled `runtime-failure` control with raw exit `1`, `RuntimeFailure`, boot boundary, and no terminal. The first attempted S6C build used a 0.111.0 path and failed unrelated compilation. Its output is excluded from gate claims.

## Findings

- Registration, role selection, initialization, and first-battle entry are covered for the three successful paths.
- Reward generation, leave-combat, and visible-policy compatibility are explicit `UNSUPPORTED` stops for this seed.
- Cleanup is `PARTIAL`. Registry, pending-task, and host references clear. Observer detachment and collectible ALC teardown remain false.
- The direct native reviewer returns `Runtime RNG inventory mismatch` for the foundation fixture. Raw state/RNG/trace evidence remains retained with the typed reviewer failure.
- Content coverage remains open beyond the first combat loss slice.

The canonical reports are `phase-s6c-cv4-p3-stability-01131.{md,json}`, `phase-s6c-cv4-p3-lifecycle-matrix-01131.json`, `phase-s6c-cv4-p3-interaction-risk-01131.json`, and `phase-s6c-cv4-p3-state-rng-trace-01131.json`.
