# System-wide benchmark contract v1

适用输入：Slay the Spire 2 v0.111.0 / game commit `41cef1ea`。实现类型：`SimulatorLab.Core.RunMeasurementV1`。

每个 measurement 必须包含：

- `provenance`: game version/commit, source revision, build ID and build-manifest SHA-256, canonical input digest, solver/foreseer identity, seed, scenario, observation mode, DOP, and interleaved run order;
- `scopes`: named wall-clock scopes with `inclusive` or `exclusive` kind and an overlap group; overlapping scopes are never summed;
- `metrics`: process CPU, peak working set, allocations, Gen0/1/2 collections, confirmed actions, queries, expanded nodes, candidates, evidence bytes, and typed stop reason;
- `correctness`: action, terminal, state, RNG, trace, and parent digests plus a positive parent-branch-isolation proof;
- `statistics`: pair ID, variant, repetition count, interleaving, paired median reduction, bootstrap 95% interval, peak-memory increase, and evidence-volume increase.

报告层同时输出：

```text
per-process
per-confirmed-action
per-query
per-expanded-node
evidence-bytes
```

默认接受门槛：同构建、同输入、同 root、交错重复至少 3 次；配对中位墙钟下降至少 15%；bootstrap 95% 区间不跨 0；峰值工作集和证据体积不增加 10% 以上；动作序列、terminal、state/RNG、父分支和 trace digest 完全一致。未满足门槛的数字必须标记为 `observation`。

最小 evidence retention 集合仍为 build manifest、canonical input/input binding、process、result、timing、run manifest 和 retention manifest；失败、Unsupported、BudgetExceeded、RuntimeFailure、Blocked 和 Unrun 都保留原始分类。
