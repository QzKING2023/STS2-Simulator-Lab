# STS2 `0.113.1` re-adaptation: one-session execution prompts

This document turns the re-adaptation plan into prompts that can be copied into a fresh Codex session. Each prompt is one bounded session. A session may use parallel child agents, but the main session owns integration, verification, review, and closure.

## Shared session contract

Paste this block before any phase-specific prompt:

```text
工作目录：D:\STS2-Simulator-Lab

目标：在当前阶段内完成一个可验证的端到端切片。阶段结束前必须完成集成、测试、code-review、提交和 worktree 清理。

先读取：AGENTS.md、GLOSSARY.md、相关 docs/adr、阶段输入报告，以及本提示词指定的文件。

当前 canonical target：游戏 v0.113.1，commit d09d48e5，main assembly hash 358281912。旧 v0.111.0 证据只能作为 historical/affected evidence，不能改名复用。

保护规则：保留工作区中与本阶段无关的 dirty/untracked 修改；不修改、不重打包、不反编译、不提交本地游戏或 Workshop 二进制；不把 CVC DLL、规则或 payload 复制进仓库。

实现规则：使用 TDD 的红—绿—重构循环；测试公共 seam，不测私有实现。并行 Agent 分到互不重叠的文件和产物；只有主会话集成共享文件。

关闭规则：阶段结束时不得留下 BLOCKED、Unrun 或未解释的失败。可接受的最终状态是 PASS、PARTIAL、UNSUPPORTED 或 RUNTIME_FAILURE；每个非 PASS 状态都必须有稳定错误码、复现输入、证据路径和后续范围说明。

验证命令：
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check

最终回复必须包含：完成项、未通过项及其最终分类、修改文件、验证命令和结果、提交 hash、是否清理 worktree。
```

## Model recommendations

| Role | Recommended model | Reasoning | Use |
|---|---|---:|---|
| Main session / integration | `gpt-6.2-sol` | high | 代码库导航、任务编排、合并、测试和最终决策 |
| Hard native/runtime diagnosis | `gpt-6.2-astra` | high/xhigh | Godot、程序集加载、崩溃和复杂兼容性判断 |
| Child implementation | `gpt-6.2-sol` | high | TDD、局部模块修改、fixture 和脚本迁移 |
| Child audit/research | `gpt-6-luna` | low/medium | 只读盘点、manifest/hash 核对、报告生成 |
| Child review | `gpt-6.2-sol` | medium | 针对单个 diff 的 Standards/Spec 检查 |

Use at most three children per session. A child that touches native runtime or binary metadata should use `gpt-6.2-astra`; a child that only reads and reports should use `gpt-6-luna`. The main session must use `gpt-6.2-sol` unless the task is primarily native/runtime work or crash diagnosis, in which case use `gpt-6.2-astra`.

## Mandatory child-model dispatch

The model table is an execution rule. The main session must choose a child model before every dispatch; it must not rely on model inheritance.

When using `collaboration.spawn_agent`, pass all of these fields explicitly:

```javascript
await collaboration.spawn_agent({
  task_name: "short_role_name",
  fork_turns: "none",
  model: "gpt-6.2-sol",
  reasoning_effort: "high",
  message: "Use the context pointers below. Own only the assigned files and return a patch, test result, and final classification."
});
```

`fork_turns: "none"` is required when `model` or `reasoning_effort` is overridden. Put the needed context in the dispatch message as pointers to repository documents; do not switch to an inherited full-history fork merely to pass context. A dispatch without an explicit `model` is invalid for this project.

Use this routing table:

| Child task label | Required model | Required reasoning effort |
|---|---|---:|
| `audit`, `hash`, `manifest`, `report` | `gpt-6-luna` | low or medium |
| `compatibility`, `preflight`, `lineage` | `gpt-6.2-sol` | medium |
| `implementation`, `schema`, `fixture`, `script` | `gpt-6.2-sol` | high |
| `native`, `godot`, `assembly`, `crash`, `runtime` | `gpt-6.2-astra` | high |
| `review`, `test`, `verification` | `gpt-6.2-sol` | medium |

Before dispatching, the main session should write a small routing table in its commentary or scratch notes: `child name → task label → model → reasoning_effort → owned files`. After every child returns, the main session must verify that the requested model was used before integrating the result.

When using `implement-spec`, preserve this routing rule. If the available implementation dispatcher does not expose an explicit `model` field, do not accept inherited-model dispatch as a success condition: manually dispatch the ready frontier with `collaboration.spawn_agent` using the table above, then perform the same merge, review, and cleanup steps.

## Prompt 0 — freeze the `0.113.1` canonical profile

**Blocked by:** None

```text
执行阶段 0：封存 v0.113.1 canonical input profile。

并行派发四个子任务：
1. `audit`：核对 release_info.json、sts2.dll、commit、main assembly hash 和 Steam BuildID；使用 `gpt-6-luna` / `medium`。
2. `hash`：捕获当前 Workshop snapshot、逐文件 SHA-256、manifest 和依赖闭包；使用 `gpt-6-luna` / `medium`。
3. `audit`：扫描活动代码路径中的 0.111.0 硬编码，区分 historical entry point 和 active entry point；使用 `gpt-6-luna` / `medium`。
4. `verification`：运行现有 Core checks，记录基线和现有 dirty/untracked 文件；使用 `gpt-6.2-sol` / `medium`。

主会话必须按 Mandatory child-model dispatch 显式派发这四个模型，不得让它们继承主会话模型。

集成要求：生成真实 profile、snapshot manifest 和 phase-zero report；旧输入标记为 historical/affected；不能覆盖旧 snapshot。

完成条件：profile.Validate() 通过；snapshot digest 稳定；依赖、seed、configuration、adapter、collector 完整；Core checks 通过；没有未分类的输入缺口。
```

## Prompt 1 — finish the profile-aware Core seam

**Blocked by:** Prompt 0

```text
执行阶段 1：完成 canonical profile 在 Core、catalog、dependency resolver 和 adapter 的接线。

并行派发：
1. `implementation`：检查 CanonicalInputProfileV1、CanonicalRunInputV1 和 run manifest 的 lineage 校验；使用 `gpt-6.2-sol` / `high`。
2. `implementation`：让 ModCatalog/DependencyResolver 使用显式 profile target，禁止静默回退到其他兼容目录；使用 `gpt-6.2-sol` / `high`。
3. `implementation`：让 ModAdapter 使用 profile target、profile digest 和 exact variant；使用 `gpt-6.2-sol` / `high`。
4. `test`：为 digest mismatch、seed/configuration mismatch、invalid target 和 missing variant 增加公共 seam 测试；使用 `gpt-6.2-sol` / `medium`。

保留旧无参数入口作为 0.111.0 historical wrapper；不要全局替换旧常量。

完成条件：一个真实 0.113.1 profile 可以生成合法 canonical-run-input；resolver、adapter、report 的 target/profile 一致；Core checks 通过。
```

## Prompt 2 — migrate native runner and Mod worker

**Blocked by:** Prompt 1

```text
执行阶段 2：把 native build/run、Mod worker、run manifest 和 failure manifest 接入 canonical profile。

并行派发：
1. `native`：迁移 native build/run 参数和 build identity；使用 `gpt-6.2-astra` / `high`。
2. `implementation`：迁移 Mod worker 的 snapshot、依赖、collector、adapter 和写入隔离；使用 `gpt-6.2-sol` / `high`。
3. `implementation`：迁移 evidence manifest，使 primary/repeat/replay/failure 都携带 profile lineage；使用 `gpt-6.2-sol` / `high`。
4. `verification`：保留并验证旧 0.111.0 historical command；使用 `gpt-6.2-sol` / `medium`。

完成条件：用 0.113.1 profile 执行一次最小 native slice；输出 profile-bound manifest；失败时仍写出可验证的 RuntimeFailure/EnvironmentBlocked 证据；Core checks 和相关脚本通过。
```

## Prompt 3 — implement the clean-room compatibility preflight

**Blocked by:** Prompt 1; may run in parallel with Prompt 2

```text
执行阶段 3：实现独立的 profile-bound compatibility preflight，不复制或反编译 CVC。

并行派发：
1. `schema`：建立规则表：RenamedApi、MethodSignature、Field、ReturnType、NameLookup、HarmonyTarget、Override；使用 `gpt-6.2-sol` / `high`。
2. `assembly`：建立 source/target version pair 校验和 deterministic rule loading；使用 `gpt-6.2-astra` / `high`。
3. `implementation`：建立 repaired-copy cache，保留原始文件并写出 source/repaired digest；使用 `gpt-6.2-sol` / `high`。
4. `fixture`：建立 unsupported fixture：旧 IL transpiler、foundation binding、resource/native extension、major gameplay change；使用 `gpt-6.2-sol` / `medium`。

完成条件：至少一个 harmless API drift fixture 能修复；原始 bytes hash 不变；修复报告可重放；不支持场景稳定返回 Unsupported；预检结果不会伪装成 flow/content gate 通过。
```

## Prompt 4 — verify the shared foundation

**Blocked by:** Prompt 2 and Prompt 3

```text
执行阶段 4：在 v0.113.1 下验证 BaseLib、RitsuLib、MinionLib、CombatSolver 和 RandomForeseer foundation。

并行派发：每个共享库一个 fresh-process smoke test；另一个子任务验证 CombatSolver/RandomForeseer 组合加载、清理和 evidence lineage。Native smoke tests 使用 `gpt-6.2-astra` / `high`；evidence-lineage verification 使用 `gpt-6.2-sol` / `medium`。

完成条件：依赖闭包、加载顺序、程序集所有权、清理结果和最小真实动作都有证据。发现失败时在本会话内修复；无法安全支持的项必须关闭为 RuntimeFailure/Unsupported，并附复现输入和报告，不能留下 BLOCKED。
```

## Prompt 5 — Watcher first vertical slice

**Blocked by:** Prompt 4

```text
执行阶段 5：完成 Watcher 在 v0.113.1 profile 下的第一条完整 vertical slice。

并行派发：
1. `implementation`：catalog/preflight；使用 `gpt-6.2-sol` / `high`。
2. `native`：角色初始化和首战；使用 `gpt-6.2-astra` / `high`。
3. `native`：奖励/清理；使用 `gpt-6.2-astra` / `high`。
4. `verification`：Primary/Repeat/Replay/Failure 验证；使用 `gpt-6.2-sol` / `medium`。

必须覆盖：角色选择、初始牌组/遗物、首场战斗、奖励、离开战斗、teardown、同构建 replay。

完成条件：flow gate、content gate、stability gate 分开报告；负成本 token Card 等缺口要么实现，要么明确 Unsupported；不得用旧证据替代新 evidence。
```

## Prompt 6 — RitsuLib role batch

**Blocked by:** Prompt 5

```text
执行阶段 6：并行完成 Remilia、LexNinja2、YukiMakoto 三个 RitsuLib 角色切片。

每个子会话独占一个角色的报告目录和测试文件，完成 exact RitsuLib variant、角色初始化、首战、内容发现、四路 evidence 和能力矩阵。Remilia、LexNinja2、YukiMakoto 的运行子会话使用 `gpt-6.2-astra` / `high`；只读矩阵整理使用 `gpt-6-luna` / `medium`。

集成时只合并互不冲突的代码和报告。每个角色结束状态必须是 PASS、PARTIAL、UNSUPPORTED 或 RUNTIME_FAILURE；不保留 Unrun 或 BLOCKED。
```

## Prompt 7 — standalone role batch

**Blocked by:** Prompt 5

```text
执行阶段 7：并行完成 figure_Saya、Ryoshu、Acheron、Aemeath 四个独立角色的最小 native slice。

每个子会话验证角色初始化、首战、teardown、replay 和依赖审计。运行子会话使用 `gpt-6.2-astra` / `high`；依赖审计使用 `gpt-6-luna` / `medium`。不能从静态程序集推断玩法语义。

完成条件：每个角色都有最终分类、证据路径、错误码和明确的已支持/未支持内容清单；任何初始化依赖问题在本会话内关闭，不把模糊原因交给下一会话。
```

## Prompt 8 — Kaguya event/reward slice

**Blocked by:** Prompt 5

```text
执行阶段 8：完成 Kaguya 的事件、奖励、资源账本和一个 Map/Save 边界切片。

并行派发：事件/奖励和资源账本使用 `gpt-6.2-sol` / `high`；native lifecycle 使用 `gpt-6.2-astra` / `high`；failure classification 使用 `gpt-6.2-sol` / `medium`。

完成条件：已支持内容有 fresh evidence；UI、Map、Save 等无法安全支持的表面明确为 Unsupported；不把窄切片 runner Pass 写成整包兼容。
```

## Prompt 9 — Downfall minimal role slice

**Blocked by:** Prompt 4

```text
执行阶段 9：完成 Downfall 的一个角色、一个首战、一个奖励或清理路径。

范围固定为最小纵向切片，不扩展到完整多角色包。并行派发：初始化/依赖使用 `gpt-6.2-sol` / `high`；native battle 使用 `gpt-6.2-astra` / `high`；evidence replay 使用 `gpt-6.2-sol` / `medium`；failure isolation 使用 `gpt-6.2-astra` / `high`。

完成条件：该角色要么完成四路证据，要么以 deterministic Unsupported/RuntimeFailure 关闭；保留完整复现输入，不留下 BLOCKED。
```

## Prompt 10 — St2bs minimal content slice

**Blocked by:** Prompt 4

```text
执行阶段 10：完成 St2bs 的基础初始化、一个角色或敌人、一场战斗和 teardown。

并行派发：版本/依赖审计使用 `gpt-6-luna` / `medium`；初始化使用 `gpt-6.2-sol` / `high`；战斗 lifecycle 使用 `gpt-6.2-astra` / `high`；evidence classification 使用 `gpt-6.2-sol` / `medium`。

完成条件：明确是 profile mismatch、BaseLib binding、资源/native failure 还是 gameplay gap；任何失败都必须产生稳定报告和最终分类。
```

## Prompt 11 — MinionLib and Shadowverse composite slice

**Blocked by:** Prompt 4 and Prompt 5

```text
执行阶段 11：完成 MinionLib + Shadowverse Beyond Mod 的最小复合切片。

并行派发：Minion lifecycle 和组件卡牌使用 `gpt-6.2-astra` / `high`；RitsuLib/MinionLib dependency closure 使用 `gpt-6.2-sol` / `high`；超大 DLL metadata/failure isolation 使用 `gpt-6.2-astra` / `high`。

完成条件：至少一个随从生命周期和一个组合卡牌有真实 evidence；超大 DLL 或复杂组件无法支持时，稳定关闭为 RuntimeFailure/Unsupported，不把 worker crash 留成 BLOCKED。
```

## Prompt 12 — non-role and resource isolation

**Blocked by:** Prompt 2

```text
执行阶段 12：处理 intentgraph2、皮肤、QoL、工具和纯资源包。

并行派发：重复程序集审计使用 `gpt-6.2-astra` / `high`；PCK/resource isolation 使用 `gpt-6.2-sol` / `high`；非玩法 catalog 分类和失败报告使用 `gpt-6-luna` / `medium`。

完成条件：非 role-bearing Mod 不进入角色分母；旧版本资源、重复程序集和 PCK-only 包都有明确加载/隔离结果；资源加载不被写成 gameplay compatibility。
```

## Prompt 13 — matrix, review, and release closure

**Blocked by:** Prompts 6–12

```text
执行阶段 13：完成 v0.113.1 全量矩阵和最终收口。

并行派发：role/content matrix 使用 `gpt-6-luna` / `medium`；flow/content/stability aggregation 使用 `gpt-6.2-sol` / `high`；historical evidence lineage 使用 `gpt-6.2-sol` / `medium`；full regression 使用 `gpt-6.2-astra` / `high`。

主会话执行：Core checks、全部阶段脚本、git diff --check、Standards/Spec code-review；更新 milestone、research、ADR 和下一轮 prompt。

完成条件：21 个 Workshop 条目都有最终分类；没有 Unrun、未解释的 BLOCKED 或未收口的失败；每个 PARTIAL/UNSUPPORTED/RUNTIME_FAILURE 都有证据、原因和范围；所有 worktree 清理；最终提交可审查。
```

## Issue handling policy

Do not batch-close the repository's issues before the new profile tickets exist. The current open issues mix unrelated performance work with stale `0.113.0` wayfinder decisions.

Recommended treatment:

| Issue | Recommendation | Reason |
|---|---|---|
| #23 `0.113.0` wayfinder map | Close as superseded only after this document and the `0.113.1` ticket graph are published | Its destination and fog describe the old target |
| #26 snapshot capture `0.113.0` | Close with a resolution comment pointing to the `0.113.1` phase-zero report | The snapshot target changed and the current Workshop state is stable |
| #32 wait for Workshop stability | Close as resolved with the observed `NeedsUpdate=0` / `NeedsDownload=0` evidence | The waiting condition is over |
| #30 foundation decision | Close as superseded after Prompt 4 ticket is created | Its question is still valid, but the target version changed |
| #31 role denominator decision | Close as superseded after the regenerated roster ticket is created | The denominator must be regenerated from the `0.113.1` snapshot |
| #22 evidence retention | Keep open | It remains a current cross-cutting maintenance task |
| #33–#41 performance graph | Keep open, or explicitly move to a separate performance project | These are valid but outside the compatibility route |

The safe order is:

1. Create the `0.113.1` spec and implementation tickets.
2. Link the new tickets to the relevant old issues.
3. Comment and close only the stale `0.113.0` wayfinder/task issues.
4. Keep performance and evidence-retention issues open unless their own scope is deliberately retired.

Closing an issue is a bookkeeping action, not a compatibility result. The new profile, reports, and ticket graph are the source of truth.
