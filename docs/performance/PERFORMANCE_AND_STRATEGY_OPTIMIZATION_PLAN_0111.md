# v0.111.0 性能与局内策略优化计划

执行日期：2026-11-14。目标是在 Mod 等待适配期间，冻结 v0.111.0 的可复现实验边界，先降低模拟器自身成本，再把局内策略从“流派标签”推进到可测量的端口决策。

> 2026-11-14 复评说明：本文保留 Kaguya/Minion 的原始测量与策略草案；整体性能优先级以[系统级再评估](PERFORMANCE_REASSESSMENT_SYSTEM_WIDE_0111.md)为准。Mod 样本是压力工作负载，不是优化目标。

## 结论先行

- 当前版本的主要成本在搜索，不在单次原生动作。历史整局样本中搜索墙钟约占 54%–63%；`SmartPotionGradient`、`PrimaryBeam`、`OpeningPowerRouteMember` 是最值得先做归因和缓存实验的成员。
- 详细证据写入也是可见成本。当前 Kaguya 21 动作样本约 7.1 MiB，`compatibility-json-write` 约 2.5 秒；Minion 16 动作样本约 2.1 MiB，约 0.7 秒。各计时范围重叠，不能相加为排他成本。
- 当前源码构建已完成同一路线的 Kaguya 主运行/回放和 Minion 主运行：Kaguya 墙钟 7.051/7.349 秒，Minion 4.210 秒，均为 0.111.0 原生真实 Mod 生命周期路径，21/21 或 16/16 动作确认，Death/Completed。
- 相对仓库保留的 11 月 13 日 Kaguya 构建，当前两次 Kaguya 墙钟中位数约低 11%，CPU 中位数约低 14%；这只是同机观测，不能直接归因于某个提交。当前源码在两次构建之间包含 Minion/整局生命周期改动，正式优化结论仍要用同一构建、交错顺序和重复样本确认。
- 当前 137/137 Core contract checks 通过。全局玩家可见整局策略仍未认证：现有 `VisibleCombatPolicy` 只覆盖窄战斗边界，地图、奖励、事件和商店仍不能当作公平可见策略输入。

## 测量基线

### 构建和输入绑定

当前测量绑定：

- 游戏：v0.111.0，游戏 commit `41cef1ea`。
- 当前源码：`805b3c858adb2fe8fa13118e1d95424b86f13322`。
- 当前 build：`27293F808AA30CD2BA4B27A6AF5944C2F65FE798ADB32DEC3A69375DBFC04478`。
- 固定 Mod 快照：`workshop-snapshot-20261106-163352`，Kaguya 3.2.4 / BaseLib 3.4.7，Minion/Shadowverse 适配链沿用仓库登记。
- 运行模式：`detailed`，同一主机、同一固定快照、同一道路线；没有把缺少 `SIMULATORLAB_KAGUYA_SNAPSHOT_ROOT` 的首次失败运行纳入性能样本。

当前构建的原始运行证据：

- `.build/runs/perf-current-kaguya-primary-20261114/`
- `.build/runs/perf-current-kaguya-replay-20261114-r2/`
- `.build/runs/perf-current-minion-primary-20261114/`

### 当前原生样本

| 样本 | 终态 | 动作 | 墙钟 | 进程 CPU | 峰值工作集 | 证据目录大小 | 主要阶段（重叠） |
| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |
| Kaguya primary | Death / Completed | 21/21 | 7.051 s | 8.578 s | 192.71 MiB | 7.084 MiB | root 3.231 s；兼容 JSON 2.522 s；host 1.430 s；trace 0.164 s |
| Kaguya replay | Death / Completed | 21/21 | 7.349 s | 9.016 s | 196.05 MiB | 7.073 MiB | root 3.275 s；兼容 JSON 2.574 s；host 1.580 s；trace 0.163 s |
| Minion primary | Death / Completed | 16/16 | 4.210 s | 4.766 s | 177.34 MiB | 2.136 MiB | root 1.399 s；兼容 JSON 0.702 s；host 1.168 s；trace 0.105 s |

历史 Kaguya r9 同类样本为 8.223/8.010 秒、CPU 10.047/10.312 秒、峰值 196.49/195.69 MiB；历史 Minion 三次样本墙钟为 4.954/4.929/4.886 秒。历史样本用于量级和回归参考，不冒称为严格 A/B：旧构建的 source binding 已被运行器正确拒绝，不能绕过哈希保护直接复用。

历史整局成本仍然是优先级判断的依据：旧 Ironclad RunVictory 为 152.22 秒墙钟、95.87 秒搜索；旧 Ironclad Death 为 66.20/40.07 秒；新 Silent Death 为 74.50/39.91 秒。搜索占比落在约 54%–63%。DEV01 还有 338.2 MiB 原始证据和 1656 MiB 峰值工作集，说明长整局的存储与 GC 压力也必须单独控制。

## 性能优化顺序

### P0：先把测量变成可比较的实验

1. 每次性能样本都保留 build manifest、游戏哈希、Mod 快照哈希、CPU/OS、DOP、观察模式、seed、路线哈希和 terminal digest。
2. 同一个 root 至少做 3–5 次不可变重放，主运行/回放、DOP1/DOP2/DOP4 交错执行，避免“先跑的暖机”和机器瞬时负载伪装成优化。
3. 同时记录 inclusive 和 exclusive scope。现在 `native-root-execution`、`compatibility-json-write`、`native-await-and-pump`、`identity-and-state-projection` 是嵌套/重叠范围，不能把它们直接加总。
4. 保留 `detailed` 正确性模式，再增加一个明确命名的 `minimal/profile` 模式；任何策略或兼容性验收都只能用 detailed 模式。

建议的门槛是：配对中位墙钟至少下降 15%，bootstrap 95% 区间不跨 0；动作序列、terminal、RNG/state/trace digest 完全一致；峰值内存和证据体积不得上升 10% 以上。未达到门槛的改动只记为实验结果，不合并为默认策略。

### P1：先削减证据写入和兼容性 JSON

`NativeEvidence.Emit` 当前每个事件会做对象转 `JsonElement`、再次序列化、SHA-256 链、整行序列化，并使用 `StreamWriter.AutoFlush=true`。这是详细模式下最直接、最可疑的热路径。

建议按以下顺序做 A/B：

- 把 writer 改为大缓冲，按 action/room/battle 批量 flush；保留最终 seal，不要求每一行都触发系统写入。
- 避免同一 payload 的两次 JSON 序列化；为 trace header、事件 payload、hash input 分离轻量 DTO 或一次生成 UTF-8 buffer。
- 兼容性 JSON 从“每个边界重复重写完整快照”改为 append-only NDJSON/块文件，运行结束再生成一个索引 JSON；如果必须保留逐步可恢复，按 battle 或 action block 写入，而不是每次生成全量文件。
- 增加 `minimal` 只写状态摘要、动作、terminal、digest 的模式，明确输出大小上限；不要在 minimal 模式中省略会影响正确性核验的最终摘要。

第一验收目标：Kaguya 样本把 `compatibility-json-write` 和 trace 写入合计降低 30%，证据目录不超过 detailed 基线，digest 与动作完全不变。

### P1：搜索热路径和分配

不要先调评分权重。先在 `NativeSearchStudy` 的现有成员归因上做结构化实验：

- 为 `SmartPotionGradient`、`PrimaryBeam`、`OpeningPowerRouteMember` 记录调用次数、平均/分位耗时、GC 次数、分配增量和输入 state key。
- 先做候选去重键、只读结构共享和 memoization；缓存键必须包含所有影响未来结果的公开状态、RNG/choice 上下文和预算，不能用旧 continuation 标签代替当前 root。
- 用 `ArrayPool`/值类型小容器降低短命候选对象，但每项优化都要经过父 fork、RNG、完整动作和 trace digest 回归。
- DOP1/DOP2/DOP4 只在同一批 root 上交错测量。历史小样本显示 DOP2 曾有 1.26–1.68 的墙钟比，但 CPU 更高，不能据此全局升档；先用 CPU/墙钟双目标选择默认 DOP。
- Smart Potion 缓存优先覆盖“同 root、同敌情、同预算”的纯评估；如果 cache hit 会改变候选排序或随机 tie-break，宁可不缓存。

### P2：启动成本和进程边界

当前短样本中 host initialization 约 1.2–1.6 秒，不能忽略。安全顺序是：延迟不需要的模型/资产注册、避免重复扫描完整 Mod inventory、将纯只读模型表编译成一次性索引。进程池或同进程批量运行只有在证明 Mod static state、Harmony patch、RNG、MemorySaveStore 和事件订阅可完整 teardown 后才考虑；否则启动成本换来的吞吐会掩盖跨运行污染。

## 局内策略：把端口化理论变成状态决策

社区常把卡牌价值拆成输出、防御、操作三个端口，并指出“流派”是这些基本端口在特定环境下的特殊组合，而不是先验身份。相关讨论见 [端口化与流派化](https://www.vgover.com/zh-tw/news/214564)、[费用上限与过牌设计](https://www.gcores.com/articles/157709)、[卡组设计解析](https://www.bilibili.com/opus/548043346012966493) 和 [铁甲战士进阶攻略](https://steamcommunity.com/sharedfiles/filedetails/?id=2896289799&l=turkish)。把它用于模拟器时，建议把端口扩成下面的状态缺口向量：

```text
D = (输出, 防御, 操作, 启动, 成长, 对当前遭遇覆盖, 对路径/首领覆盖)
```

每个分量不是抽象评分，而是相对于未来威胁的缺口：

- **输出**：在敌人下次关键行动前，能否达到击杀或压制阈值；先区分单体、群体、脆弱/易伤和多段攻击。
- **防御**：敌方下一击、连续攻击、持续伤害和不可阻挡伤害的最低安全线；把生命视为可消费的战斗资源，但把预计后续战斗的恢复与精英路线一起计入。
- **操作**：抽牌、弃牌、费用、检索、牌堆循环、保留和手牌质量；“能打出强牌”不等于“能及时抽到并支付费用”。
- **启动**：从拿到一张牌到它真正改变战斗的回合数；启动慢的成长牌必须有当前战斗的安全窗口。
- **成长**：短战斗是否已经足够，长战斗和首领是否会在成长曲线后段反超；不要为了抽象的成长牺牲当前致死回合。
- **遭遇/路径覆盖**：当前牌组对下一个精英、首领、群怪、单体高压和特殊机制的最小覆盖；未知 Mod 机制只能标记为未知，不能假装已有覆盖。

### 三个时间视野

每次奖励、商店、路线和战斗决策都同时看：

1. **H1 当前战斗**：本回合和未来两回合的致死/存活数学；能结束战斗时，优先消除真实致死线。
2. **H2 下一个强制威胁**：下一精英、强力事件或首领入口前，牌组是否完成最低输出、防御和操作闭环。
3. **H3 本幕终点**：首领机制、路线恢复、升级次数、药水槽和金币的联合预算。

奖励评估至少记录三项可解释数字：平均输出、平均防御、完整牌堆循环所需回合，再加启动回合数和对 H2/H3 的缺口变化。这与社区建议在每幕复盘“平均输出、平均防御、循环回合”相符；也符合攻略中从首领倒推路线、把药水和生命当作主动资源的做法（[Expert Guide](https://spireforge.app/guides/expert)、[Strategy Guide](https://www.slaythespire.gg/guides/strategy)）。

### 可执行的选择规则

对每个候选牌、遗物、药水或路线，先做硬约束，再做软排序：

1. 先判断是否存在不可接受的 H1 致死线；有则只保留能解除致死线的候选。
2. 在可存活候选中，估计 `ΔD`（端口缺口减少）、启动回合、未来抽牌占用、预计生命成本和不确定性。
3. 以“每一点预期致死风险下降的机会成本”排序，而不是以“是否属于某流派”排序。
4. 如果候选只在未来抽到另一张尚未出现的牌后才有效，则把它记为未启动组合；没有当前闭环时，优先过渡牌、操作牌或直接跳过。
5. 药水在 H1 能避免伤害、确保精英/首领击杀或跳过成长窗口时主动使用；不要把“留到以后”当作默认最优。

可以把软排序写成可审计的形式：

```text
score = 安全门槛
      + λ1·Δ输出 + λ2·Δ防御 + λ3·Δ操作
      + λ4·Δ启动 + λ5·Δ成长 + λ6·Δ遭遇覆盖
      - λ7·预计生命成本 - λ8·未启动/死抽风险
```

权重不应一次性拍定。先记录每个候选的分量和最终选择，再用留出 seed 检查哪些分量真正解释了后续生命损失、药水消耗、精英通过率和首领终态。

### 路线、生命和牌组节奏

- 路线从本幕首领倒推，保留至少一个恢复/升级机会和一个可转向分支；不要为了多一次精英而让 H2 生命预算变成负数。
- 生命不是“越高越好”的静态分数，而是允许换取升级、精英奖励和路线信息的预算；每次换血都要记下到下一休息点的预计伤害账本。
- 早期优先解决本幕最急的输出门槛，随后补防御和操作；在没有当前闭环时，不为“未来流派”连续拿多张启动慢的牌。
- 牌组循环、弃牌/消耗和检索应被当作输出与防御的乘数。不能只记录单张卡的面板值，应记录它让关键牌提前几回合出现。
- 反复遇到群怪、单体高压、持续成长或特殊抗性时，更新“遭遇覆盖”缺口；一次好看的单战斗结果不能替代路径级覆盖。

## Mod 与可见性边界

在新版本 Mod 尚未适配期间，策略层必须把未知内容当作未知：

- Oracle/full-information 运行和 player-visible 运行分开登记，不能用隐藏 RNG、完整地图、未来奖励或内部 root 证明“玩家策略有效”。
- DTO 只暴露玩家在当前时点可见的手牌、敌方意图、费用、生命、公开遗物/药水、已走路径和公开奖励；未知字段严格拒绝。
- 新 Mod 机制没有适配器和契约时，返回 `Unsupported`，不要猜测默认语义；这比把错误策略纳入性能/胜率数据更安全。
- 每个策略决定记录 `D`、候选 `ΔD`、预计 HP 成本、启动回合、循环回合和路线恢复余量。报告终态、剩余生命、药水、金币、精英/首领通过和失败原因，不只报胜率。

## 研究依据与限制

端口、操作和流派的关系来自上面的中文社区讨论；生命/防御、路径倒推、药水主动使用和遭遇阈值可参考 [Claude Slays the Spire changelog](https://claudeslaythespire.org/changelog.html)、[SpireForge Expert Guide](https://spireforge.app/guides/expert) 与 [Slay the Spire Strategy Guide](https://www.slaythespire.gg/guides/strategy)。关于奖励选择是面向未来、受不确定性和可见可能空间影响的决策，可参考 [Perceived Possibility Space or Visible Options](https://uu.diva-portal.org/smash/get/diva2%3A2078257/FULLTEXT01.pdf)。这些资料用于形成决策变量，不是当前项目的胜率证据。

当前证据的边界仍然是：样本量小、多个阶段计时重叠、详细证据会影响墙钟、历史构建不允许越过 source hash guard 直接对照、Mod 全整局玩家可见接口未完成。因此下一步应先完成 P0/P1 的同构建实验，再讨论默认 DOP、搜索预算或策略权重调整。
