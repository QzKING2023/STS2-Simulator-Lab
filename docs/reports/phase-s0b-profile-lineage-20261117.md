# S0B / CV-0 canonical profile and evidence lineage freeze

日期：2026-11-17（Asia/Shanghai）
固定点：S0A inventory 提交后的工作区；本报告不改变任何既有输入或证据。

## 结论

**PASS（S0B lineage freeze; full profile schema remains PARTIAL for S1）**。当前 canonical profile 是 `0.113.1` 的新输入边界；`0.111.0` 只作为 historical/affected lineage。旧证据没有改名、重打包或提升为当前 profile。profile digest、snapshot digest、依赖闭包、seed、configuration 和 producer/collector identity 均能从仓库文件重建并由现有 contract checks 验证。规范要求的显式 runtime family、patch data profile 和独立 adapter version 字段尚未进入 `canonical-input-profile/v1`，按 S1B/S1C 留为 **PARTIAL**，不在 S0B 伪造补齐。

## 当前 profile（active revalidation）

| 字段 | 值 |
|---|---|
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113` |
| Profile digest | `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a` |
| Game | `0.113.1 / d09d48e5 / mainAssemblyHash 358281912` |
| Release digest | `8157f563549c40a03ac60487954b3d3fd6c1177a089d0d4097105d525e776ae6` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Content / manifest digest | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| Dependency closure | 17 logical Mod IDs; 6 declared edges; 0 missing |
| Configuration | `public-beta;single-player;offline;phase-zero-current-workshop` |
| Seeds | `STS2-01131-CURRENT-PRIMARY`, `STS2-01131-CURRENT-REPEAT` |
| Producers | `game-input/v0.113.1`, `workshop-snapshot/v1`, `mod-worker-run/v1`, `native-run/v1`, `native-run-collector/v1` |

Canonical source: [`docs/reports/phase0-canonical-input-profile-01131-current.json`](phase0-canonical-input-profile-01131-current.json). Snapshot evidence: [`docs/reports/phase0-current-mod-snapshot-01131.md`](phase0-current-mod-snapshot-01131.md). Game lock: `.build/pinned-inputs/sts2-0.113.1/input-lock.json`.

## Historical / affected lineage

| Lineage | Identity | Classification | Rule |
|---|---|---|---|
| Historical game + snapshot | `0.111.0 / 41cef1ea`, `workshop-snapshot-20261106-163352` | `historical` | Reproduce only through the retained `0.111.0` lock and old entry points. |
| Overlapping old runs | 3012 `canonical-input.json` files under `.build/runs` | `affected` until revalidated | Keep evidence and failure states; do not relabel with current profile. |
| Current profile runs | 4 `canonical-input.json` files under `phase4-current-baselib-*` | `canonical/retained` + `RuntimeFailure` | Sidecars retain the profile-bound failed runs with `run-manifest.json` recovery pointers. |
| Old snapshot/profile documents | `docs/reports/phase0-canonical-input-profile.json`, `phase0-1-01131-freeze.md`, `phase0-legacy-scan.md` | `historical` / lineage reference | Keep original names and values; they are not aliases for current profile. |

Historical game lock: `.build/pinned-inputs/sts2-0.111.0/input-lock.json` (release digest `74f244b13e9c6849149bec3b37e1729777a7f21306c56383405c2949eea62e22`, `sts2.dll` digest `0861bfa1df347538d932f22d580e75420f08082792eb914e53b4882764acdbe9`). Historical Workshop manifest: `local-mods/workshop-snapshot-20261106-163352.manifest.json`, content digest `f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00`, manifest digest `f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449`.

## Explicit downstream stop

The current snapshot has no exact `STS2-RitsuLib/compat/0.113.1` directory and no exact `RandomForeseer` target directory. The static resolver therefore retains `SNAPSHOT-VARIANT-UNSUPPORTED`; this is a downstream preflight/foundation stop, not a profile-freeze failure. A 0.111.0 variant, directory name, minimum-version hint, or old run cannot satisfy the current profile.

The already-produced runtime stops remain classified and retained rather than hidden:

- current native build: `RUNTIME_FAILURE / NATIVE-BUILD-004`, `.build/native-build/.staging-stage2-current-01131-final-.../run-manifest.json`;
- current Mod worker: `RUNTIME_FAILURE / MOD-W003`, `.build/runs/mod-worker-20261116-144305-.../run-manifest.json`;
- Eleanor historical route: `UNSUPPORTED / HISTORICAL-INPUT-MISSING`, `.build/runs/stage2-historical-0111-.../verification.json`.

These stops are evidence for later CV-2/CV-3 work and do not change the frozen profile identity.

## Contract verification

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore -- --validate-evidence-manifest
git diff --check
pwsh -NoProfile -File tools/maintenance/test-evidence-retention.ps1
```

Observed: `PASS all 215 contract checks` and `PASS all evidence manifest checks`. The retention validator remains **PARTIAL/known pre-existing failure** at `.build/runs/t6-matrix-20261114-watcher/retention-manifest.json` (`invalid retention class`); S0B does not widen that failure or relabel it. `git diff --check` is required again after S0B staging. The checks cover profile validation and stable digest round-trip, current catalog and dependency lineage, exact-variant gaps, historical manifest separation, profile mutation rejection, producer/collector binding, and profile-bound evidence manifests.

## Rebuild recipe

1. Read the current JSON profile and validate its `ProfileDigest` with `CanonicalInputProfileV1`.
2. Recompute the Workshop manifest/content digests from `local-mods/workshop-snapshot-20261116-135113` and its manifest; do not use the live Workshop directory as a substitute.
3. Read `.build/pinned-inputs/sts2-0.113.1/input-lock.json` and verify the release/game identity and every locked file digest.
4. Parse the snapshot with the explicit current profile, resolve the dependency closure, and retain the exact-variant diagnostics.
5. Bind worker/native evidence to the same profile, seed, configuration, adapter and collector identities.

No step mutates the old profile, old snapshot, or old evidence. This report closes S0B’s lineage boundary; semantic adaptation and runtime evidence remain later stages.
