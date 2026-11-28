# `0.113.x` 跨版本适配：单会话阶段执行路径

更新：2026-11-19。每个阶段都必须在一个新会话内完成：一个 seam、一个语义集或一个 Mod，阶段结束时集成、验证、审查并产生一个提交。当前 `0.113.1` 快照的 role-bearing 分母只有 `P3MakotoMod`；`MinionLib` 是 foundation，CVC 是适配器/functional 输入，旧 Watcher 等阵容只作历史对照或未来新快照准入，不能直接套入当前分母。

> **状态：历史执行路径。** 当前活动实现以 profile-bound Developer Compatibility Preview（GitHub #52 及 #53–#57）为准；本文件保留旧阶段提示和验证预算，避免把已关闭的 CV-6/CV-7/CV-8 重新当作活动票据。

## 模式 A：日常探索 / 排障（Probe / Fix，配合 `$stop-that-shit`）

当你在阶段内排查崩溃、验证单次提交或做状态汇总（而不是做最终阶段提交/里程碑封版）时，使用以下轻量契约，避免反复验证、多路重跑和防御性废话：

```text
工作目录：D:\STS2-Simulator-Lab
模式：Probe / Fix（非 Gate 收口）

先读取：AGENTS.md、docs/architecture/DEFENSE_BOUNDARY_POLICY.md，以及本任务直接相关的输入报告或源码；除非涉及术语定义或特定 ADR 边界，不预读 GLOSSARY.md、历史 M1 文档或无关 ADR。

验证预算：
- 最多执行 1 次目标切片 + 1 次直接受影响检查（未改 C#/schema/contract 代码时跳过 Core.Checks）。
- 若现有 .build/ 产物的源码摘要与 HEAD 一致，直接复用，禁止仅因更新 manifest 的 sourceRevision 字段而重新 build。
- 命中目标崩溃消失或出现新的下游独立报错时立即停止，不自动扩展到 Repeat/Replay/Failure 四路或额外 seed 对照。

推理与表达：常规核对/验证用 medium；仅原生崩溃或深层 C# 修改用 high（high 卡住再升 xhigh）。只用一句话正向声明实测范围（Verified: <提交/构建>, <命令>, <结果>），不堆砌“不代表/不等于/未证明”免责声明。
```

### 配合 `stop-that-shit` / `stss` 的推荐起手式

> 说明：`stop-that-shit` 的 Guard 会拦截只读模式下的写文件、未授权依赖、超额子代理和冗余哈希，但**不会限制只读验证命令的次数**；因此在 `monitor` / `answer` 时应同时写明**命令上限**与**复用已有 build**，必要时用 `$stss` 收紧输出文风：

```text
# 1) 快速状态/下一步问答（去废话）
$stop-that-shit answer -- $ask-matt 项目当前到哪一步、下一步做什么？按 AGENTS.md 正向声明范围，省略免责套话。

# 2) 单次提交验证（防反复重跑 / 防重建）
$stop-that-shit monitor -- 仅用现有 build（源码摘要匹配 HEAD 则不重建），跑 1 次 P3 primary 验证 <目标崩溃> 是否消失；拿到明确结果即停，不扩展 Repeat/Replay/Failure，不写免责声明。

# 3) 对已有冗长报告做去废话重写
$stss rewrite -- 保留事实、数字、路径和真实阻塞，删去防御性套话。
```

## 模式 B：阶段收口 / Gate 验收（Closeout）

在**新建阶段提交**或执行 `S6C` / `S8B` / `S9A` / `S10` 等明确门禁收口时，在新会话中粘贴本节，再粘贴下方对应阶段提示词。主会话从上一阶段提交开始，不依赖上一会话聊天上下文；子代理不提交、不推送，主会话集成后为整个阶段创建唯一提交。

```text
工作目录：D:\STS2-Simulator-Lab

先读取：AGENTS.md、GLOSSARY.md、相关 ADR、上一阶段提交、本阶段输入报告和本提示词。

主会话建议模型：文档/契约/编排用 gpt-6.2-sol / medium（复杂变更用 high）；Godot、程序集加载、native 崩溃或进程隔离用 gpt-6.2-astra / high。Native-heavy 阶段由 gpt-6.2-astra / high 直接承担主会话。

子代理由主会话自动路由，最多同时 3 个。派发前记录：任务标签 → 能力/推理要求 → 自动选定模型 → 独占文件/产物；调用 collaboration.spawn_agent 时显式传 fork_turns="none"、model、reasoning_effort，不允许模型继承。

路由：机械 audit/hash/manifest/report → gpt-6-luna/medium；涉及兼容性结论、preflight 或 lineage 的 audit → gpt-6.2-sol/medium；implementation/schema/fixture/script → gpt-6.2-sol/high；native/godot/assembly/crash/runtime → gpt-6.2-astra/high；review/test/verification → gpt-6.2-sol/medium；hard native diagnosis → gpt-6.2-astra/xhigh（仅 high 无法定位时）。

使用 collaboration.spawn_agent 时必须传 fork_turns="none"、model 和 reasoning_effort。子代理不提交、不推送、不修改其他子代理的文件；主会话负责集成。

每阶段收口运行：
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check

阶段完成标准：范围内行为已实现，或稳定分类为 PASS/PARTIAL/UNSUPPORTED/RUNTIME_FAILURE；没有未解释的 BLOCKED、Unrun 或悬空失败。报告包含 canonical profile、输入摘要、证据路径、复现命令和后续范围（正向陈述，不堆砌免责套话）。

收口顺序：集成子代理结果 → TDD 红绿循环 → 受影响测试 → code-review（Standards + Spec）→ git diff --check → 只暂存本阶段文件 → 一个阶段提交。

保护：不执行 git clean，不覆盖已有 dirty/untracked 工作，不提交游戏/Workshop 二进制，不复制 CVC 实现或规则；最终阶段之前不推送。
```

## 阶段顺序与提交

| 阶段 | 单会话范围 | 主会话 | 提交信息 |
| --- | --- | --- | --- |
| S0A / CV-0 | 工作区和证据 inventory | gpt-6.2-sol/high | `phase(S0A): inventory workspace evidence` |
| S0B / CV-0 | profile/history lineage 冻结 | gpt-6.2-sol/high | `phase(S0B): freeze profile lineage` |
| S1A / CV-1 | source identity 证据优先级 | gpt-6.2-sol/high | `phase(S1A): define source identity` |
| S1B / CV-1 | canonical profile schema/digest | gpt-6.2-sol/high | `phase(S1B): bind canonical profile` |
| S1C / CV-1 | runtime family/data profile 分离 | gpt-6.2-sol/high | `phase(S1C): separate runtime and data profiles` |
| S2A / CV-2 | rule registry | gpt-6.2-sol/high | `phase(S2A): register compatibility rules` |
| S2B / CV-2 | preflight classifier | gpt-6.2-sol/high | `phase(S2B): classify compatibility preflight` |
| S2C / CV-2 | clean-room fixture matrix | gpt-6.2-sol/high | `phase(S2C): cover preflight stop cases` |
| S3A / CV-3 | repaired-copy staging/cache | gpt-6.2-sol/high | `phase(S3A): stage repaired copies` |
| S3B / CV-3 | dependency/variant selection | gpt-6.2-sol/high | `phase(S3B): resolve profile variants` |
| S3C / CV-3 | worker/runner/evidence routing | gpt-6.2-sol/high | `phase(S3C): route profile-bound runs` |
| S4A / CV-4 | P3 static intake | gpt-6.2-sol/high | `phase(S4A): intake P3Makoto` |
| S5A / CV-5 | BaseLib foundation | gpt-6.2-astra/high | `phase(S5A): close BaseLib foundation` |
| S5B / CV-5 | RitsuLib foundation/variant | gpt-6.2-astra/high | `phase(S5B): close RitsuLib foundation` |
| S5C / CV-5 | MinionLib foundation | gpt-6.2-astra/high | `phase(S5C): close MinionLib foundation` |
| S5D / CV-5 | foundation rollup/regression | gpt-6.2-sol/high | `phase(S5D): roll up foundation gate` |
| S6A / CV-4 | P3 native bootstrap | gpt-6.2-astra/high | `phase(S6A): bootstrap P3Makoto` |
| S6B / CV-4 | P3 first battle/reward/cleanup | gpt-6.2-astra/high | `phase(S6B): run P3Makoto slice` |
| S6C / CV-4 | P3 four-path stability/content | gpt-6.2-astra/high | `phase(S6C): stabilize P3Makoto evidence` |
| S7 / CV-6 | one future role-bearing Mod onboarding | gpt-6.2-astra/high | `phase(S7): onboard one role Mod` |
| S8A / CV-7 | patch data diff inventory | gpt-6.2-sol/high | `phase(S8A): inventory patch data differences` |
| S8B / CV-7 | patch data regression | gpt-6.2-sol/high | `phase(S8B): validate patch data profiles` |
| S9A / CV-8 | aggregate acceptance matrix | gpt-6.2-sol/high | `phase(S9A): aggregate compatibility matrix` |
| S9B / CV-8 | next-version onboarding rehearsal | gpt-6.2-sol/high | `phase(S9B): rehearse next-version onboarding` |
| S10 / final | close Issues, remove tracking mirror, review and push | gpt-6.2-sol/high | `phase(S10): close route and publish` |

S4A 先完成 P3 的静态 intake；S5A–S5D 先闭合最小 foundation，之后才运行 S6A–S6C 的 P3 native 路径。S7 只有在新的 snapshot 增加第二个 role-bearing Mod 时启动。每一阶段都可单独完成，失败也必须以稳定分类提交。

## 阶段启动提示词

### S0A / S0B：基线与 lineage

```text
执行 S0A / CV-0：只读盘点 dirty/untracked、profile、snapshot、报告和 .build；派发 audit（gpt-6-luna/medium）、hash（gpt-6-luna/medium）、verification（gpt-6.2-sol/medium）。输出保护/历史/归档/安全删除清单，cleanup dry-run 必须可重现。

执行 S0B / CV-0：冻结当前 0.113.1 profile 与 0.111.0 historical/affected lineage；派发 profile audit（gpt-6-luna/medium）和 contract test（gpt-6.2-sol/medium）。旧证据不得改名为新 profile；profile digest、snapshot、依赖、seed、config、collector 可重建。分别创建 S0A、S0B 提交；S0B 完成后评论并关闭 #43。
```

### S1A–S1C：profile 契约

```text
执行 S1A / CV-1：在 catalog seam 定义 source-version evidence 优先级（manifest、compat-target、assembly），未知 source 稳定 Unsupported；派发 implementation（gpt-6.2-sol/high）、audit（gpt-6-luna/medium）、test（gpt-6.2-sol/medium）。创建 S1A 提交。

执行 S1B / CV-1：在 CanonicalInputProfile/RunEvidence seam 接通 target build、snapshot、依赖闭包、seed、config、collector、adapter 和 digest；派发 schema（gpt-6.2-sol/high）、lineage test（gpt-6.2-sol/medium）。创建 S1B 提交。

执行 S1C / CV-1：把 0.113.x runtime family 与 0.113.0/0.113.1 data profile 分开；派发 data audit（gpt-6-luna/medium）和 profile regression（gpt-6.2-sol/medium）。family 加载通过不得覆盖 patch 数值差异。创建 S1C 提交；评论并关闭 #44。
```

### S2A–S2C：规则与 preflight

```text
执行 S2A / CV-2：建立 source-family → target-family 版本化 rule registry，包含稳定 RuleId、适用条件、风险、input/output digest；派发 schema（gpt-6.2-sol/high）和 assembly pair audit（gpt-6.2-astra/high）。创建 S2A 提交。

执行 S2B / CV-2：实现 Ready/Repaired/Unsupported/RuntimeFailure/Blocked classifier；只有 Ready/Repaired 可继续。派发 implementation（gpt-6.2-sol/high）、runtime audit（gpt-6.2-astra/high）、verification（gpt-6.2-sol/medium）。创建 S2B 提交。

执行 S2C / CV-2：为 harmless API drift、legacy IL、foundation binding、resource/native extension、major gameplay change 建立可重放 fixture；CVC 只作行为参考。派发 fixture（gpt-6.2-sol/medium）、failure review（gpt-6.2-sol/medium）。创建 S2C 提交；评论并关闭 #45。
```

### S3A–S3C：staging 与 routing

```text
执行 S3A / CV-3：实现原始 bytes 只读、repaired copy、source/repaired digest、原子写入和 cache provenance；派发 implementation（gpt-6.2-sol/high）、verification（gpt-6.2-sol/medium）。创建 S3A 提交。

执行 S3B / CV-3：让 catalog/resolver 按显式 profile 选择精确依赖闭包和 variant；没有精确目录时先检查 profile-bound runtime compatibility evidence。实际游戏证据可以选择已记录的 family variant，但必须保留原目录、文件摘要、selection mode 和 evidence ID，不能改名 0.113.0。派发 assembly（gpt-6.2-astra/high）、catalog audit（gpt-6-luna/medium）。创建 S3B 提交。

执行 S3C / CV-3：把 preflight/resolution/profile 接入 worker、native launcher、run manifest 和 collector lineage；派发 native（gpt-6.2-astra/high）、worker implementation（gpt-6.2-sol/high）、verification（gpt-6.2-sol/medium）。创建 S3C 提交；评论并关闭 #46。
```

### S4A：P3Makoto static intake

```text
执行 S4A / CV-4：只做 P3MakotoMod@1.0.5 static intake、source evidence、依赖闭包和内容发现；派发 audit（gpt-6-luna/medium）、preflight implementation（gpt-6.2-sol/high）。静态成功不算玩法通过。创建 S4A 提交。
```

### S5A–S5D：foundation 四段

```text
执行 S5A / CV-5：只验证 BaseLib/CompatibilityHelper 的 registration、initialization、最小动作、cleanup 和 failure；native（gpt-6.2-astra/high）+ evidence（gpt-6.2-sol/medium）；创建提交。

执行 S5B / CV-5：只验证 RitsuLib variant、hook、registration、persistence、cleanup；无精确目录且无实际运行证据时保留 gap/Unsupported，有 profile-bound runtime evidence 时按 ADR-0010 继续并保留原变体 lineage；assembly（gpt-6.2-astra/high）+ verification（gpt-6.2-sol/medium）；创建 S5B 提交。

执行 S5C / CV-5：只验证 MinionLib 的 minion/component/cross-room 生命周期和隔离；native（gpt-6.2-astra/high）+ dependency audit（gpt-6.2-sol/high）；创建提交。

执行 S5D / CV-5：汇总 S5A–S5C、0.111.0 historical、0.113.1 profile、已有 Watcher/Minion/adapter checks，生成 foundation gate 和失败分母；review（gpt-6.2-sol/medium）+ regression（gpt-6.2-sol/medium）；创建提交并评论关闭 #48。
```

### S6A–S6C：P3Makoto native path

```text
执行 S6A / CV-4：在已完成 foundation matrix 后，只做新进程角色选择、初始化和 teardown；派发 native（gpt-6.2-astra/high）、verification（gpt-6.2-sol/medium）。失败必须稳定分类并保留复现输入。创建 S6A 提交。

执行 S6B / CV-4：只做固定 seed 的首战、一个奖励边界、离开战斗和 cleanup；派发 native（gpt-6.2-astra/high）、evidence（gpt-6.2-sol/medium）。真实 Victory/Death 或明确停止，不能用预测终态。创建 S6B 提交。

执行 S6C / CV-4：执行独立 Primary/Repeat/Replay/Failure，汇总 lifecycle matrix、interaction risk、state/RNG/trace 和 lineage；派发 verification（gpt-6.2-sol/medium）、review（gpt-6.2-sol/medium）。创建 S6C 提交并评论关闭 #47。
```

### S7：未来单角色准入模板

```text
执行 S7 / CV-6，仅在新 snapshot 增加第二个 role-bearing Mod 时启动。一个会话只处理一个 MOD：audit（gpt-6-luna/medium）核对身份/依赖/content units，native（gpt-6.2-astra/high）完成选择/首战/关键内容/cleanup，verification（gpt-6.2-sol/medium）完成四路 evidence。可达内容走真实流程，不可达内容才使用真实 probe；阶段必须得到 PASS/PARTIAL/UNSUPPORTED/RUNTIME_FAILURE。创建提交；不要把多个角色放进同一阶段。
```

### S8A–S8B：patch data profiles

```text
执行 S8A / CV-7：盘点 0.113.0/0.113.1 的卡牌、数值、奖励和内容差异；audit（gpt-6-luna/medium）整理来源，implementation（gpt-6.2-sol/high）写 profile/diff schema；创建提交。

执行 S8B / CV-7：对代表性差异运行 patch-level regression，确认 runtime family PASS 不掩盖 data profile failure；verification（gpt-6.2-sol/medium）+ review（gpt-6.2-sol/medium）；创建提交并评论关闭 #50。
```

### S9A–S9B：汇总与下一版本演练

```text
执行 S9A / CV-8：汇总 foundation、P3/角色、data profile、失败分母和 lineage；report（gpt-6-luna/medium）、verification（gpt-6.2-sol/medium）、review（gpt-6.2-sol/medium）并行，同一主会话集成。没有隐藏 Unrun/BLOCKED；创建提交。

执行 S9B / CV-8：用一个不接入真实 Mod 的新 patch fixture 演练新增 profile、rule、capability 和证据保留；audit（gpt-6-luna/medium）+ implementation（gpt-6.2-sol/high）。确认旧证据不重写、入口唯一；创建提交并评论关闭 #51。
```

### S10：最终收口、清理和推送

```text
执行 S10 / final。固定点为本阶段开始前提交；调用 code-review（Standards + Spec），修复全部 findings。派发 audit（gpt-6-luna/medium）检查开放 Issues、tracking mirror 和文档链接，verification（gpt-6.2-sol/medium）运行 Core/native/report/link checks。

主会话先列出仓库全部开放 Issue，关闭 #42、CV 子票据及仍残留的过时/路线 bookkeeping Issue，确认 GitHub 开放 Issue 数为 0；删除 docs/milestones/CROSS_VERSION_ADAPTATION_TICKETS.md 与 .build/issue-drafts-*，移除失效链接，保留路线图、规范、ADR、阶段报告和可复现命令。创建唯一 `phase(S10): close route and publish` 提交，执行 git push -u origin codex/0113x-adaptation；推送后确认工作树干净、远程分支存在、开放 Issue 数为 0。
```

## 执行纪律

- 每阶段恰好一个主会话提交；子代理不得创建额外提交。
- 共享文件和 profile 由主会话串行集成；互不重叠的只读审计可并行。
- 阶段失败也要提交稳定证据和最终分类，不把未解释的失败交给下一会话。
- GitHub Issue 只作为阶段入口和收口 bookkeeping；最终阶段关闭并清理本地票据镜像，兼容性结论仍以 profile 和证据报告为准。
