# v0.111.0 整体性能优化再评估

执行日期：2026-11-14。本文重新审视上一版性能计划：Kaguya 和 Minion 样本只作为压力工作负载，不再作为优化目标。真正的目标是降低所有运行共享的端到端成本，并保持原生状态、RNG、父分支隔离、动作序列和证据完整性。

## 重新定义性能问题

项目的一次运行不是一个 Mod 调用，而是一条流水线：

```text
总成本 = 启动/装载
       + 状态捕获与投影
       + 搜索/策略评估
       + 动作桥接与原生执行
       + 证据序列化与落盘
       + 等待、GC、进程调度
```

因此优化单位应统一为：

- 每进程的启动墙钟、CPU、峰值工作集；
- 每个确认动作的墙钟、CPU、证据字节；
- 每个搜索查询的墙钟、CPU、扩展节点、分配和 GC；
- 每个 immutable root fork 的复制成本、状态大小和父分支校验成本；
- 每 MiB 证据的写入和哈希成本。

Mod 只改变输入规模、模型数量和内容复杂度。如果某个优化只对 Kaguya 有效，却增加 vanilla 或 solver 的成本，它不是整体优化。

## 当前证据应该如何解释

### 共享瓶颈的优先级

| 层 | 已有观测 | 可信度 | 应采取的动作 |
| --- | --- | --- | --- |
| 搜索/策略评估 | 历史整局样本搜索占墙钟约 54%–63%；`SmartPotionGradient`、`PrimaryBeam`、`OpeningPowerRouteMember` 贡献最大 | 高，来自原生整局和成员归因；样本仍少 | 先做成员级 profiling、分配和缓存实验 |
| 状态捕获、fork、投影 | 当前 Kaguya 短样本 identity/state projection 约 0.34 秒；搜索研究还记录了父 fork/RNG 检查 | 中 | 建立无 Mod Core 基准，测每次 fork 的分配和复制深度 |
| 证据与兼容性写入 | Kaguya 21 动作约 7.1 MiB，兼容 JSON 约 2.5 秒；Minion 16 动作约 2.1 MiB、约 0.7 秒 | 高，来自当前 build 的 timing.json | detailed/minimal 分层、批量写入、减少重复序列化 |
| 进程启动与 host 初始化 | 短样本约 1.2–1.6 秒 | 中高 | 独立测 cold start、warm start、模型注册和 Mod 扫描 |
| 长运行内存与 GC | 旧 Ironclad RunVictory 峰值约 1656 MiB、证据约 338 MiB | 高，但属于旧完整样本 | 记录分配速率、GC pause、solver frontier 和证据缓冲峰值 |
| 并行度 | 小型查询曾观察到 DOP2 墙钟改善，但 CPU 上升，不能推导全局默认值 | 中低 | 对同一 root 交错测试 DOP1/2/4，按墙钟和 CPU 双目标选取 |
| Mod 适配 | Kaguya/Minion 路径可运行，但其成本混合了宿主、内容注册和详细证据 | 中 | 作为 stress cell，不单独设性能目标 |

所有现有阶段计时包含重叠范围，不能直接相加。当前 137/137 Core contract checks 通过，说明优化可以在强正确性门槛下进行。

### 当前压力工作负载

当前源码 build 只用于建立工作负载量级，不作为 Mod 特定优化证明：

| 工作负载 | 动作 | 墙钟 | CPU | 峰值工作集 | 证据目录 |
| --- | ---: | ---: | ---: | ---: | ---: |
| vanilla `major-elite`（无 Mod，声明式精英切片） | 53/53 | 13.654 s | 18.469 s | 162.09 MiB | 7.391 MiB |
| Kaguya primary | 21/21 | 7.051 s | 8.578 s | 192.71 MiB | 7.084 MiB |
| Kaguya replay | 21/21 | 7.349 s | 9.016 s | 196.05 MiB | 7.073 MiB |
| Minion primary | 16/16 | 4.210 s | 4.766 s | 177.34 MiB | 2.136 MiB |

原始证据目录：`.build/runs/perf-current-vanilla-major-elite-20261114/`、`.build/runs/perf-current-vanilla-major-natural-20261114/`（边界样本）、`.build/runs/perf-current-kaguya-primary-20261114/`、`.build/runs/perf-current-kaguya-replay-20261114-r2/`、`.build/runs/perf-current-minion-primary-20261114/`。

vanilla `major-elite` 的重叠阶段为 host 1.594 秒、native root 4.913 秒、identity/state projection 1.076 秒、trace 0.587 秒、compatibility JSON 0.509 秒；这组数据比 Mod 样本更适合作为共享宿主成本的起点，但仍是有限切片，不是完整爬塔。

另有 vanilla `major-natural` 运行在 28/28 动作后因 `MerchantRoom` 超出当前有限切片而分类为 Unsupported；它保留为边界证据，不当作完整性能样本。上述完成的 `major-elite`、Kaguya 和 Minion 都说明“启动、原生动作、状态投影、证据写入”是跨工作负载的共享成本，但它们不能回答 vanilla solver 的每节点成本，也不能单独决定整体优化顺序。整体优先级仍由跨职业整局搜索数据决定。

## 整体基准矩阵

下一批性能实验应固定同一 game hash、源码 revision、solver/foreseer hash、CPU 电源策略和证据模式，使用下列六个 cell：

### A. Core 状态基准

不加载游戏、Mod 或 solver，只测 `State` 捕获、immutable fork、动态变量、牌堆/手牌/敌人集合、RNG stream 和 canonical digest。

- 1、10、100、1000 个连续 fork；
- 空状态、真实首战状态、晚期大状态三种规模；
- 记录分配字节、Gen0/1/2、复制深度、digest 时间和父分支校验时间；
- 先取得每 fork 的成本曲线，再讨论结构共享或池化。

### B. 原生宿主基准

无 Mod、无 solver 的固定 vanilla first-battle / act2 slice，分别测 cold process 和同进程多 slice（仅用于实验，不立即改默认生命周期）。

- 启动、模型注册、host 初始化、首个动作、连续动作；
- `minimal` 与 `detailed` 证据模式；
- 以每确认动作和每进程报告，而不是只看整局墙钟。

### C. Solver 搜索基准

用同一 immutable root 集合跑 DOP1/2/4、相同 beam/预算和相同 tie-break。

- 记录 query wall/CPU、expanded nodes、候选数、GC、成员归因和取消原因；
- 主运行顺序交错，重复至少 3–5 次；
- 先比较 `SmartPotionGradient`、`PrimaryBeam`、`OpeningPowerRouteMember`，再做缓存或结构优化；
- 预测终态、动作和 RNG 必须完全一致，不能用“更快但不同策略”冒充优化。

### D. 证据管线基准

同一动作序列分别跑 `off`、`minimal`、`detailed`，对比 trace、兼容 JSON、state snapshot 和 hash-chain。

- 计算每事件序列化、哈希、flush 和文件系统等待；
- 测大缓冲、按 action/battle 批量 flush、append-only block 与最终索引；
- detailed 模式保持审计能力，minimal 只能减少冗余，不得删除最终状态/RNG/digest 门。

### E. 生命周期基准

测量进程冷启动、同进程批量和候选进程池三种模式，但只把通过隔离回归的模式纳入默认候选。

- Harmony patch 是否可撤销；
- Mod static state、事件订阅、MemorySaveStore、RNG、缓存和 loaded assemblies 是否可清空；
- 若不能证明 teardown，默认保留“一次运行一个进程”，只优化启动内部工作。

### F. 压力工作负载

把 Kaguya、Minion、Watcher、Downfall 等作为内容复杂度维度，验证共享优化不会破坏适配器和生命周期。它们的报告字段是回归保护，不是单独的“Mod 性能冠军榜”。

## 整体优化优先级

### P0：测量和归因

先统一 `RunMeasurement` 结构：build/input provenance、wall/CPU、peak RSS、GC、allocation、confirmed actions、queries、expanded nodes、evidence bytes、terminal/state/RNG/trace digest。每个实验记录“改动只改变了哪一层”。

验收门槛：配对中位墙钟至少下降 15%，bootstrap 95% 区间不跨 0；动作、terminal、state/RNG、父分支和 digest 不变；峰值内存和证据体积不增加 10% 以上。

### P1：Core 状态和搜索

这是最有机会影响所有职业、所有 Mod 的层：

- 先找 fork 的浅拷贝/深拷贝边界，优先做不可变结构共享；
- 对候选状态使用稳定结构 key，缓存必须包含所有公开状态、RNG/choice 上下文和预算；
- 用值类型小容器、`ArrayPool` 或预分配减少短命候选，但不能把 pooled 对象泄露到父分支；
- 把成员级时间和分配与 expanded nodes 绑定，避免只看“某成员总耗时”而忽略它生成的工作量；
- 保留取消、NodeLimit、Unsupported 和 DataError 的原始分类，不能通过降级搜索掩盖正确性缺口。

### P1：证据和桥接

`NativeEvidence.Emit` 当前每事件存在多次 JSON 序列化、SHA-256 链和 `AutoFlush`；这属于所有 workload 共用的系统成本，应与 Mod 无关地优化：

- 复用单次 UTF-8 序列化结果；
- 使用大缓冲并按 action/battle block flush；
- 兼容性 JSON 改为增量 block 加最终索引；
- trace hash 在 block 边界或最终 seal 计算，除非审计契约要求逐事件链；
- detailed/minimal 分离，所有性能报告同时给出两者成本。

### P2：生命周期和调度

- 延迟只读模型索引、资产注册和非本轮使用的兼容性扫描；
- 把同一进程内重复初始化的纯只读结果缓存到明确版本化的索引；
- 只有 teardown 证据完整后，才评估进程池、同进程批处理和更高 DOP；
- DOP 选择使用 Pareto 前沿：若墙钟下降但 CPU、内存和热降频明显上升，不把它作为默认值。

### P3：Mod 适配边界

Mod 适配保持 `Unsupported`、严格 DTO 和版本绑定。适配器只应改变内容加载和机制映射，不应复制搜索、状态 fork、证据或生命周期逻辑。这样新版本 Mod 到来时，性能基线仍可复用。

## 局内策略也必须独立于 Mod

“端口化”应成为通用策略状态模型，而不是某个 Mod 的卡牌表：

```text
D = (输出, 防御, 操作, 启动, 成长, 当前遭遇覆盖, 路径/首领覆盖)
```

每个候选牌、遗物、药水、路线或升级都计算 `ΔD`，同时看三个时间视野：

1. **H1 当前战斗**：本回合到未来两回合的致死线、敌方意图和能量/手牌约束；
2. **H2 下一强制威胁**：下一个精英、强制战斗或首领前是否形成最低输出/防御/操作闭环；
3. **H3 本幕终点**：首领机制、恢复点、升级次数、药水槽和金币预算。

排序先过安全门，再比较：

```text
安全门槛
+ λ1·Δ输出 + λ2·Δ防御 + λ3·Δ操作
+ λ4·Δ启动 + λ5·Δ成长 + λ6·Δ遭遇覆盖
- λ7·预计生命成本 - λ8·未启动/死抽风险
```

这与社区对输出、防御、操作端口的讨论一致，也与“从首领倒推路线、主动使用药水、把生命作为预算”的策略建议相符：[端口化与流派化](https://www.vgover.com/zh-tw/news/214564)、[费用上限与过牌设计](https://www.gcores.com/articles/157709)、[卡组设计解析](https://www.bilibili.com/opus/548043346012966493)、[Expert Guide](https://spireforge.app/guides/expert)。

策略评估记录：端口缺口、候选 `ΔD`、启动回合、完整循环回合、预计 HP 成本、路线恢复余量和不确定性。使用留出 seed 评价剩余生命、药水、金币、精英/首领终态和失败原因，而不是只比较胜率。

## 重新评估后的执行顺序

1. **先完成 A/B/D 三个基准**：Core fork、vanilla host、证据模式；它们能最快区分共享成本与 Mod 内容成本。
2. **再做 C 搜索剖析**：按每 query、每 expanded node 和成员归因排序，决定缓存、结构共享或并发方向。
3. **然后做 E 生命周期实验**：没有 teardown 证据就不引入进程池。
4. **最后用 F Mod 压力矩阵回归**：验证系统优化没有破坏适配器、版本绑定和失败分类。
5. **策略方面同步记录端口缺口和 H1/H2/H3 结果**，但暂不把策略权重和性能优化混在同一提交或同一评价指标里。

## 边界

当前证据仍有小样本、计时重叠、详细证据干扰墙钟、旧构建 source guard 拒绝越界对照等限制。旧版 Kaguya/Minion 结果可用于量级判断，不能证明某个 Mod 专属优化已经完成。下一轮应以系统基准矩阵为主，Mod 运行只承担压力回归职责。

## 2026-11-14 T0/T3 执行状态

T0 已落地为 Core 的 `RunMeasurementV1` contract，并在 Core checks 中覆盖 provenance、inclusive/exclusive scope、归一化指标、统计元数据、固定 game build 和 parent-branch correctness 门。Core checks 从 137/137 增加到 142/142。

T3 已完成 NativeEvidence writer 的共享内核切片：单次 payload UTF-8 编码、compact JSONL、64 KiB 缓冲、32 事件或 action/battle 边界 flush。三对交错 `slice-skip` A/B 均通过生产 trace review，所有 terminal/action/state/RNG/parent/trace digest 一致；trace scope 中位改善约 12.5%，整进程墙钟中位改善约 0.24%，未达到默认 15% 优化门槛，因此当前结论是 observation。原始目录和失败控制样本见 [T3 实验报告](T3_NATIVE_EVIDENCE_WRITER_EXPERIMENT_20261114.md)，下一轮从 [启动提示词](NEXT_ROUND_PROMPT_0111.md) 继续。
