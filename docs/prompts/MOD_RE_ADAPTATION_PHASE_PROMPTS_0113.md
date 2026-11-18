# STS2 `0.113.0` Mod 重新适配阶段启动提示词

这份文件是 `0.113.0` 测试版更新后的统一启动入口。它把原来的 Mod 输入适配阶段、原版全流程回归、共享基础库验证和角色 Mod 全流程阶段合并成一条可逐阶段执行的路线。

旧提示词仍保留作历史参考：

- [旧 Mod 输入适配阶段提示词](MOD_ADAPTATION_STAGE_PROMPTS.md)
- [旧 M2 全流程提示词](MOD_FULL_RUN_PHASE_PROMPTS.md)
- [Mod 适配执行计划](../mods/MOD_INTEGRATION_EXECUTION_PLAN.md)
- [角色 Mod 全流程计划](../mods/MOD_FULL_RUN_EXECUTION_PLAN.md)

旧文件中的 `0.111.0`、旧快照和旧兼容目录只代表历史输入。执行本路线时，所有版本、快照、依赖、collector 和 adapter 身份都必须来自同一个 `canonical-input profile`。

## 使用方法

1. 每个阶段从新上下文开始，只执行一个阶段或一个 GitHub 子票。
2. 把“通用启动前缀”放在对应阶段提示词前，再把 `<...>` 占位符替换成当前 ticket、profile、Mod 或输出目录。
3. 先确认前置 ticket 已关闭；前置未满足时输出 `BLOCKED`，保留证据，不跨阶段补做。
4. 阶段完成后写交接报告并停止。下一阶段读取该报告，不在同一上下文顺手扩大范围。
5. 当前 `0.113.0` Workshop 状态未稳定前，只能执行阶段 0 的只读检查和不依赖快照的规划；不得把实时 Workshop 目录作为运行时输入。

## 阶段总览

| 阶段 | 目的 | 前置 | 主要交付 |
| --- | --- | --- | --- |
| 0 | 游戏身份、Workshop 稳定性和 canonical input 冻结 | 无 | `0.113.0` profile 或精确阻塞报告 |
| 1 | 新快照输入审计和适配边界 | 0 PASS | 输入审计、分类和 seam 设计 |
| 2 | ModCatalog 和 manifest 解析 | 1 PASS | profile-aware catalog、稳定摘要、解析错误 |
| 3 | 依赖闭包和精确兼容变体 | 2 PASS | 拓扑顺序、依赖诊断、变体选择 |
| 4 | 内部标准模型和合成 fixture | 2 PASS | 模型、转换器外壳、错误分类和 fixture |
| 5 | 独立 worker 和运行时隔离 | 3、4 PASS | worker、写入拦截、run manifest |
| 6 | 原版 M1 全流程回归 | 0、5 PASS | 原版 Victory/Death、repeat/replay、回归报告 |
| 7 | BaseLib/RitsuLib/MinionLib foundation gate | 3、5、6 PASS | foundation 语义矩阵和 fixtures |
| 8 | 第一条角色全流程纵切片 | 7 PASS | 一个角色的 flow/content 双门闭环 |
| 9 | 直接角色波次 | 8 PASS | Watcher/Aemeath/figure_Saya/Ryoshu 逐个结果 |
| 10 | RitsuLib 角色波次 | 8、9 PASS | Remilia/LexNinja2/YukiMakoto 逐个结果 |
| 11 | 复杂角色和复合玩法 | 8、9、10 PASS | Kaguya/Downfall/St2bs/Acheron/Shadowverse 结果 |
| 12 | 固定角色分母矩阵 | 9、10、11 有结果 | 全量 primary/repeat/replay/failure 矩阵 |
| 13 | Workshop 样本准入（可选） | 12 总体 PASS | 独立样本快照和双门结果 |
| 14 | 验收、停点和下一路线 | 12、13 完成或明确排除 | 总报告、失败分母、下一唯一入口 |

## 模型与 Reasoning 建议

模型选择按任务风险分层：`gpt-6.1-sol` 负责只读审计、矩阵和报告；`gpt-6.1-terra` 负责 C#、PowerShell、fixture、worker 和适配器实现；`gpt-6-astra` 负责原生生命周期、共享 foundation、复杂 Mod 和最终独立复核。Reasoning 使用 `medium`、`high` 或 `xhigh`；不要为了机械改文档消耗高推理额度。

| 阶段 | 推荐模型 | Reasoning | 适合的工作 |
| --- | --- | --- | --- |
| 0 | `gpt-6.1-sol` | `high` | 读取游戏/Workshop 状态、核对哈希、冻结 profile、识别环境阻塞 |
| 1 | `gpt-6.1-sol` | `high` | 全量输入审计、分类、证据影响图和 seam 设计 |
| 2 | `gpt-6.1-terra` | `high` | ModCatalog、manifest 解析、稳定排序和错误测试 |
| 3 | `gpt-6.1-terra` | `high` | 依赖图、拓扑顺序和精确兼容变体 |
| 4 | `gpt-6.1-terra` | `medium` | 内部模型、转换器外壳、合成 fixture 和错误码 |
| 5 | `gpt-6.1-terra` | `xhigh` | 进程隔离、写入拦截、程序集边界和清理验证 |
| 6 | `gpt-6-astra` | `xhigh` | 原版 NativeRun 全流程、终态、RNG/trace 和回归判断 |
| 7 | `gpt-6-astra` | `xhigh` | BaseLib/RitsuLib/MinionLib 共享语义和 foundation gate |
| 8 | `gpt-6-astra` | `high` | 第一条角色的完整 flow/content 双门纵切片 |
| 9 | `gpt-6.1-terra` | `high` | 直接角色的重复适配和单 Mod 生命周期矩阵 |
| 10 | `gpt-6.1-terra` | `high` | RitsuLib 角色、Hook、卡牌、遗物和 Power |
| 11 | `gpt-6-astra` | `xhigh` | Downfall、Acheron、St2bs、Kaguya、Shadowverse 等复杂边界 |
| 12 | `gpt-6.1-sol` | `high` | 固定分母批量执行、矩阵汇总和状态聚合 |
| 13 | `gpt-6.1-sol` | `high` | 单个 Workshop 样本的重复性执行和证据整理 |
| 14 | `gpt-6-astra` | `high` | 独立验收、证据 lineage、失败分母和下一路线 |

### 模型使用规则

- 阶段 0–1 的只读事实优先由 `gpt-6.1-sol/high` 完成；它不应修改源码来“验证”事实。
- 阶段 2–5 的实现优先由 `gpt-6.1-terra` 完成；阶段 5 使用 `xhigh`，因为错误的隔离判断会污染后续所有证据。
- 阶段 6–8、11 和 14 使用 `gpt-6-astra`，因为这些阶段要同时判断原生生命周期、跨库语义、终态分类和证据边界。
- 阶段 9–10 的单 Mod 适配可使用 `gpt-6.1-terra/high`；遇到共享 foundation 或原生终态争议时升级到 `gpt-6-astra/xhigh`。
- 阶段 12 的矩阵汇总完成后，最好用独立的 `gpt-6-astra/high` 复核，不让同一个 Agent 同时产生和批准总体 PASS。
- `gpt-6-luna/low` 只适合机械格式整理、链接检查和报告排版，不用于兼容性判断、原生执行或 gate 结论。

复制阶段提示词时，在通用启动前缀末尾补一行：

```text
本阶段模型：<model>；Reasoning：<low|medium|high|xhigh>。
严格按本阶段范围工作，不因为模型能力更强而扩大阶段边界。
```

## 通用启动前缀

```text
你在 D:\STS2-Simulator-Lab 以独立 Agent 工作。

先读取并遵守：
- AGENTS.md
- GLOSSARY.md
- docs/agents/domain.md
- docs/agents/issue-tracker.md
- docs/agents/triage-labels.md
- docs/adr/README.md 及涉及本阶段的 ADR
- docs/prompts/MOD_RE_ADAPTATION_PHASE_PROMPTS_0113.md
- 当前阶段指定的计划、ticket 和上一阶段报告

开始工作前：
1. 读取当前分支、HEAD、git status 和已有未提交修改。
2. 保护用户已有修改；不要 reset、clean、checkout、覆盖式复制或删除它们。
3. 如果首次使用 gh 或 GitHub-backed git，先执行：
   . .\tools\maintenance\Set-GitHubSession.ps1
4. 读取并确认当前 canonical-input profile：<profile-path>。
5. 目标必须是 profile 声明的精确游戏版本、commit、main assembly hash、Mod snapshot、依赖闭包、配置、seed、collector 和 adapter。
6. 缺少 profile、profile digest 不匹配、快照仍在更新或精确兼容变体不存在时，停止并输出 BLOCKED。

共同边界：
- 只读固定快照；不把实时 Workshop 目录当作运行时输入。
- 不修改、重打包、替换、反编译或覆盖 DLL、PCK、资源和 manifest。
- 不访问真实玩家存档、正式设置、Steam Cloud、正式游戏数据或游戏 UI。
- Mod DLL 只在独立 worker/NativeRun 进程加载；核心模拟器只依赖内部标准模型。
- 不修改 Mod 原有代码，不重写二进制，不运行时打补丁，不注入结果，不用假 DTO 冒充生命周期。
- 未建模语义必须分类为 Unsupported、RuntimeFailure 或 BLOCKED；加载成功不等于玩法兼容。
- 共享 foundation 不足时不能写单 Mod 特判绕过。
- 每次运行使用新的 .build/runs/<profile>/<phase>/ 目录，并记录 profileId、profileDigest、seed、输入摘要和 producer lineage。
- 默认不提交、不推送、不创建 PR；只有当前 ticket 或用户明确要求时才进行 Git 操作。

本阶段只完成指定范围。完成后写交接报告并停止，不自行进入下一阶段。
```

## 阶段 0：游戏身份、Workshop 稳定性和 canonical input

```text
执行阶段 0，只做输入就绪检查和 canonical-input profile 冻结，不改运行时代码。

读取本地游戏 release_info、Steam app manifest、Workshop 状态文件和现有固定输入。

完成：
1. 记录游戏 version、commit、branch、main assembly hash、Steam AppID、build ID 和输入文件 SHA-256。
2. 确认 Workshop 更新已完成：NeedsUpdate=0，NeedsDownload=0，已安装与最新 manifest 不再漂移。
3. 在更新稳定后，从只读 Workshop 输入捕获新的 Mod snapshot 和 manifest；不得直接使用 live Workshop 目录。
4. 记录 snapshot ID、文件数、总字节数、逐文件 SHA-256、依赖闭包、配置、seed 集合、collector/adapter 版本和 profile digest。
5. 生成版本化 JSON profile；游戏/Mod 字节和本地锁留在 .build，profile 只保存可审计元数据和摘要。
6. 保持 `canonical-run-input/v1` 外层结构，并为 profileId、profileDigest 和 producer lineage 预留字段；没有结构性缺口时不升 v2。

NeedsUpdate 仍为 1、manifest 仍漂移、snapshot 无法只读捕获或任一 digest 不一致时，输出 BLOCKED 和第一个差异。

交付：profile 文件、snapshot manifest、输入审计报告和精确阻塞说明。不要进入阶段 1。
```

## 阶段 1：输入审计和适配边界设计

```text
执行阶段 1，只读审计新的 0.113.0 profile 和 Mod snapshot。

完成：
1. 读取全部来源 manifest、兼容目录、变体清单、依赖和文件摘要。
2. 按 manifest、affects_gameplay 和实际能力初筛 role-bearing、dependency、functional、resource-only、excluded。
3. 从新 snapshot 重新生成 catalog、dependency closure 和预期角色分母；旧 12 条只作比较，不复用旧状态。
4. 读取 NativeRun、build manifest、run manifest、Mod worker、旧 M1/Eleanor 证据，标出 affected evidence 和可复用 seam。
5. 明确 ModSource、ModManifest、ModDependency、CapabilityReport、CompatibilityReport、错误记录和 worker 边界的最小字段。
6. 画出外部 Mod 输入到内部标准模型的边界，确认核心不引用外部 DTO。
7. 列出阶段 2 至阶段 14 的拟修改文件、测试矩阵和阻塞关系。

输出必须区分静态事实、运行时未知项、设计决定、affected evidence 和不可逆边界。不加载 Mod，不执行玩法，不修改代码。
完成报告后停止。
```

## 阶段 2：ModCatalog 和 manifest 解析

```text
执行阶段 2，实现 profile-aware ModCatalog 和 manifest 解析。

范围：
- 只读取 profile 指定的 snapshot 和 manifest。
- 支持 mod_manifest.json 及各 Mod 自有 JSON manifest 的实际形状。
- 规范化 ModSource、ModManifest、ModDependency 和来源文件摘要。
- 以相对路径、Workshop ID、Mod ID 的明确规则稳定排序。
- 生成稳定 catalog digest、profile digest 关联和可审计解析报告。
- 对缺文件、无效 JSON、缺必填字段、非法版本、重复 Mod ID、路径逃逸返回稳定错误码。
- 不在代码中复制 game version 或 snapshot 常量。

测试至少覆盖正常 BaseLib、RitsuLib、MinionLib、Watcher，以及缺字段、无效格式、重复 ID、排序扰动和重复解析。

完成标准：两次解析的模型摘要、profile 绑定和错误分类一致；snapshot 未修改。完成报告后停止。
```

## 阶段 3：依赖图和精确兼容变体

```text
执行阶段 3，在 ModCatalog 之上实现依赖闭包和 profile 选择的兼容变体。

完成：
1. 解析最小版本约束、无版本约束、依赖缺失和循环依赖。
2. 对当前 profile 选择精确兼容目录；不存在精确目录时返回 UnsupportedVersion，不静默回退。
3. 输出稳定拓扑加载顺序、依赖闭包、变体摘要和诊断。
4. 区分 DependencyMissing、UnsupportedVersion、InvalidValue、DuplicateId 和 RuntimeFailure。
5. 记录 BaseLib、RitsuLib、MinionLib、YukiMakoto、Watcher、Remilia、LexNinja2、Shadowverse 的闭包。

测试覆盖缺依赖、循环、最低版本不满足、兼容目录缺失和依赖顺序扰动。

禁止加载 DLL。完成测试和交接报告后停止。
```

## 阶段 4：内部标准模型、错误码和合成 fixture

```text
执行阶段 4，建立不依赖真实 Mod DLL 的内部标准模型和最小 fixture 集。

模型至少覆盖：CharacterDefinition、CardDefinition、RelicDefinition、PowerDefinition、EnemyDefinition、EncounterDefinition、EventDefinition、RewardDefinition、ModDependency、HookCapability、CompatibilityReport。

错误分类至少覆盖：MissingFile、InvalidFormat、UnsupportedVersion、MissingField、InvalidValue、DuplicateId、DependencyMissing、ConversionError、DataError、Unsupported、DeterminismMismatch、BudgetExceeded、RuntimeFailure。

每类错误记录稳定码、对象/路径、可重试性、是否阻止继续和修复方向。

建立正常、缺文件、无效格式、不支持版本、缺字段、非法值、重复 ID、缺依赖、稳定排序和重复转换 fixture。

完成标准：正常 fixture 能进入内部模型；失败分类稳定；同输入两次转换摘要一致；失败不污染注册表；不加载真实 Mod。完成后停止。
```

## 阶段 5：只读 worker 和运行时隔离

```text
执行阶段 5，建立 profile 绑定的黑盒 Mod worker 边界。

完成：
1. Mod DLL 只在独立 worker 进程加载，核心模拟器保持内部模型边界。
2. worker 只能看到 profile 批准的 manifest、DLL、PCK 和资源路径。
3. 真实 Workshop 枚举、正式存档、正式设置和正式游戏数据访问必须被阻止并记录。
4. 写入尝试进入隔离错误记录，不返回成功假象。
5. 每次运行使用新进程和新目录，输出最小 run manifest、日志、profile 摘要和 worker lineage。
6. 与 NativeRun、build manifest、run manifest、seed、replay 和 determinism 检查衔接。

验证正常加载、缺 manifest、错误 DLL、依赖缺失、路径逃逸、写入尝试、重复发现和进程清理。
不要接入角色玩法。需要扩大宿主权限时立即 BLOCKED。完成后停止。
```

## 阶段 6：原版 M1 全流程回归

```text
执行阶段 6，只验证更新后的原版流程，不接入新的角色 Mod。

在现有 NativeRun 的最高稳定 seam 上重跑 M1 原版契约：
- 合法开局、房间/战斗/奖励/幕间推进和清理。
- 真实 RunVictory 或真实 Death。
- primary、独立 repeat、replay 和 failure control。
- 完整状态、RNG、trace、run-manifest、profile digest 和终态分类。
- 受 beta 影响的幕间转换、奖励闭合、终态和重放定向回归。

BudgetExceeded、Unsupported、RuntimeFailure、EnvironmentBlocked、EngineError、策略停止和进程崩溃必须保持独立分类，不能提升为终态。

验收：原版运行可真实到达 Victory/Death；repeat/replay 边界和 digest 一致；Core checks、既有 native slice 和历史证据读取入口通过。完成报告后停止。
```

## 阶段 7：BaseLib、RitsuLib、MinionLib foundation gate

```text
执行阶段 7，只验证共享 library compatibility foundation，不接受角色 Mod 通过。

为 BaseLib、RitsuLib、MinionLib 建立并验证语义矩阵：
- 注册和初始化。
- ModelDb/内容创建。
- 事件、监听和 Hook 进入/退出。
- 卡牌、遗物、Power、Enemy、Minion 生命周期。
- 跨房间状态、持久化和战斗结束清理。
- 缺依赖、失败初始化、重复注册和新进程隔离。

每个语义都要有真实 fixture、profile 绑定、正常场景和边界/失败场景。非玩法 API 单独记录，不计入 foundation gate。

验收：foundation 语义矩阵可复核；失败不会污染后续进程；没有单 Mod 特判；foundation gate 状态明确为 PASS、PARTIAL 或 BLOCKED。完成后停止。
```

## 阶段 8：第一条角色全流程纵切片

```text
执行阶段 8，只选择一个由新 profile 重新分类、且 foundation 已满足的 role-bearing Mod。

候选选择以新 snapshot 的 catalog 和依赖闭包为准；不要默认沿用旧版本的 YukiMakoto/Watcher 选择。记录选择理由和未选候选。

必须完成：
- 精确依赖闭包、角色选择和自定义身份观察。
- 初始卡组/遗物、合法战斗、奖励、房间推进和清理。
- 真实 RunVictory 或真实 Death。
- primary、独立 repeat、replay、failure control。
- 所有冻结 content unit 的适用 lifecycle checkpoint 和 interaction contract。

可达内容必须在真实 run 中观察；不可达内容才可使用真实注册、回调和清理 probe。验收分别报告 foundation、flow gate、content gate、stability 和 platform capability。完成一个角色后停止。
```

## 阶段 9：直接角色波次

```text
执行阶段 9，只处理一个直接角色型 Mod：<mod-id>（Workshop ID <workshop-id>）。

沿用阶段 8 的 primary/repeat/replay/failure 契约，完成角色选择、初始状态、战斗、奖励、推进、清理和真实 Victory/Death；逐项完成 content unit lifecycle matrix 和 interaction risk table。

重点检查自定义角色初始化、卡牌/遗物/Power/token 的选择路径，以及任何 Godot、UI、地图或保存依赖。Watcher 的负 canonical-cost token Card 只有在新 profile 的内容矩阵实际出现时才纳入。

无法安全建模时输出精确 Unsupported/RuntimeFailure，保留输入和新进程证据。完成一个 Mod 后停止，不并行接入其他角色。
```

## 阶段 10：RitsuLib 角色波次

```text
执行阶段 10，只处理一个依赖 RitsuLib 的角色型 Mod：<mod-id>。

强制使用 profile 选择的精确 RitsuLib/角色兼容变体。完成依赖顺序、加载身份、自定义角色、卡牌、遗物、Power、Hook、奖励和至少一个 RitsuLib 特有战斗语义。

运行 full-run coordinator 到真实 Victory/Death，并产生 primary/repeat/replay/failure、能力矩阵、生命周期和交互证据。未触发内容保留 Unrun 或用真实 probe 补齐；Unsupported 不得改写成成功。

核心不得引用 RitsuLib 外部类型。完成一个角色后停止。
```

## 阶段 11：复杂角色和复合玩法波次

```text
执行阶段 11，只处理一个复杂角色或复合玩法 Mod：<mod-id>。

先从一个明确内容表面建立证据：自定义敌人/遭遇、事件/奖励/资源账本，或 Minion/组件卡/战斗清理路径。确认其能在真实 run 中合法触发，再接入 full-run。

完整第四幕、多 Boss、多角色、完整 UI/地图/保存/网络不是默认前置，但未覆盖能力必须进入矩阵。Shadowverse/Minion 必须把组件级证据提升到真实 RunVictory/Death 或明确记录 flow stop。

验收：内容身份实际见证；content unit 状态、lifecycle、interaction、flow、stability 和 failure 证据完整；所有未支持语义有原因。完成一个 Mod 后停止。
```

## 阶段 12：固定角色分母全量矩阵

```text
执行阶段 12，只做新 profile 固定角色分母的批量验证和汇总，不新增适配语义。

按新 snapshot 冻结的 role-bearing 分母逐个执行：
- 新进程 primary/repeat。
- 基于 primary 的 replay。
- failure control。

每个条目记录 profileId/profileDigest、snapshot digest、Workshop ID、Mod/依赖版本、精确变体、seed、配置、custom identity、foundation/flow/content/stability/platform 状态、终态、digest、状态/RNG/trace、run manifest、content unit/lifecycle/interaction 证据和错误码。

任何 Partial、Unsupported、RuntimeFailure、Unrun 或 BLOCKED 都保留在分母；不能用批量摘要覆盖单 Mod 失败。总体只能判定 PASS、PARTIAL 或 BLOCKED。完成矩阵报告后停止。
```

## 阶段 13：Workshop 样本准入（可选，当前路线默认延期）

```text
执行阶段 13 只在固定角色分母总体 PASS 后运行；若存在未解决的 foundation、flow、content、stability、RuntimeFailure 或 Unrun，不得启动。

先创建独立的 0.113.0 Workshop sample snapshot、manifest、选择 seed、来源理由、依赖闭包和 profile。不得扩大或修改固定角色分母。

每次只执行一个 sample：完成输入审计、worker 隔离、foundation、角色选择、full-run、content/lifecycle/interaction 矩阵、primary/repeat/replay/failure 和能力报告。真实 Victory/Death、Unsupported、RuntimeFailure 和 BLOCKED 都保留原始原因。

当前 re-adaptation baseline 不包含此阶段；除非地图和最终验收明确重新打开 Workshop 范围，否则输出 DEFERRED 并停止。
```

## 阶段 14：验收、停点和下一路线

```text
执行阶段 14，只做独立复核、汇总和停点报告，不新增代码或接入新的 Mod。

汇总：
- canonical-input profile、snapshot、依赖闭包、collector/adapter lineage 和 evidence retention 状态。
- 原版 M1 回归、foundation、固定 role-bearing 分母的 flow/content/stability 状态。
- 每个条目的 primary/repeat/replay/failure 证据、终态、digest、content unit 矩阵和错误分母。
- Partial、Unsupported、RuntimeFailure、Unrun、Blocked 以及独立的 platform capability 缺口。
- 旧 evidence 的 historical/affected/active revalidation/superseded 分类和恢复指针。

重新运行 Core checks、profile/manifest validators、Mod worker、foundation fixtures、原版 slice 和已完成角色回归。报告总体 PASS、PARTIAL 或 BLOCKED，并给出下一唯一入口。

本阶段之后才可另开性能、策略、Workshop 扩展或公共 Mod SDK 路线。完成报告后停止，默认不提交、不推送。
```

## 统一交接报告模板

```markdown
# <阶段名称> 交接报告

## 状态

PASS / PARTIAL / BLOCKED

## Canonical input

- profileId / profileDigest:
- game version / commit / main assembly hash:
- snapshot ID / digest:
- dependency closure:
- seed / configuration:
- collector / adapter lineage:

## 当前分支和工作区

- branch / HEAD:
- git status 摘要:
- 既有未提交修改是否保持原状:

## 实际修改

- 修改文件:
- 新增报告/fixture/manifest:
- 未修改的关键输入:

## 执行过的命令和结果

列出命令、退出码、关键摘要和证据路径。

## 验收标准

逐项写 PASS、PARTIAL、BLOCKED、Unsupported、RuntimeFailure 或 Unrun，并附证据。

## Evidence lineage

说明哪些旧证据是 historical、affected、active revalidation 或 superseded，以及 recovery pointer。

## 已知缺口

列出未支持语义、失败输入、预算、环境和权限阻塞。

## 下一唯一入口

只写一个下一阶段或 ticket；如果没有安全入口，写明精确阻塞。

## Git

是否提交、推送或创建 PR：
```

## 阶段纪律

- 阶段通过以证据为准，不以代码量、加载数量或单场战斗为准。
- 一次只推进一个阶段、一个 Mod 或一个明确内容表面。
- 旧 `0.111.0` 提示词只用于读取历史证据和复现旧 profile，不用于新版本验收。
- M2-7 Workshop 样本、性能、策略、UI、Steam、网络、存档和公共 SDK 不得从阶段 8–12 中顺手扩大进入。
- 发生路径、哈希、权限、预算、数据格式或运行时语义阻塞时，在安全点停止并报告精确阻塞。
