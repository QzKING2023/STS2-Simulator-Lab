# S5D / CV-5 foundation gate rollup

> The exact-directory classification below predates the profile-bound runtime compatibility evidence in [`mod-runtime-compatibility-01131.md`](mod-runtime-compatibility-01131.md). Retain this rollup as historical lineage. Current resolver and worker decisions use ADR-0010 when the evidence file validates.

## Classification

**PARTIAL** with stable code `FOUNDATION-GATE-PARTIAL`. The current `0.113.1` foundation denominator has three required capability groups. BaseLib reaches registration and initializer entry, then ends in `RUNTIME_FAILURE/RUN-E-PROCESS` before the minimum action and cleanup. RitsuLib stops as `UNSUPPORTED/SNAPSHOT-VARIANT-UNSUPPORTED` because the exact `compat/0.113.1` directory is absent. MinionLib has profile-bound worker discovery and isolation, while the native lifecycle remains `PARTIAL/MINION-S5C-LIFECYCLE-INCOMPLETE`.

The rollup keeps historical `0.111.0` evidence and regression checks visible. Current-profile foundation success counts only current-profile evidence. The rollup denominator contains no `BLOCKED` or `Unrun` capability. Unsupported prerequisites are retained with their stable stop codes and reproduction paths.

## Canonical profile

| Field | Value |
| --- | --- |
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113` |
| Profile digest | `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a` |
| Game | `0.113.1`, commit `d09d48e5`, main assembly hash `358281912` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Snapshot content / manifest | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| Configuration | `public-beta;single-player;offline;phase-zero-current-workshop` |
| Seeds | `STS2-01131-CURRENT-PRIMARY`, `STS2-01131-CURRENT-REPEAT` |
| Dependency closure | `BaseLib`, `BaseLibCompatibilityHelper`, `MinionLib`, `STS2-RitsuLib` plus the frozen profile closure |
| Adapter / collector | `native-run/0.113.x` / `native-run-collector/v1` |
| Collector boundary | profile-bound worker/native scalar evidence |

## Foundation capability matrix

| Lineage | Capability group | Status | Stable code | Evidence |
| --- | --- | --- | --- | --- |
| Current | BaseLib and CompatibilityHelper registration, initialization, minimum action, cleanup | `RUNTIME_FAILURE` | `RUN-E-PROCESS` | [`phase5a-baselib-foundation-20261118.md`](phase5a-baselib-foundation-20261118.md), [machine evidence](../../.build/evidence/phase5a/baselib-stage5-evidence.json) |
| Current | RitsuLib exact variant, hook, registration, persistence, cleanup | `UNSUPPORTED` | `SNAPSHOT-VARIANT-UNSUPPORTED` | [`phase5b-ritsulib-foundation-01131.md`](phase5b-ritsulib-foundation-01131.md), [machine evidence](../../.build/evidence/phase5b/ritsulib-foundation-01131.json) |
| Current | MinionLib minion, component, cross-room lifecycle and isolation | `PARTIAL` | `MINION-S5C-LIFECYCLE-INCOMPLETE` | [`phase5c-minionlib-foundation-01131.md`](phase5c-minionlib-foundation-01131.md), [machine evidence](../../.build/evidence/phase5c/minionlib-foundation.json) |
| Historical | Retained `0.111.0` BaseLib/RitsuLib/MinionLib foundation evidence | `PASS` | `HISTORICAL-0.111.0` | [`phase4-foundation-smoke.md`](phase4-foundation-smoke.md) |
| Regression | Watcher reward, teardown, and current-profile stop checks | `UNSUPPORTED` | `MOD-010` | [`phase5-watcher-primary-repeat-failure-01131.md`](phase5-watcher-primary-repeat-failure-01131.md) |
| Regression | Historical Minion/Shadowverse lifecycle checks | `PASS` | `STAGE10-PASS` | [`10-full-compatibility-matrix.md`](../mods/stage-reports/10-full-compatibility-matrix.md) |
| Regression | Profile-bound adapter and preflight contract checks | `PASS` | `PREFLIGHT-CONTRACT-PASS` | [`Program.cs`](../../tests/SimulatorLab.Core.Checks/Program.cs) |

## Failure denominator

The machine-checkable `foundation-gate-rollup/v1` contract is implemented in [`FoundationGateRollup.cs`](../../src/SimulatorLab.Core/Mods/FoundationGateRollup.cs) and exercised by [`FoundationGateRollupChecks.cs`](../../tests/SimulatorLab.Core.Checks/FoundationGateRollupChecks.cs).

| Bucket | Count |
| --- | ---: |
| Current required capability groups | 3 |
| Current `PASS` | 0 |
| Current `PARTIAL` | 1 |
| Current `UNSUPPORTED` | 1 |
| Current `RUNTIME_FAILURE` | 1 |
| Historical entries retained | 1 |
| Regression entries | 3 |
| Unrun | 0 |
| Blocked | 0 |

The gate remains `PARTIAL` until BaseLib observes a minimum action and cleanup, RitsuLib receives a profile-bound exact variant or an independently evidenced bridge, and MinionLib observes native minion/component/cross-room lifecycle checkpoints. The existing Watcher, Minion, and adapter checks remain regression context. They do not promote current foundation evidence.

## Reproduction and verification

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore -- --write-baselib-evidence
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

Current stable stops are reproducible from the S5A, S5B, and S5C reports and their machine evidence. The full Core checks report `PASS all 240 contract checks` after the S5D checks are included.

## Scope boundary

This rollup closes the CV-5 foundation accounting slice. It does not claim P3 native flow, complete content compatibility, visible-policy compatibility, or patch-level numerical correctness. S6A–S6C remain gated on this foundation matrix and must use a new profile-bound native evidence set.
