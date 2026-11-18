# `0.113.1` 阶段 0/1 输入冻结交接

日期：2026-11-16（Asia/Shanghai）

## 结论

阶段 0 的真实游戏输入和 Workshop 快照已经冻结，阶段 1 的静态 Mod 输入审计已经收尾。当前唯一与版本相关的缺口是快照没有精确 `0.113.1` Mod 变体；它已被固定为可复现的 `SNAPSHOT-VARIANT-UNSUPPORTED`，不会被旧版本目录静默回退或伪装成通过。阶段 0/1 不再留下新的 `BLOCKER`，后续会话可以直接使用本报告列出的输入边界。

## 真实游戏输入

- 游戏目录（只读来源）：`D:\SteamLibrary\steamapps\common\Slay the Spire 2`
- `release_info.json`：`v0.113.1`，commit `d09d48e5`，`main_assembly_hash=358281912`
- `release_info.json` SHA-256：`8157f563549c40a03ac60487954b3d3fd6c1177a089d0d4097105d525e776ae6`
- `data_sts2_windows_x86_64/sts2.dll`：10,648,064 bytes，SHA-256 `62ecbe91093e1fa862de4329aac865209dc297804caf0f0520d92d8c0b4a9c3`
- 本地锁定目录：`.build/pinned-inputs/sts2-0.113.1/`
- 锁定清单：`.build/pinned-inputs/sts2-0.113.1/input-lock.json`
- 清单包含 21 个必要输入文件：1 个 `release_info.json`、17 个数据目录 DLL、3 个根目录原生 DLL；没有复制完整游戏包、可执行文件或 PCK。
- 相比历史 `0.111.0` 锁，只有 `release_info.json` 和 `sts2.dll` 的长度/哈希变化；其余 19 个输入保持一致。

该锁定目录位于 `.build` 忽略路径，不会把原版游戏二进制提交到 Git。复核命令：

```powershell
& .\tools\maintenance\verify-phase01-01131-freeze.ps1
```

## Workshop 快照

- 来源（只读）：`D:\SteamLibrary\steamapps\workshop\content\2868840`
- ACF 状态：`NeedsUpdate=0`、`NeedsDownload=0`、`LastBuildID=26660232`
- 固定快照：`local-mods/workshop-snapshot-20261116-082333`
- 快照清单：`local-mods/workshop-snapshot-20261116-082333.manifest.json`
- 快照清单 SHA-256：`f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449`
- 清单记录的内容 SHA-256：`f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00`
- 13 个 Workshop 条目、109 个文件、151,572,170 bytes；实时 Workshop 与固定副本逐文件路径、长度、SHA-256 完全一致。

没有覆盖旧快照，也没有修改实时 Workshop。快照聚合摘要以现有清单记录为身份；验证脚本独立复核每个文件，不重新定义聚合摘要序列化。

## 阶段 1 静态审计结果

- 解析到 16 个逻辑 Mod ID，声明依赖边 5 条，缺失依赖 0，闭包可完整解析。
- 最小 foundation 闭包：`BaseLib`、`BaseLibCompatibilityHelper`、`STS2-RitsuLib`、`MinionLib`、`CombatSolver`、`RandomForeseer`。
- `STS2-RitsuLib` 变体：`compat/0.107.1`、`compat/0.111.0`、`compat/0.113.0`；没有 `compat/0.113.1`。
- `RandomForeseer` 变体：`lib/0.8.4`、`lib/0.13.20`、`lib/0.15.2`；`lib/0.15.2` 的 manifest 最低游戏版本为 `0.113.1`，但目录名不是目标版本，不能伪装成精确目录。
- CVC（Workshop `3783150604`，`v0.10.0`）保留在快照中作为黑盒兼容参考；没有复制其私有实现、反编译结果或未知许可证内容。
- 现有 profile-aware `ModCatalogParser`、`DependencyResolver` 和适配器边界继续要求显式目标版本；历史 `0.111.0` overload/报告保持历史用途，不作为新 profile 证据。

## 精确变体分类

```text
status: UNSUPPORTED
code: SNAPSHOT-VARIANT-UNSUPPORTED
reason: frozen Workshop packages contain no exact 0.113.1 compatibility directory
```

这不是“复制 `0.113.0` 并改名”的问题。后续兼容阶段必须使用 CVC 的黑盒运行证据或独立 clean-room preflight 明确记录 `sourceGameVersion -> targetGameVersion`，保留原始 Mod bytes，并把未支持的 IL、资源、native 或 gameplay 差异停在 `Unsupported`/`RuntimeFailure`。本报告不把“库 + CombatSolver + RandomForeseer 能启动游戏”的观察升级为角色 Mod 的完整兼容性证明。

## 可直接交给下一阶段的输入

1. 游戏输入：`.build/pinned-inputs/sts2-0.113.1/input-lock.json`。
2. Workshop 输入：`local-mods/workshop-snapshot-20261116-082333.manifest.json` 及同名目录。
3. Canonical profile：[phase0-canonical-input-profile.json](phase0-canonical-input-profile.json)，目标 `0.113.1`，profile digest `bbb769e85975199c81b162d6ddfe058047ad62bd89103d2070ff2a90003efa05`。
4. 阶段 0 总报告：[phase0-canonical-input-report.md](phase0-canonical-input-report.md)。
5. 阶段 1 应从真实 catalog/resolution 重新生成适配审计；不得把 synthetic fixture 或旧 `0.111.0` 变体改写为 `0.113.1`。
