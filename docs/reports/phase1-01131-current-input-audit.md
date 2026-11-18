# 阶段 1：当前 `0.113.1` Mod 输入审计

输入：`workshop-snapshot-20261116-135113`、真实游戏 `v0.113.1 / d09d48e5`。旧的 13 项快照审计仍保留在 [phase1-01131-input-audit.md](phase1-01131-input-audit.md) 作为历史基线。

## 状态

**CLOSED（当前快照静态审计完成）**。

当前快照包含 14 个 Workshop 条目、17 个逻辑 Mod ID、6 条声明依赖边，缺失依赖为 `0`。用户已在 `0.113.1` 实机确认 BaseLib、RitsuLib、CombatSolver、RandomForeseer 和 P3MakotoMod 可以加载并进行游戏；这条运行结论作为用户提供的运行证据保留，静态审计仍独立检查目录、版本和哈希。

## 当前输入事实

| 项目 | 值 |
| --- | --- |
| 快照 | `local-mods/workshop-snapshot-20261116-135113` |
| 快照内容 SHA-256 | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` |
| 快照清单 SHA-256 | `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| 文件 / 字节 | `112 / 771,515,019` |
| 逻辑 Mod ID | `17` |
| 依赖边 / 缺失 | `6 / 0` |
| Profile | [phase0-canonical-input-profile-01131-current.json](phase0-canonical-input-profile-01131-current.json) |
| Profile digest | `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a` |

新增逻辑 Mod 为 `P3MakotoMod@1.0.5`，Workshop ID `3837782508`，依赖 `STS2-RitsuLib>=0.6.11`。BaseLib 当前 manifest 为 `v3.4.8`，RitsuLib 为 `0.6.14`，CombatSolver 为 `0.51.5`，RandomForeseer 为 `0.15.2`。

## 精确变体审计

- RitsuLib 仍只有 `compat/0.107.1`、`compat/0.111.0`、`compat/0.113.0`。
- RandomForeseer 仍有 `lib/0.8.4`、`lib/0.13.20`、`lib/0.15.2`；`lib/0.15.2` 的最低游戏版本声明为 `0.113.1`，但不是以目标版本命名的目录。
- 因此静态 resolver 继续返回 `SNAPSHOT-VARIANT-UNSUPPORTED`，不会伪造 `0.113.1` exact variant。
- CVC 保留在当前快照中作为黑盒兼容层参考；后续 preflight 必须绑定当前 profile、源程序集摘要和修复后摘要，并保留原始字节。

## 验收

```powershell
& .\tools\maintenance\verify-current-mod-snapshot-01131.ps1
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
```

当前 Core checks：`PASS all 178 contract checks`。本阶段完成的是当前 Mod 输入冻结和静态审计；运行时兼容性以用户实机证据和下一阶段 fresh-process evidence 分开记录。
