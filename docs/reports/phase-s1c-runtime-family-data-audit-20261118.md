# S1C / CV-1 runtime-family and patch-data profile audit

日期：2026-11-18（Asia/Shanghai）
审计范围：`0.113.x` runtime compatibility family、`0.113.0`/`0.113.1` data-profile 分离，以及 family 选择不得覆盖 patch 数值差异。
写入范围：本报告只新增 `docs/reports/phase-s1c-*`；没有修改生产代码、输入快照或其他代理文件。

## 结论

**PARTIAL（schema/lineage separation PASS; patch data evidence remains incomplete）**。

仓库已经接受 ADR-0009，并已集成 `RuntimeCompatibilityFamilyV1`、`DataProfileV1` 及 profile/evidence lineage 字段。S1 regression fixture 验证同一 `0.113.x` family 可以承载两个不同 patch data profile，并拒绝把 `0.113.0` data profile 填入 `0.113.1` run。现有 resolver 对传入的 `targetGameVersion` 做精确 variant 选择；缺少 exact variant 时会报告 `UnsupportedVersion`，因此当前路径不会把 `0.113.0` 目录静默改名为 `0.113.1`。

当前 active canonical JSON 已携带 typed family/data/adapter fields；并列 `0.113.0`/`0.113.1` fixture 仍只有 identity-level evidence，没有真实 patch card/value/content payload 或数值差异校验。`AssemblyProfileTargetV1` 仍把活动 native route 硬编码为 `0.113.1`。因此 family/data separation 的 schema seam 已通过，实际 patch data correctness 仍只能判 **PARTIAL**，不能由 identity digest 推导数值等价。

## Canonical profile

当前唯一 canonical profile：

| 字段 | 值 |
|---|---|
| Profile ID | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Game | `0.113.1 / d09d48e5 / mainAssemblyHash 358281912` |
| Release digest | `8157f563549c40a03ac60487954b3d3fd6c1177a089d0d4097105d525e776ae6` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Snapshot content / manifest digest | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| Dependency closure | 17 logical Mod IDs; 6 declared edges; 0 missing |
| Configuration | `public-beta;single-player;offline;phase-zero-current-workshop` |
| Seeds | `STS2-01131-CURRENT-PRIMARY`, `STS2-01131-CURRENT-REPEAT` |
| Producers | `game-input/v0.113.1`, `workshop-snapshot/v1`, `mod-worker-run/v1`, `native-run/v1`, `native-run-collector/v1` |
| Runtime family | `sts2-0.113.x`; adapter `native-run/0.113.x`; targets `0.113.0`, `0.113.1` |
| Data profile | `sts2-data-0.113.1`; content digest `dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd`; evidence `fixture/patch-data-0.113.1` |

Canonical input: [`phase1-canonical-input-profile-01131-s1.json`](phase1-canonical-input-profile-01131-s1.json).
Lineage freeze: [`phase-s0b-profile-lineage-20261117.md`](phase-s0b-profile-lineage-20261117.md).

The earlier [`phase0-canonical-input-profile-01131-current.json`](phase0-canonical-input-profile-01131-current.json) remains historical/immutable with its original `bb2bbf9d…` digest. It is not rewritten or treated as an alias for this S1 profile.

The active canonical JSON carries `runtimeFamily`, `dataProfile`, and independent `adapterVersion` lineage. Its data profile currently points to identity-only fixture evidence; real patch data payload and numeric validation remain missing.

## Input and implementation evidence

| Check | Evidence | Classification |
|---|---|---|
| ADR defines reusable `0.113.x` family and independent patch data | [`docs/adr/0009-0113-runtime-family-and-data-profiles.md`](../adr/0009-0113-runtime-family-and-data-profiles.md) | **PASS** for policy decision |
| Profile lineage and exact target binding | [`src/SimulatorLab.Core/RunEvidenceContract.cs`](../../src/SimulatorLab.Core/RunEvidenceContract.cs), current profile JSON | **PASS** for `0.113.1` lineage |
| Resolver selects exact target variant and rejects absent target | [`src/SimulatorLab.Core/Mods/DependencyResolver.cs`](../../src/SimulatorLab.Core/Mods/DependencyResolver.cs), `ModCatalog.cs` | **PASS** for fail-closed exact-directory behavior |
| Shared family loader / family identity | [`src/SimulatorLab.Core/CrossVersionProfiles.cs`](../../src/SimulatorLab.Core/CrossVersionProfiles.cs), `CanonicalInputProfileV1.RuntimeFamily` and `AdapterVersion` | **PASS** for schema/lineage seam |
| Patch-specific profile identity and mismatch rejection | [`tests/SimulatorLab.Core.Checks/S1RegressionChecks.cs`](../../tests/SimulatorLab.Core.Checks/S1RegressionChecks.cs), [`tests/fixtures/s1-runtime-data-profiles.json`](../../tests/fixtures/s1-runtime-data-profiles.json) | **PASS** for identity-level separation |
| Patch-specific data profile for `0.113.0` | Fixture identity only; no canonical `0.113.0` profile digest, card/value table, or numeric evidence | **PARTIAL** |
| Patch-specific data profile for `0.113.1` | Active profile carries `sts2-data-0.113.1` and digest lineage, but evidence is identity-only fixture data | **PARTIAL** |
| RitsuLib package variants | Current snapshot contains `compat/0.107.1`, `compat/0.111.0`, `compat/0.113.0`; no `compat/0.113.1` | **UNSUPPORTED** for exact current target |
| Runtime execution of family/data split | No fresh-process 0.113.0-vs-0.113.1 comparison was run in S1C | **PARTIAL** (evidence absent; do not infer numerical equivalence) |

The three RitsuLib variant DLLs have distinct hashes in the frozen manifest (`0.111.0` runtime DLL `82aa...ae2`, `0.113.0` runtime DLL `439f...dae`, and distinct PDB/XML rows). This proves that a directory/version label alone cannot be treated as data identity. It does not prove card/value equivalence or difference.

## Reproduction commands and observed results

```powershell
# Profile fields and family/data lineage
Get-Content -Raw docs/reports/phase1-canonical-input-profile-01131-s1.json |
  ConvertFrom-Json | Format-List

rg -n "runtimeFamily|dataProfile|adapterVersion|0\.113\.0|0\.113\.1" `
  docs/reports/phase1-canonical-input-profile-01131-s1.json `
  src/SimulatorLab.Core/Mods/AssemblyProfileValidation.cs `
  src/SimulatorLab.Core/Mods/ModCatalog.cs `
  src/SimulatorLab.Core/Mods/DependencyResolver.cs

# Exact package variant inventory
Get-ChildItem local-mods/workshop-snapshot-20261116-135113/3747602295/compat -Directory

# Existing contract checks
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj `
  -c Release --no-restore
```

Observed contract result: `PASS S1A-S1C profile contract regressions` and `PASS all 219 contract checks`, including shared-family/distinct-data-profile identity, mismatch rejection, exact variant gap, profile target binding, and no-promotion controls.

```powershell
# Existing snapshot verification
& .\tools\maintenance\verify-current-mod-snapshot-01131.ps1
```

Observed result: exit 1, `snapshot row count drifted (expected '108', actual '112')`. This is a stale verification expectation against the current 112-row snapshot, not evidence of a game runtime result; retain as a verification `RUNTIME_FAILURE` until the owner updates the expected manifest boundary in a separate task.

## Scope and follow-up

S1C does not claim `0.113.0` numerical correctness, `0.113.1` numerical completeness, or family adapter runtime compatibility.

Next minimum scope:

1. Replace identity-only S1 fixtures with immutable `0.113.0` and `0.113.1` data-profile payloads containing at least one changed card/value/content datum and a negative cross-profile assertion.
2. Make family loading consume only family/API metadata; make card/value/content lookup require the selected data profile. Reject a family/data-profile mismatch before adapter or runner load.
3. Add a fresh-process matrix for both patch profiles using the same family adapter and verify that numeric observations are bound to the selected data digest.
4. Repair or supersede the stale snapshot verification expectation (`108` vs current `112`) in its own evidence task; do not adjust it in this audit.

Until these are complete, downstream compatibility claims remain **PARTIAL**, and any missing exact variant remains **UNSUPPORTED** rather than a family alias.
