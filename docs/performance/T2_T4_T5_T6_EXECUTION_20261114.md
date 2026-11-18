# v0.111.0 性能阶段 T1–T6 执行报告

执行日期：2026-11-14。固定边界：Slay the Spire 2 `v0.111.0`、game commit `41cef1ea`。历史 `.build/runs` 和 `.build/native-build` 未覆盖、删除或重新分类。最终 Core checks：`PASS all 147 contract checks`。

## 阶段状态

| 阶段 | 状态 | 结论 |
|---|---|---|
| T1 | Observation | Core fork 曲线和 parent/sibling/RNG/ordered-array proof 完整；没有 A/B 优化收益声明。 |
| T2 | RuntimeFailure after real evidence | CombatSolver `0.50.1`、Foreseer `0.13.19` 的合法本地 snapshot 已校验；gate 有真实 query，SearchStudy 有 18 个真实 cell，外层仍在 ending-side hook control 以 `DataError` 结束。 |
| T3 | Observation | 三对 writer A/B 的 paired median 约 `-0.24%`，bootstrap 95% 未排除 0。 |
| T4 | BLOCKED | fresh r8 teardown manifest 七项中只有 ALC unload 有直接 post-teardown proof；默认 one-run-per-process。 |
| T5 | Observation / RuntimeFailure | DOP4 合约已扩展到 `1/2/4`，Core checks、r8 build 和真实 DOP4 SearchStudy 均通过；没有满足 optimization benefit gate。 |
| T6 | BLOCKED matrix | vanilla、solver、Kaguya、Minion、Watcher 均有真实 r8 fresh-process evidence；Downfall 在 Godot Logger/BaseLib 初始化处 raw AV，保留为 `EnvironmentBlocked`。 |

`Observation` 表示证据真实且保留，不表示完整 RunVictory 或优化收益。所有 `RuntimeFailure`、`EnvironmentBlocked` 和 `DataError` 均保留原始分类。

## 固定 solver 输入和最终 build

最终统一 build：

- build manifest：`.build/native-build/t2t5-dop4-20261114-r8/build-manifest.json`
- buildId：`9C88C906572118F45E1590FFC3E212F733E7825480413C00F2159B2A9FF066E8`
- game SHA：`0861BFA1DF347538D932F22D580E75420F08082792EB914E53B4882764ACDBE9`
- CombatSolver：`0.50.1`，solver lock SHA `4F7CD6FF8E998C57B753E07E5429ED7E9B23FA21831F83CC0F43E7C71B915BDA`
- Foreseer：`0.13.19`，lock SHA `1106AE45CFC5A9676F5869979BBBD080720335E1105309C17B12CB993138A18C`
- solver snapshot：`.build/pinned-inputs/t2t5-combatsolver-20261114-derived-r2-lock/`
- Foreseer snapshot：`.build/pinned-inputs/t2t5-foreseer-20261114-final/`
- snapshot：`workshop-snapshot-20261106-163352`，content SHA `7d23eddd8a238e248b921a0f12056c2a6a2a264936a5ad56ce9ee65b30148a73`，manifest SHA `09a553d42f860a7ad22fa7d62bd66d4614cc618d06756218e6be068181e8e5d3`

合法 archive SHA 保留在旧的 solver recovery evidence：CombatSolver source `c7e97d0ac3220a9d8e8b58615152175026fe240e3d947aaa350f7fb08275b030`、binary `3dd0feb0a55b2f14650796bf9a5dba2756f8e902df20d6f9f04384339ab1c5db`、raw DLL `832060172AA5EAE8D79546F120A10E4571C324B7C0D6AB2C6ABC2BCAD24323CD`；Foreseer source `3d1a1262d339baf1a525575e4106f38b88f36d7e607c820510b439738f21ea8d`、binary `9ecb6049366de973c777f2bd80d12c337e32edd2d6ee6866afa74fbc037022a3`。

每个新 native run 均保留 `build-manifest.json`、`canonical-input.json`、`process.json`、`result.json`、`timing.json`、`run-manifest.json`、`retention-manifest.json`；Watcher 另外保留 `input-binding.json` 和 `canonical-input.json`，Downfall raw crash 也补齐了 result/timing/input-binding manifest。

## T1

证据：`.build/native-build/t1-core-fork-20261114-final/`、`.build/runs/t1-core-fork-20261114-final/`。12 个 empty/first-battle/late-large × 1/10/100/1000 observation 行的 parent、sibling、RNG isolation、ordered-array proof 全部为 true。最高 late-large/1000 行：wall `2410.5029 ms`、CPU `2406.25 ms`、allocation `2,890,296,088 bytes`、Gen0 `153`；query 和 expanded nodes 为 `0`，这是 fork benchmark。

T1 的 build/input/process/result/timing/run/retention 路径：

- `.build/native-build/t1-core-fork-20261114-final/build-manifest.json`
- `.build/runs/t1-core-fork-20261114-final/canonical-input.json`
- `.build/runs/t1-core-fork-20261114-final/input-binding.json`
- `.build/runs/t1-core-fork-20261114-final/process.json`
- `.build/runs/t1-core-fork-20261114-final/result.json`
- `.build/runs/t1-core-fork-20261114-final/timing.json`
- `.build/runs/t1-core-fork-20261114-final/run-manifest.json`
- `.build/runs/t1-core-fork-20261114-final/retention-manifest.json`

## T2/T5 solver telemetry

主 gate：`.build/runs/t6-matrix-final-20261114-solver-r8/`。它在同一 r8 build、seed、canonical snapshot 下产生两个真实 DOP1 query：

| query | DOP | wall ms | CPU ms | allocation bytes | expanded | candidates | cancellation | action/state/RNG/parent digest |
|---:|---:|---:|---:|---:|---:|---:|---|---|
| 1 | 1 | 4336.5806 | 1734.375 | 16,781,720 | 76 | 11 | completed | `57B6304D…`, `1D32CE85…`, `30F9A11F…`, `30F9A11F…` |
| 2 | 1 | 399.1971 | 312.5 | 10,468,704 | 77 | 10 | completed | `586E0E47…`, `5F1FF161…`, `70BCEE94…`, `70BCEE94…` |

完整 digest 在 `solver-query-1.json`、`solver-query-2.json`；两 query 的 `parentBranchUnchanged=true`。solver cell process wall `22.6396947 s`、CPU `11593.75 ms`、peak `184,922,112 bytes`、confirmed `4`、trace digest `8dc06568a0da6ac029e2b6f7cbae3ecd1f889beb61c4ee1e43cf8f0ecc04e2b1`。

SearchStudy：`.build/runs/t2-t5-solver-study-20261114-dop4-r3/`，输入 route/choices/reward/plan 来自 `.build/runs/t2-t5-solver-study-20261114-final-r3-input/`。`search-study-1.json` 有 `18` 个真实 cell：`LabBounded/UpstreamLow × DOP1/DOP2/DOP4 × repeat 1..3`，中间轮次反向交错。每个 cell 有 wall/CPU/allocation/GC、expanded nodes、candidates、cancellation、member work attribution、action/state/RNG/parent digest、`sourceUnchanged=true`、`parentBranchUnchanged=true`；`traceDigest=null` 是因为外层 trace 在 cell 记录时尚未封存，未用合成 hash 代替。

paired observation（来自 `solver-study-summary.json`，百分比为相对 DOP1 wall 改善）：

| profile | candidate | paired median wall | bootstrap 95% interval | paired median CPU | allocation change |
|---|---|---:|---:|---:|---:|
| LabBounded | DOP2 | `15.28%` | `[0.82%, 81.47%]` | `0.00%` | `+0.68%` |
| LabBounded | DOP4 | `51.19%` | `[35.81%, 85.55%]` | `29.41%` | `+0.84%` |
| UpstreamLow | DOP2 | `22.61%` | `[8.15%, 28.80%]` | `-3.45%` | `+0.09%` |
| UpstreamLow | DOP4 | `42.88%` | `[-29.69%, 43.27%]` | `-6.90%` | `+0.20%` |

18 次 cancellation reason 全部为 `completed`。当前 study file `232,699 bytes`，旧两轮 study file `191,823 bytes`，证据字节变化约 `+21.3%`。SearchStudy 外层随后在 `NativeSolverHookControls` ending-side 以 `DataError`、raw exit `1` 结束；study 文件自身的 18 条记录仍保留。由于 trace digest 未封存、terminal/action/state/RNG/parent 全等 proof 未完成、evidence 增长超过 `+10%`，不能写 optimization benefit。

DOP4 合约环境 gap：原 `1..2` 限制已修改为显式 `1/2/4`，并通过 Core checks、r8 build 和真实 DOP4 study。DOP4 full character pilot 仍需要独立 full-run plan、同一 root/预算/tie-break 和完整 terminal equality proof；在此之前只能写 observation。

T2/T5 的 build/input/process/result/timing/run/retention 路径：

- `.build/native-build/t2t5-dop4-20261114-r8/build-manifest.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/canonical-input.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/process.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/result.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/timing.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/run-manifest.json`
- `.build/runs/t6-matrix-final-20261114-solver-r8/retention-manifest.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/canonical-input.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/process.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/result.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/timing.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/run-manifest.json`
- `.build/runs/t2-t5-solver-study-20261114-dop4-r3/retention-manifest.json`

## T3

保留既有独立 A/B evidence：`.build/runs/perf-t3-slice-skip-20261114-baseline/`、`pair2-base/`、`pair2-opt/`、`pair3-base/`、`pair3-opt/`、`final/`，对应 builds `.build/native-build/perf-t3-baseline-20261114/`、`perf-t3-20261114-b/`、`perf-t3-20261114-c/`。三对 wall 分别为 `4.156→4.146 s`、`3.518→3.912 s`、`3.655→3.556 s`，paired median 约 `-0.24%`；bootstrap 95% 未排除 0，memory/evidence 均未超过 `+10%`，terminal/action/state/RNG/parent/trace/lifecycle/route/choice digest 相等，因此只作 observation。

## T4 teardown

fresh r8 evidence：`.build/runs/t4-teardown-foundation-20261114-r8/teardown-evidence.json`，对应 build/input/process/result/timing/run/retention 均在同一目录。严格七项：

| 字段 | 状态 | 直接证据 |
|---|---|---|
| harmonyUnpatch | false | `residualModPatchOwners=[]` 只是过滤子集；没有全局 post-unpatch inventory，且 pre-cleanup 仍有 host owner |
| modStaticStateReset | false | `staticClearFailures` 有 6 个 Acheron static fields |
| eventSubscriptionsRemoved | false | 没有完整 post-teardown event subscription inventory |
| memorySaveStoreReset | false | 没有 MemorySaveStore reset/inventory |
| rngReset | false | 没有 post-teardown RNG inventory |
| cacheReset | false | 没有 post-teardown cache inventory |
| assemblyLoadContextUnloaded | true | `runtimeAlcTeardown=true`、`alcAlive=false`、`assemblyAlive=false`、`fixtureAlcNull=true`、`loadedCount=0` |

七项没有全部 true，因此不启用同进程 batch、process pool、提高默认 DOP 或 reusable teardown；默认生命周期继续 one-run-per-process。foundation fixture 的 ALC 子集 proof 不推广为全部 mod loop 可卸载。

## T6 r8 matrix

聚合证据：`.build/runs/t6-matrix-final-20261114-r8/`；root `matrix.json`、build/input/process/result/timing/run/retention manifest 均存在。六格统一 buildId `9C88C906…`、seed `LAB_V0111_T6_FINAL_20261114`、game/snapshot binding；Mod closure 是 regression dimension，所以严格 `sameInputBinding=false`，不作 Mod-specific optimization claim。

| workload | status | terminal/stop | raw exit | process wall s | confirmed | CPU ms | peak bytes | evidence bytes | query / expanded | process ms/action | process ms/query | process ms/expanded |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| vanilla | Observation | Death / Completed | 0 | 29.217977 | 49 | 19687.5 | 193454080 | 7446504 | 0 / 0 | 596.29 | — | — |
| solver | Observation | Ongoing / SliceBoundary | 0 | 22.639695 | 4 | 11593.75 | 184922112 | 746965 | 2 / 153 | 5659.92 | 11319.85 | 147.97 |
| Kaguya | Observation | Ongoing / SliceBoundary | 0 | 17.313096 | 5 | 9125 | 151719936 | 1082114 | 0 / 0 | 3462.62 | — | — |
| Minion | Observation | Ongoing / SliceBoundary | 0 | 17.266504 | 3 | 9312.5 | 161247232 | 757394 | 0 / 0 | 5755.50 | — | — |
| Watcher | Observation | Ongoing / SliceBoundary; GameProbe battle-complete | 0 | 12.125118 | 10 | unavailable for external Godot | unavailable | 440365 | 0 / 0 | 1212.51 | — | — |
| Downfall | EnvironmentBlocked | no terminal / ProcessCrashed | -1073741819 | 6.567010 | 0 | unavailable | unavailable | 267823 | 0 / 0 | — | — | — |

T6 terminal/action/state/RNG/parent/trace digest evidence：

| cell | terminal | action digest | state digest | RNG digest | parent digest / proof | trace digest |
|---|---|---|---|---|---|---|
| vanilla | Death/Completed | not emitted | `052e53b0…` | `2d6d48fd…` | not emitted | `8f727f75…` |
| solver | Ongoing/SliceBoundary | per-query in `solver-query-1/2.json` | `5f1ff161…` | `5403047d…` | per-query `parentBranchUnchanged=true`; run-level parent not emitted | `8dc06568…` |
| Kaguya | Ongoing/SliceBoundary | not emitted | `3c84194a…` | `a0a34200…` | not emitted | `24eb1bf1…` |
| Minion | Ongoing/SliceBoundary | not emitted | `543c16af…` | `f2e32e36…` | not emitted | `76b3de61…` |
| Watcher | battle-complete | GameProbe primary/replay `f45ba8eb…` | same GameProbe digest | not emitted | not emitted | same GameProbe digest |
| Downfall | no result | not emitted | not emitted | not emitted | not emitted | not emitted; incomplete trace |

完整 hash 均在各目录的 `run-manifest.json`、solver query 或 `watcher-runtime-probe.json`；表中省略号只是报告缩写，不是证据替代。

Downfall 证据：`.build/runs/t6-matrix-final-20261114-downfall-r8/stderr.log` 保留 `0xC0000005` 栈：`Godot.Logger..cctor → BaseLib.Patches.Utils.LogListener..ctor → BaseLib.BaseLibMain.Initialize`。静态闭包仍是 Downfall `0.1.24`、BaseLib `3.4.7`、Automaton 及八个角色程序集；这证明包可审计，不证明 headless runtime compatibility。Watcher 的真实 probe 位于 `.build/runs/t6-matrix-final-20261114-watcher-r8/watcher-runtime-probe.json`，事件包含 character-discovered、character-selected、initial-state、battle-victory、reward-boundary、leave-combat、cleanup、replay，primary/replay digest 相同。

## 验证和解除条件

最终验证目录：`.build/runs/t1-t6-validation-final-20261114-r2/`。其中保留 manifest completeness、JSON parse、Core checks 输出、build/input validation、`git-diff-check.txt` 及自身 build/input/process/result/timing/run/retention manifests。验证命令：

```text
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

解除条件：

1. T2/T5 optimization benefit：同一 canonical input/root、至少三次交错 DOP1/DOP2（或 DOP4）、per-query/member telemetry、terminal/action/state/RNG/parent/trace digest 完整一致、parent-branch proof、paired median ≥15%、bootstrap 95% 排除 0、memory/evidence ≤+10%。
2. DOP4 full pilot：在现有 `1/2/4` 合约上提供绑定同一 root、预算和 tie-break 的 full-run plan，并通过真实 terminal equality proof；现有 DOP4 study 只能作为 observation。
3. T4：fresh process 的七项 post-teardown inventory 全部 true；在此之前保持 one-run-per-process。
4. Downfall：实现可审计的 headless Godot Logger/OS seam，使 BaseLib/Downfall/Automaton 在同一 r8 风格 build 中真实初始化；重跑同 seed/snapshot/build 的 Downfall cell，保留 raw stderr/exit。

当前没有伪造 solver DLL、query、member attribution、expanded nodes、DOP、digest 或统计结果；没有改写任何历史 evidence。
