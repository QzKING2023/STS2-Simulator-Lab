# 下一轮 v0.111.0 性能启动提示词

以当前工作树和 `docs/performance/SYSTEM_WIDE_PERFORMANCE_SPEC_0111.md` 为输入，继续执行 T1/T2/T4/T5，保持 v0.111.0 / `41cef1ea`、同构建同输入、交错配对和 append-only evidence 规则。

1. 先读取 `AGENTS.md`、`GLOSSARY.md`、`docs/adr/`、系统级复评、T0 contract 和 T3 实验报告；运行 Core checks。
2. 只在新的 `.build/runs` 和 `.build/native-build` 目录运行；保留 build/input/process/result/timing/retention manifest。
3. T1 先建立 Core fork 1/10/100/1000 曲线，验证父分支、RNG、ordered arrays 和 digest；没有达到默认统计门槛时只报告 observation。
4. T2/T5 先补统一 query/member telemetry 和取消原因分类；DOP4 若宿主上限仍为 2，记录为环境/契约缺口，不伪造结果。
5. T4 证明 teardown 后再实验同进程批处理或进程池；未证明时维持 one-run-per-process。
6. T6 只在 T1–T5 完成后运行 vanilla/solver 和 Kaguya、Minion、Watcher、Downfall 压力矩阵；Mod 仍是回归维度。
7. 每次报告给出 per-process、per-confirmed-action、per-query、per-expanded-node、evidence-bytes，以及 terminal/action/state/RNG/parent/trace digest 比对。
8. 未满足 paired median -15%、bootstrap 95% 不跨 0、memory/evidence ≤+10% 时，只写 observation，不写 optimization benefit。
