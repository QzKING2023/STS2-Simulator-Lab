# S6A / P3Makoto native bootstrap on the `0.113.1` profile

> Superseded for directory-blocking decisions by [`mod-runtime-compatibility-01131.md`](mod-runtime-compatibility-01131.md) and ADR-0010. This report remains retained historical evidence for the earlier run that had no runtime compatibility attestation.

Date: 2026-11-19 (Asia/Shanghai)

## Classification

**UNSUPPORTED at the profile-bound preflight boundary.** The current S1
canonical profile and a fresh native build were used for the P3 worker. The
worker stopped before loading `P3MakotoMod` because the frozen snapshot has no
exact `STS2-RitsuLib/compat/0.113.1` variant. P3 also has no explicit source
game-version evidence in its manifest, `compat-target`, or assembly metadata.

This closes the S6A diagnostic slice with a reproducible stop. No native
character selection, initialization, teardown, flow gate, content gate, or
terminal result is claimed.

## Canonical input

| Field | Value |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1`, commit `d09d48e5`, main assembly hash `358281912` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Mod | `P3MakotoMod@1.0.5`, Workshop `3837782508` |
| Build | `.build/native-build/cv4-p3-s1/build-manifest.json` |
| Preflight | `.build/evidence/phase6a/p3-preflight-s1.json` |

The older S0 profile and its `bb2bbf9d…` evidence remain historical/affected
lineage. They are not reused for this slice.

## Fresh-process diagnostic probes

These probes exercise only the profile-bound preflight stop and its repeatability.
They do not claim the S6C stability/content gate because native loading was
unreachable.

| Path | Run directory | Classification | Stable code | Native action |
|---|---|---|---|---|
| Primary | `.build/runs/mod-worker-20261119-020132-768-1ce8f91c395c4131b1dda214d016b186` | `RuntimeFailure` with `Unsupported` preflight stop | `MOD-W003` / `SNAPSHOT-VARIANT-UNSUPPORTED` | Unobserved |
| Repeat | `.build/runs/mod-worker-20261119-020219-926-e1af05ef50264f67acec7a8e5339f76d` | `RuntimeFailure` with `Unsupported` preflight stop | `MOD-W003` / `SNAPSHOT-VARIANT-UNSUPPORTED` | Unobserved |
| Replay | `.build/runs/mod-worker-20261119-020221-731-f318ca0d4ff249d1b8a7b93cbe70663f` | `RuntimeFailure` with `Unsupported` preflight stop | `MOD-W003` / `SNAPSHOT-VARIANT-UNSUPPORTED` | Unobserved |
| Failure | `.build/runs/mod-worker-20261119-020223-575-d59c701bbbd1454ba2f08047024f8ee3` | Controlled missing-preflight failure | `MOD-W001` | Unobserved |

Primary, Repeat, and Replay carry the same S1 profile digest, dependency
closure, preflight report digest, and exact-variant stop. The Failure path
retains the same profile and resolution lineage while deliberately omitting
the preflight report. No path emitted a false `RunVictory` or `Death`.

The worker process reports an outer `RuntimeFailure` because the launcher exits
nonzero when continuation is refused. The inner preflight outcome is the
deliberate `Unsupported` stop, and that inner classification determines the
compatibility gate result.

## Gate result

| Gate | Result | Reason |
|---|---|---|
| Source identity | `UNSUPPORTED` | P3 has no explicit source-version evidence |
| Dependency preflight | `UNSUPPORTED` | Exact RitsuLib `0.113.1` variant is absent |
| Flow | `UNSUPPORTED` | Native action was unreachable |
| Content | `UNSUPPORTED` | Static units remain without lifecycle evidence |
| Stop stability | `PASS` | Primary, Repeat, and Replay agree on the stop classification |

## Follow-up

Acquire an exact profile-bound RitsuLib `0.113.1` variant or an independently
evidenced bridge, and obtain explicit P3 source-version evidence. Then rebuild
the S1 profile-bound worker/native inputs and rerun S6A before starting S6B.

## Reproduction

```powershell
pwsh -NoProfile -File tools/native-run/build-native-run.ps1 `
  -GamePath .build/pinned-inputs/sts2-0.113.1 `
  -HostSource .build/diag/downfall-native-run `
  -OutputRoot .build/native-build/cv4-p3-s1 `
  -SolverSnapshot .build/pinned-inputs/phase4-current-combatsolver-0.51.5 `
  -ForeseerSnapshot .build/pinned-inputs/phase4-current-foreseer-0.15.2 `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json

pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 `
  -InputFile .build/mod-worker-input-01131-p3-s1.json `
  -BuildManifest .build/native-build/cv4-p3-s1/build-manifest.json `
  -CanonicalProfilePath docs/reports/phase1-canonical-input-profile-01131-s1.json `
  -Seed STS2-01131-CURRENT-PRIMARY

pwsh -NoProfile -File tools/validation/verify-phase6a-p3.ps1
```
