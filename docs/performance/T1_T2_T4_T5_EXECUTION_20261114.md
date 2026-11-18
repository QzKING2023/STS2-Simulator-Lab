# T1/T2/T4/T5 execution report

执行日期：2026-11-14。固定输入为 v0.111.0 / `41cef1ea`；本轮所有新输出只写入新的 `.build/runs` 与 `.build/native-build` 目录。Core checks 在本轮修改后为 `PASS all 146 contract checks`。

## T1 Core fork 曲线

新的 Core benchmark build 为 `.build/native-build/t1-core-fork-20261114/`，运行证据为 `.build/runs/t1-core-fork-20261114/`。fixture 使用 `CombatRootV1.Fork()`、`StateDigest` 和 `CombatSnapshots`，覆盖 empty、first-battle、late-large，fork 数为 1/10/100/1000。每个 child 都改变 history 与 RNG draw count；另建 sibling 检查，随后验证 parent digest。

| state | 1 fork ms | 10 forks ms/fork | 100 forks ms/fork | 1000 forks ms/fork |
| --- | ---: | ---: | ---: | ---: |
| empty | 13.632 | 0.593 | 0.573 | 0.652 |
| first-battle | 3.406 | 1.604 | 1.103 | 0.961 |
| late-large | 3.060 | 2.744 | 3.291 | 2.650 |

整次 benchmark 墙钟为 4941.5 ms，进程 CPU 为 5328.1 ms，峰值工作集为 65.9 MiB。`allParentUnchanged=true`、`allSiblingUnchanged=true`、`orderedArraysPreserved=true`、`rngIsolation=true`；每行均保留 action/state/RNG/parent/trace digest 字段。这里没有 A/B 优化变体，故只报告 **observation**，没有 paired median、bootstrap 95% 或 optimization benefit。

每 fork 的 `per-confirmed-action`、`per-query`、`per-expanded-node` 和 `evidence-bytes` 在 Core-only workload 中按契约记为 0；它们不能被解释成 solver 或 native action 成本。

## T2/T5 query/member telemetry 与 DOP

统一契约已加入 `SimulatorLab.Core.SearchTelemetryContract`，schema 为 `search-query-telemetry/v1`。每个 query 需要 root/DOP、wall/CPU/allocation/GC、expanded nodes、candidate count、member attributions、cancellation reason、stop reason，以及 action/state/RNG/parent/trace digest 和 parent proof。取消原因分类包含 `completed`、`time-budget`、`node-budget`、`external-cancellation`、`process-watchdog`、`unsupported`、`data-error`、`environment-blocked`、`no-candidate` 和 `runtime-failure`。Core checks 覆盖未知分类、重复 member 和缺失 parent proof。

新的 NativeSolverGate 已把该 telemetry shape 绑定到 query evidence；本轮没有生成 fresh solver query，因为新的 native build 的 `solverVersion=none` 且没有可执行 solver plan。阻塞证据保存在 `.build/runs/t2-t5-solver-blocked-20261114/`，状态为 `BLOCKED / EnvironmentBlocked`。

telemetry 字段补全后的 compile-only native build 为 `.build/native-build/t2t4t5-native-20261114-r4/`；该 build 只用于验证 source/build manifest 一致性，没有被冒充成 solver 运行结果。

宿主 `Environment.ProcessorCount=24`，但 `NativeSolverCoordinator.Configure` 明确限制 `SearchParallelism` 为 1..2，故 DOP4 是环境/契约缺口；本轮不伪造 DOP4 结果。历史 DOP1/DOP2 SearchStudy 只有 observation：LabBounded 中位约 124 ms/105 ms、CPU 总和约 4.55 s/3.61 s；Low 中位约 359 ms/292 ms、CPU 总和约 9.61 s/11.22 s，40/40 action/prediction/expanded-node 与 parent/RNG 检查一致。这些不是当前同构建 A/B 优化证明。

## T4 teardown 与生命周期

新的审计证据在 `.build/runs/t4-teardown-audit-20261114/`。`NativeHost.Ensure()` 证明 TestMode、Steam、save backend、UI/network 与 patch inventory 的运行时隔离；它不证明可复用 teardown。当前实现没有完成 Harmony 全量 unpatch、Mod static reset、事件订阅 sweep、MemorySaveStore reset、RNG/cache reset 或 AssemblyLoadContext unload。既有 Kaguya probe 还记录 `cleanup=false`、`teardown=false`。

因此同进程批处理和进程池仍是 `BLOCKED`，默认生命周期保持 one-run-per-process。没有在 teardown 证明前把启动成本换成 pooling，也没有把这类结果写成 optimization benefit。

## T4/T5 fresh native slice

同一新 native build `.build/native-build/t2t4t5-native-20261114/` 下，fresh-process `slice-skip` 运行位于：

- `.build/runs/t4t5-slice-20261114-b/`
- `.build/runs/t4t5-slice-20261114-c/`

| run | wall s | CPU s | peak MiB | evidence MiB | actions | per-action ms |
|---|---:|---:|---:|---:|---:|---:|
| b | 3.694 | 4.531 | 154.44 | 2.73 | 27 | 136.80 |
| c | 4.718 | 5.297 | 155.69 | 2.73 | 27 | 174.76 |

两次均为 detailed、同 seed、27/27 confirmed actions、`SliceBoundary/Ongoing`，trace bytes 为 969,498，trace chain 为 `5F214FC6D7D82AD1D352AA282AFB863B641A7B569B860A3D6F1CD5BE4E87EAF6`，`NativeHost` isolation evidence 为 TestMode=true、Steam=false、MemorySaveStore、UI=false、NetSingleplayerGameService。它们是生命周期/证据完整性观察，不是完整 RunVictory/Death，也不是 solver per-query 结果。

这两个 fresh process 的 canonical input、terminal、route/choice、state、RNG、trace chain/digest 均相等；因此它们满足同输入正确性比对，但没有 A/B variant，也不构成优化收益。

## 归一化与门槛

本轮保留 build、input/canonical binding、process、result、timing、run manifest 与 retention manifest。T1 是曲线 observation；T2/T5 因 solver build 缺失与 DOP4 contract cap 为 blocked；T4 因 teardown 未证明为 blocked。没有任何一项满足“paired median -15%、bootstrap 95% 不跨 0、memory/evidence ≤ +10%”的完整优化门槛，因此本报告不写 optimization benefit。
