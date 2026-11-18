# 当前 `0.113.1` Mod 快照冻结

日期：2026-11-16（Asia/Shanghai）

## 结果

**PASS**。Steam 工坊当前目录已在稳定状态下复制为新的不可覆盖快照。旧快照 `workshop-snapshot-20261116-082333` 未修改；本次快照增加了当前订阅的 `P3MakotoMod`，并保留所有现有库、工具和皮肤包。

## 快照身份

- Workshop 来源（只读）：`D:\SteamLibrary\steamapps\workshop\content\2868840`
- Steam ACF：`NeedsUpdate=0`、`NeedsDownload=0`、`LastBuildID=26660232`
- 快照目录：`local-mods/workshop-snapshot-20261116-135113`
- 清单：`local-mods/workshop-snapshot-20261116-135113.manifest.json`
- 内容摘要：`9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2`
- 清单 SHA-256：`5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65`
- 14 个 Workshop 条目、112 个文件、771,515,019 bytes
- 来源和副本逐文件路径、长度、SHA-256 一致；ACF 在复制前后未变化。

## 当前包清单

| Workshop ID | 逻辑 Mod | 本地 manifest 版本 | 备注 |
| --- | --- | --- | --- |
| `3737335127` | BaseLib | `v3.4.8` | 用户确认可在 `0.113.1` 加载运行 |
| `3747602295` | STS2-RitsuLib | `0.6.14` | 用户确认可在 `0.113.1` 加载运行 |
| `3790899961` | CombatSolver | `0.51.5` | 用户确认可在 `0.113.1` 加载运行 |
| `3747531952` | RandomForeseer | `0.15.2` | 用户确认可在 `0.113.1` 加载运行 |
| `3837782508` | P3MakotoMod | `1.0.5` | 新增的结城理 / Makoto Yuki（P3R）Mod |

其余 9 个当前已订阅条目也一并进入快照，保证后续阶段的依赖、资源和皮肤输入与用户实际测试环境一致。与上一快照相比，现有 13 个条目的字节内容保持一致；新增条目 `3837782508` 包含 3 个文件、619,942,849 bytes。

用户提供的 Steam 更新时间记录为：RitsuLib `2026-11-16 01:23`、CombatSolver `2026-11-14 14:35`、RandomForeseer `2026-11-15 21:11`、BaseLib `2026-11-12 20:41`，以及 P3MakotoMod 已更新。快照验收以本地字节清单为准；更新时间不会替代文件哈希或运行证据。

## 版本兼容边界

快照内仍没有静态的 `STS2-RitsuLib/compat/0.113.1` 目录；观察到的目录是 `0.107.1`、`0.111.0`、`0.113.0`。RandomForeseer 的 `lib/0.15.2` manifest 声明最低游戏版本为 `0.113.1`，但目录名称不是精确目标目录。清单因此保留：

```text
SNAPSHOT-VARIANT-UNSUPPORTED
```

这不否定用户已经完成的 `0.113.1` 实机加载和游戏测试；它表示后续适配代码必须通过 CVC 或独立 profile-bound preflight 记录跨版本桥接，而不能把目录重命名为精确变体。

## 当前 canonical profile

- Profile：[phase0-canonical-input-profile-01131-current.json](phase0-canonical-input-profile-01131-current.json)
- Profile ID：`sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest：`bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- 依赖闭包：17 个逻辑 Mod，6 条声明依赖边，缺失依赖 `0`
- 最小 foundation 闭包：`BaseLib`、`BaseLibCompatibilityHelper`、`STS2-RitsuLib`、`MinionLib`、`CombatSolver`、`RandomForeseer`；P3MakotoMod 作为新增角色入口依赖 RitsuLib。

## 验证命令

```powershell
& .\tools\maintenance\verify-current-mod-snapshot-01131.ps1
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
```

预期结果：快照验证 JSON 报告 14/112/771515019，Core checks `PASS all 178 contract checks`。原版游戏和 Workshop 源目录均未被修改，快照和游戏输入文件均不会提交到 Git。
