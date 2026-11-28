# 跨版本适配路线图

更新：2026-11-17。本文是从 `0.111.0` 基线走向 `0.113.x` 运行时家族的规划入口。它描述要解决的决策、验收门和阶段依赖，不把当前 `0.113.1` 的局部实现或一次 Mod 加载观察误报为完整兼容。

> **状态：历史参考。** 2026-11-21 起，活动路线切换为 profile-bound Developer Compatibility Preview（GitHub #52 及 #53–#57）。原 wayfinder map #42 与 CV-6/CV-7/CV-8（#49–#51）已关闭并标记为 `wontfix`；本路线图、报告和证据仍保留用于 lineage，不再作为当前执行入口。

## 目的

当前项目已经有一套在 `0.111.0` 正式版下基本证明可用的、可脱离原生游戏界面运行的模拟和原生执行框架。M1 的原版证据继续作为历史基线保留；它不能直接改标为 `0.113.x` 证据。

当前目标是让角色 Mod 不必等待上游逐个发布新版本，也能在不修改原始 Mod 字节的前提下，通过本地的、可审计的跨版本适配层进入新的运行器。第一阶段只做 `0.111.0 → 0.113.1` 单向桥接，但接口要能扩展到更多 source/target 组合。

最终目标是：当前快照中的所有角色型 Mod 都通过同一套适配框架得到可审计的 `PASS`、`PARTIAL` 或 `UNSUPPORTED` 结果，并逐步争取 `PASS`。适配器本身通过不等于角色玩法通过；每个角色仍要经过 flow gate、content gate 和 stability gate。

## 已确定的边界

### 版本模型

`0.113.x` 是运行时兼容家族。`0.113.0` 和 `0.113.1` 可以共用一套 API、元数据、加载路径和运行器适配规则，但每个补丁拥有独立的 data profile，用于记录卡牌、数值和其他内容差异。运行时家族兼容不自动推出数值正确性；目标补丁的数据正确性单独验收。

目录名只描述包作者提供的变体标签。缺少精确 `0.113.1` 目录不再单独阻挡工作。若实际游戏进程已经在同一 canonical profile 下加载并完成运行，profile-bound runtime compatibility evidence 可以选择已记录的 `0.113.0` family variant。解析结果必须保留原目录和文件摘要，并标记 `runtime-evidence`，不能伪装成精确目录。

当前 canonical target 是 `0.113.1`。`0.113.0` 的 profile 和历史证据可以作为对照，但不得把它们重命名为 `0.113.1`。

### 适配器边界

适配器是一条 profile-bound 流水线：

```text
输入身份
  → source-version 证据与依赖闭包
  → source family → target family 规则计划
  → clean-room preflight
  → 修复副本或精确兼容变体
  → 目标运行器选择
  → fresh-process 执行与 evidence lineage
```

v1 只允许声明式的 API、元数据、加载路径、Harmony 目标和资源映射。未知 IL 布局、native 扩展、重大程序集结构差异和玩法语义差异直接停在 `Unsupported`、`RuntimeFailure` 或 `Blocked`；不做任意 IL 重写，不做 Mod 专用代码复制，不把 CVC 的规则文件或实现带入仓库。

### 失败和通过

适配器只有 `Ready` 或 `Repaired` 可以进入运行器。`Unsupported`、`RuntimeFailure`、`Blocked` 必须 fail-closed，并保留原始字节、修复副本摘要、规则 ID、profile digest 和停止原因。

`Ready` 或 `Repaired` 只表示输入可以进入运行阶段，不表示角色已经通过玩法兼容。只有真实原生 `RunVictory` 或真实原生 `Death` 才能满足 flow gate；稳定失败可以完成一个适配纵切片的诊断闭环，但不能被聚合为 `PASS`。

### 首条纵切片

首条纵切片使用当前快照的 `P3MakotoMod@1.0.5`。历史快照中的 `YukiMakoto`（含明确的 `lib/0.111.0` 变体）只作对照，不与 `P3MakotoMod` 合并为同一个 Mod 身份。

首条纵切片至少要产生：

1. 明确的 source-version 证据；只能来自 manifest、`compat-target` 或程序集证据，未知来源直接 `Unsupported`。
2. `Ready` 或 `Repaired` 的 profile-bound preflight 报告。
3. 新进程中的角色选择、初始化、首战、奖励边界和清理观察。
4. 一次 primary、一次独立 repeat、一次 replay，以及一条受控 failure 路径。
5. 完整的 profile、输入摘要、依赖闭包、规则、修复副本和 collector lineage。

本切片可以以稳定的 `Unsupported` 或 `RuntimeFailure` 收口，但必须把停点和未覆盖语义写清楚。只有真实 Victory/Death、内容生命周期证据和稳定性条件都满足时，才可把该角色提升为 `PASS` 或相应 gate 的通过。

## 当前已知事实

- M1 的原版 `0.111.0 / 41cef1ea` 证据已封存，旧输入和报告只读保留。
- 当前 `0.113.1` profile、游戏输入锁、Workshop 快照和静态输入审计已经存在。
- 当前快照含 17 个逻辑 Mod、6 条声明依赖边，缺失依赖为 0；P3MakotoMod 是当前角色入口。
- 当前快照按 `affects_gameplay` 和依赖角色分类的 role-bearing 分母只有 `P3MakotoMod`；MinionLib 是 foundation dependency，CVC 是适配器/functional 输入。旧 M2 的 Watcher/Aemeath/Kaguya 等阵容属于历史快照或未来新 snapshot 准入，不能直接迁移进当前分母。
- RitsuLib 当前没有精确 `compat/0.113.1` 目录；现有 `compat/0.113.0` 不能改名冒充精确变体，但已经有实际运行证据时可按 ADR-0010 作为 runtime-evidence 选择。
- BaseLib、MinionLib 的 worker 发现/隔离子 seam 有证据，但 foundation 整体仍为 `PARTIAL`；RitsuLib 精确变体选择和 Native 组合仍有明确的失败分类。
- 提交 `e014362` 的 Headless Godot 适配已消除 `Godot.FileAccess..cctor` 的 `0xC0000005` 启动崩溃。绑定该提交和当前 canonical profile 的 P3 primary/repeat 均以真实 `Death`、退出码 `0` 和完整 state/RNG/trace evidence 完成。后续 P3 工作需单独处理 `HeftyTablet → CardSelectCmd.FromChooseACardScreen` 的 `RUN-E-ENGINE` 错误，该错误不再归类为 Godot 启动崩溃。
- CVC 只作为黑盒行为参考；现有 ADR-0008 的 clean-room 和许可边界继续有效。
- 当前工作区有大量未提交修改和新文件。它们必须先分类，再与本路线合并或归档；不能按“未跟踪”一律删除。

## 目标架构

### 1. Canonical profile

profile 同时绑定 target game build、runtime family、data profile、Workshop snapshot、依赖闭包、seed、配置、collector、adapter 版本和输入摘要。profile 接受后不可改写；任何游戏、Mod、规则、collector 或运行条件变化都会生成新的 profile 或把旧证据标为 affected。

### 2. Source identity

catalog 必须记录每个输入的 Mod 身份、版本、程序集摘要、资源摘要、声明的 source version 和证据来源。最低版本、目录名称或失败后的猜测不能单独成为 source-version 证据。

### 3. Rule registry

规则按 `source family → target family` 版本化注册。每条规则有稳定 ID、适用条件、输入/输出 digest、风险级别和可审计的变更说明。规则不散落在 runner 的 `if/else` 中，也不复制 CVC 的私有规则。

### 4. Preflight and staging

preflight 读取原始输入的只读副本，决定规则计划、能力和停止原因。若需要修复，只生成新的受控副本并记录新摘要；原始快照、原始 DLL/PCK 和原始 manifest 永不覆盖。没有精确规则时停止，缺少精确 patch 目录时按 runtime-family 回退规则选择并保留原始变体身份。

### 5. Runner routing

运行器消费 profile、preflight 和 runtime compatibility evidence，不再携带散落的 `0.111.0` / `0.113.1` 常量。历史 `0.111.0` 入口保留为只读复现路径；新的运行证据只能从显式 profile 进入。

### 6. Evidence lineage

每个 preflight、修复副本、worker、native run、content matrix 和报告都关联同一 profile digest、source digest、规则版本、collector 版本和运行摘要。旧证据只能作为 historical/affected/revalidation 对照，不能被重命名为新 profile 证据。

## 阶段和阻塞关系

| 阶段 | 名称 | 阻塞于 | 交付和停点 |
| --- | --- | --- | --- |
| CV-0 | 工作区基线与清理 | 无 | 保护当前 profile、ADR、审计、源码和历史证据；归档过时入口；确认无引用的派生构建清理清单 |
| CV-1 | Source identity 与 profile 契约 | CV-0 | source-version 证据模型、runtime family/data profile 区分、profile schema 和旧证据 lineage 规则 |
| CV-2 | 规则注册表与 clean-room preflight | CV-1 | 稳定规则 ID、适用条件、输入/输出摘要、Ready/Repaired/Unsupported/RuntimeFailure/Blocked 分类；先用无害 API drift fixture 验证 |
| CV-3 | 修复副本、加载路径与 runner routing | CV-2 | 只读原始输入、受控修复副本、精确依赖闭包、profile-bound worker/native launcher；不把 preflight 当成玩法通过 |
| CV-4 | P3Makoto 首条纵切片 | CV-3；foundation 最小动作可执行 | 角色选择、首战、奖励、清理、primary/repeat/replay/failure 和完整 lineage；以真实 Victory/Death 或稳定失败收口 |
| CV-5 | Foundation 与回归闭合 | CV-3、CV-4 的失败清单 | BaseLib、RitsuLib、MinionLib 的可复用语义和 `0.113.x` runtime family 回归；精确变体缺口保持显式 |
| CV-6 | 当前角色快照扩展 | CV-5、每个角色上一条纵切片 | 当前快照先完成 P3Makoto；未来每新增一个 role-bearing Mod 就开一个独立单 Mod 纵切片；任何单 Mod 失败不隐藏 |
| CV-7 | Patch data profile 验收 | CV-1、CV-4 | 对 `0.113.0` / `0.113.1` 的卡牌、数值和内容差异建立独立 profile 和验证，避免运行时家族结论覆盖数值错误 |
| CV-8 | 总体验收与长期维护 | CV-6、CV-7 | 固定快照矩阵、失败分母、回归、文档入口、规则版本和下一版本准入条件；建立新版本到达后的复用流程 |

阶段可按依赖并行准备，但每个角色的原生运行和证据验收保持单 Mod、单 profile、单纵切片推进。没有真实证据的阶段只能标 `PARTIAL` 或明确停止，不能用静态加载成功替代。

## 清理计划

### 保留并纳入路线

- 当前 `0.113.1` profile、输入审计、foundation 报告、ADR-0006 至 ADR-0009 和 profile-bound 源码。
- `local-mods` 中用于当前 profile、P3Makoto 首切片和历史 Yuki 对照的快照及 manifest。
- `0.111.0` M1/M2 历史证据、Eleanor 基线和它们的复现入口；它们是历史或 affected evidence，不是垃圾。

### 归档或改入口

- 旧的 `0.113.0` 计划和复制提示词标成历史输入，入口改指向本路线图和当前 `0.113.1` profile。
- 仍引用旧目标版本但不再产生新证据的阶段报告保留原文，并在文档地图中标明历史用途。
- 不为了“变绿”删除失败报告、Unsupported 分母或旧版本常量；要通过显式 profile 边界隔离它们。

### 可删除对象

- 只有被 inventory/cleanup 脚本判定为无引用、超过保留窗口且不属于 pinned input、snapshot 或 retained evidence 的 `.build` 派生目录。
- 当前 dry-run 结果为 0 个安全候选，因此在本轮计划落地后不能直接执行 `-Apply` 来制造删除量。
- 未跟踪的源代码、ADR、研究报告和 profile 文件先纳入路线或归档，不能用 `git clean` 一律删除。

## 验收契约

第一条纵切片完成的必要证据：

- `sourceVersionEvidence`、`targetRuntimeFamily`、`dataProfile` 和所有输入 digest 可重建。
- 预检结果为 `Ready` 或 `Repaired`，且未隐藏未解决规则。
- 原始输入未修改，修复副本有独立摘要和恢复指针。
- primary、repeat、replay、failure 均为独立进程或明确受控路径；状态、RNG、trace、终态和清理可关联。
- 真实 Victory/Death 才进入 flow gate；稳定失败保留为诊断结论；任何预算、Unsupported、RuntimeFailure 或环境停止都不能升级为成功。
- 角色内容矩阵、交互风险和 platform capability 缺口独立记录。

最终路线完成的必要证据：

- 当前角色型快照中的每个 Mod 都有同一套 profile-bound 结果和明确状态。
- foundation gate、flow gate、content gate、stability gate、输入审计和必要回归均有可追溯证据。
- `0.113.x` runtime family 的结论不掩盖每个 data profile 的数值差异。
- 新版本只需新增 profile 和规则/能力报告，不需要把旧证据重写或等待每个角色 Mod 上游重新发布。

## 当前限制

- GitHub wayfinder map 已发布为 [#42](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/42)，CV-0 至 CV-8 对应 [#43–#51](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/43)，原生 blocking edges 已建立。本地 [CROSS_VERSION_ADAPTATION_TICKETS.md](CROSS_VERSION_ADAPTATION_TICKETS.md) 是可读镜像；Issue 正文和状态是权威来源。
- 本路线不包含 UI、存档、Steam、网络、云端、公共 Mod SDK 或策略胜率承诺。
- CVC 的行为观察不能替代独立实现、许可核验或玩法兼容证据。
