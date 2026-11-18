# S1 / CV-1 source identity and profile contract

日期：2026-11-18（Asia/Shanghai）
Canonical profile：`sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1`，digest `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067`
目标构建：STS2 `0.113.1` / commit `d09d48e5` / main assembly hash `358281912`。

## 结论

S1/CV-1 的契约实现为 **PARTIAL**：S1A source-version evidence 和 S1B profile/run lineage 已通过，S1C 的 runtime family 与 patch data profile 已在 typed seam 中分离；真实 `0.113.0`/`0.113.1` 数值数据差异尚未完成 patch-level 回归，因此不能把 family 加载结论升级为 data correctness。当前快照缺少精确 `STS2-RitsuLib/compat/0.113.1`，该输入继续分类为 `UNSUPPORTED / SNAPSHOT-VARIANT-UNSUPPORTED`。

## 已闭合的行为

- Catalog 的 source identity 优先级为 manifest explicit source field，其次 `compat-target.txt`/variant declaration，最后程序集 metadata。`min_game_version`、目录名和程序集自身版本不单独证明 source version。
- 多个互相冲突或没有明确 source identity 的输入保留 `ModSourceVersionEvidence.Unknown`，稳定状态为 `Unsupported`，stable code 为 `MOD-CATALOG-SOURCE-UNSUPPORTED`；原始文件摘要仍保留在 catalog。
- `CanonicalInputProfileV1` 可选地绑定 `RuntimeCompatibilityFamilyV1`、`DataProfileV1` 和独立 `AdapterVersion`。一旦声明 family/data profile，target patch、adapter version、content digest 和 evidence refs 必须一致。
- `CanonicalRunInputV1` 与 `RunEvidenceLineageV1` 复制 target build、snapshot/content+manifest digest、dependency closure、seed、configuration、collector、adapter、runtime family、data profile 和 profile digest，并在 profile 校验中逐项比较。
- 0.113.x family 可以列出 0.113.0 与 0.113.1；每个 patch 必须拥有独立 `DataProfileV1`，family membership 不会覆盖 data profile identity。

## 证据与输入摘要

| 范围 | 证据 |
| --- | --- |
| profile schema/lineage | [`src/SimulatorLab.Core/CanonicalInputProfile.cs`](../../src/SimulatorLab.Core/CanonicalInputProfile.cs)、[`src/SimulatorLab.Core/RunEvidenceContract.cs`](../../src/SimulatorLab.Core/RunEvidenceContract.cs)、[`src/SimulatorLab.Core/CrossVersionProfiles.cs`](../../src/SimulatorLab.Core/CrossVersionProfiles.cs) |
| catalog source evidence | [`src/SimulatorLab.Core/Mods/ModCatalog.cs`](../../src/SimulatorLab.Core/Mods/ModCatalog.cs) |
| contract regressions | [`tests/SimulatorLab.Core.Checks/S1RegressionChecks.cs`](../../tests/SimulatorLab.Core.Checks/S1RegressionChecks.cs)、[`tests/fixtures/s1-source-evidence.json`](../../tests/fixtures/s1-source-evidence.json)、[`tests/fixtures/s1-runtime-data-profiles.json`](../../tests/fixtures/s1-runtime-data-profiles.json) |
| canonical input | [`docs/reports/phase1-canonical-input-profile-01131-s1.json`](phase1-canonical-input-profile-01131-s1.json)；旧 [`phase0-canonical-input-profile-01131-current.json`](phase0-canonical-input-profile-01131-current.json) 保持 immutable historical/affected lineage；`.build/pinned-inputs/sts2-0.113.1/input-lock.json` |
| exact variant stop | [`docs/reports/phase-s1c-runtime-family-data-audit-20261118.md`](phase-s1c-runtime-family-data-audit-20261118.md)、`.build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json` |

## 复现命令

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

预期：Core checks 全部 PASS；当前运行器/快照 exact variant 缺口仍保留为 `Unsupported`，不会被 family 加载或历史 `0.111.0` evidence 覆盖。

## 后续范围

1. 为实际 `0.113.0` 与 `0.113.1` 输入建立独立 data profile，记录卡牌、数值、奖励和内容差异摘要。
2. 对代表性 patch differences 运行独立 regression；runtime family loader PASS 不能关闭该 gate。
3. 捕获精确 `0.113.1` RitsuLib 变体或保留当前 `SNAPSHOT-VARIANT-UNSUPPORTED`，再进入后续 preflight/runtime stages。
