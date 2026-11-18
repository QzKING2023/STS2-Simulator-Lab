# STS2 0.113.0 阶段 0 交接报告

## 状态

**BLOCKED**

阶段 0 只完成了输入就绪检查。没有创建 canonical-input profile，也没有从 Workshop live 目录捕获或使用新的运行时快照。

## Canonical input

- profileId / profileDigest：未生成。当前没有可冻结的 `0.113.0` profile。
- 游戏：`v0.113.0`，commit `16ac0fe3`，branch `v0.113.0`，main assembly hash `2138858832`。
- Steam AppID / build ID：`2868840` / `26625880`。
- 当前游戏输入：`D:\SteamLibrary\steamapps\common\Slay the Spire 2`，`release_info.json` SHA-256 `11f45a10ff1975dd6d6e2d520baa53a3c686da0ca9a2dbc14265135b47adf573`，`data_sts2_windows_x86_64/sts2.dll` SHA-256 `a6cc282c52b96ad2e01d5692b1144b33aa8e3ba4e969582f648ecb13b2f751d7`。
- Workshop 状态文件：`D:\SteamLibrary\steamapps\workshop\appworkshop_2868840.acf`，SHA-256 `e0d764a29ea98c10552332aa77ddf8dc67781e8d65287ab903691675a2dd3353`。
- 旧固定输入仍为 `workshop-snapshot-20261106-163352`，内容摘要 `7d23eddd8a238e248b921a0f12056c2a6a2a264936a5ad56ce9ee65b30148a73`，142 个文件，`6,974,558,103` bytes，目标游戏 `0.111.0 / 41cef1ea`。它只作为 historical 输入保留，不能充当 `0.113.0` profile。
- 依赖闭包、配置、seed 集合、collector 和 adapter lineage：未冻结。Workshop 稳定前不得声明这些字段。

## 阻塞证据

读取 `appworkshop_2868840.acf` 得到：

- `NeedsUpdate=1`
- `NeedsDownload=0`
- installed 与 latest manifest 仍漂移
- 按 Workshop ID 排序的第一个差异为 `3737336234`
  - installed manifest：`706513069222962315`
  - latest manifest：`8033321200757554807`
- 状态文件记录 23 个已安装条目，旧固定快照只有 21 个条目

首个阻塞条件是 `NeedsUpdate=1`。在该条件清除并且 installed/latest manifest 完全一致前，不能捕获 snapshot、生成 snapshot manifest、计算新的 dependency closure，或冻结 profile digest。

## 交付物

- 输入审计 JSON：[phase0-input-audit.json](../../.build/phase0-0113-20261114-114827/phase0-input-audit.json)
- 新 `0.113.0` profile：未生成，避免产生未冻结的 canonical 身份。
- 新 Workshop snapshot manifest：未生成，避免把 live Workshop 目录当作固定运行时输入。

审计 JSON 同时记录了游戏身份、Steam 状态、已有固定输入引用和当前可读输入文件的 SHA-256。游戏和 Mod 字节没有复制、重打包、替换或写入仓库。

## 当前分支和工作区

- branch：`main`
- HEAD：`805b3c858adb2fe8fa13118e1d95424b86f13322`
- 阶段 0 输入研究票据：GitHub #24 已关闭。其结论与本次检查一致，确认游戏身份可用，但 Workshop `NeedsUpdate=1` 和 manifest 漂移阻止 canonical profile 捕获。
- 开始时已有未提交修改，包含 `GLOSSARY.md`、`README.md`、`docs/README.md`、`docs/adr/README.md`、多个 Mod 计划和 prompt、维护脚本、worker/native-run 脚本，以及未跟踪 ADR、研究和维护脚本。它们均未被覆盖、重置、清理或删除。
- 本阶段只新增本交接报告。`.build/phase0-0113-20261114-114827/` 为本次只读审计元数据目录。

## 执行过的命令和结果

| 命令或读取 | 结果 |
| --- | --- |
| `git branch --show-current` / `git rev-parse HEAD` / `git status --short` | `main` / `805b3c858adb2fe8fa13118e1d95424b86f13322`；保留既有 dirty 工作区 |
| 读取 `release_info.json` | `v0.113.0 / 16ac0fe3 / v0.113.0 / 2138858832` |
| 读取 Steam `appmanifest_2868840.acf` | AppID `2868840`，build `26625880` |
| 读取 Workshop `appworkshop_2868840.acf` | `NeedsUpdate=1`，`NeedsDownload=0`，manifest 漂移，首差异 `3737336234` |
| SHA-256 读取 | 已写入审计 JSON；未修改输入文件 |
| 读取现有固定 snapshot manifest 和 `0.111.0` input lock | 旧输入完整可引用，但不满足新 profile 要求 |

## 验收标准

| 项目 | 状态 | 说明 |
| --- | --- | --- |
| 游戏 version、commit、branch、main assembly hash、AppID、build ID | PASS | 已记录在审计 JSON |
| `NeedsUpdate=0` | **BLOCKED** | 当前为 `1` |
| `NeedsDownload=0` | PASS | 当前为 `0` |
| installed 与 latest manifest 不漂移 | **BLOCKED** | `3737336234` 存在首个差异 |
| 只读捕获新的 Workshop snapshot | **BLOCKED** | 更新未稳定，禁止使用 live 目录 |
| profile digest、依赖闭包、配置、seed、collector、adapter | **BLOCKED** | canonical 输入尚未冻结 |
| 运行时代码未修改 | PASS | 本阶段未改运行时代码 |

## Evidence lineage

现有 `0.111.0` snapshot 和运行证据保持 historical。它们没有被重新标记为 `0.113.0`，也没有被复制到新 profile。当前审计是新的 `0.113.0` 输入就绪检查，尚无 active revalidation evidence。

## 下一唯一入口

仍停留在阶段 0。等待 Steam Workshop 将 `NeedsUpdate` 清零，并使 installed/latest manifest 稳定一致后，再创建新的只读 snapshot、逐文件 manifest、依赖闭包和 canonical-input profile。不得进入阶段 1。

## Git

未提交、未推送、未创建 PR。
