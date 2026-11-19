# `0.113.1` Mod runtime compatibility verification

日期：2026-11-19（Asia/Shanghai）

## 结论

当前快照中的 17 个逻辑 Mod 已纳入同一个 `0.113.1` 实际游戏进程观察。用户确认该进程能够加载当前 Mod 集合，并完成一整局游戏。这个观察证明的是目标 runtime family 下的实际加载和运行兼容性，不能被旧的目录命名规则降级成 `SNAPSHOT-VARIANT-UNSUPPORTED`。

机器可读证据是 [`mod-runtime-compatibility-01131.json`](mod-runtime-compatibility-01131.json)。它绑定 S1 canonical profile、快照内容摘要、快照 manifest 摘要、`0.113.x` runtime family、`0.113.1` data profile 和观察 collector。它没有修改任何 Workshop 输入。

`0.113.0` 目录被实际运行证据选中时，解析器会保留目录和文件摘要，并把 `SelectionMode` 设为 `runtime-evidence`。它不会把目录重命名成 `0.113.1`，也不会把运行时通过改写成精确目录存在。

## 兼容性矩阵

| Mod | 版本 | 观察结果 | 选择 | 证据含义 |
| --- | --- | --- | --- | --- |
| `ATA_IronClad` | `0.1.13` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `BaseLib` | `v3.4.8` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `BaseLibCompatibilityHelper` | `v0.0.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `CombatSolver` | `0.51.5` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `CrossVersionCompat` | `v0.10.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `intentgraph2` | `1.6.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `LieRenTVmod` | `v0.1.3` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `MinionLib` | `0.7.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `MintySpire2` | `v1.3.1` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `NecrobinderCardPortraits` | `1.5.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `NecrobinderOstyAnimMod` | `1.5.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `OrchisNecrobinderSkinMod` | `1.5.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `P3MakotoMod` | `1.0.5` | `observed-compatible` | package root | manifest 显示 `0.113.0` 下限，但实际 `0.113.1` 进程完成整局 |
| `QuickRestart` | `v2.0.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `RandomForeseer` | `0.15.2` | `observed-compatible` | `lib/0.15.2` | `lib` 目录是包构建标签，实际运行证据绑定其文件摘要 |
| `RestSiteFondleCursorMod` | `1.5.0` | `observed-compatible` | package root | 实际游戏进程加载并完成整局 |
| `STS2-RitsuLib` | `0.6.14` | `observed-compatible` | `compat/0.113.0` | 实际 `0.113.1` 进程加载该目录并完成整局 |

## 解析规则

普通解析仍然要求精确目录。没有运行时证据时，缺少 `compat/0.113.1` 继续产生 `UnsupportedVersion`，因此未知输入不会静默回退。

带 [`mod-runtime-compatibility-evidence/v1`](mod-runtime-compatibility-01131.json) 的 profile-bound 解析必须满足以下条件：

- 证据中的 profile、快照摘要、目标版本、runtime family 和 data profile 全部匹配当前 profile。
- 每个运行时替代项都指向 catalog 已记录的目录和文件摘要。
- 观察记录标记为 `observed-compatible`，包含稳定的观察 ID 和证据路径。
- `SelectedModVariant.TargetGameVersion` 仍是 `0.113.1`，而 `SourceVariantTargetGameVersion` 保留目录原始标签，例如 `0.113.0`。
- 解析结果记录 `SelectionMode=runtime-evidence`，不会把运行时选择冒充为 `exact-directory`。

这个规则把“目录标签缺少精确补丁”与“真实游戏无法运行”分开。真实运行证据存在时，前者不再阻挡当前工作。没有证据时，原来的 fail-closed 行为保持不变。

## 验证边界

这份矩阵关闭的是 package load/runtime compatibility blocker。它不单独宣称每个 Mod 的所有 content unit 都已覆盖，也不替代 role-bearing Mod 的 flow gate、content gate 或 stability gate。`P3MakotoMod` 的完整整局观察可作为 flow 证据入口，后续仍需按现有 evidence contract 记录内容生命周期和重复运行。

## 重建和检查

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

把这份运行时证据作为 worker 输入时，增加 `RuntimeCompatibilityEvidencePath`，或在启动脚本中传入 `-RuntimeCompatibilityEvidencePath docs/reports/mod-runtime-compatibility-01131.json`。旧报告中的 `SNAPSHOT-VARIANT-UNSUPPORTED` 保持为当时没有运行时证据的历史结果，不回写成通过。
