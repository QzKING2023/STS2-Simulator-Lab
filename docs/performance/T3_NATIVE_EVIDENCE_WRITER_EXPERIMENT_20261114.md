# T3 NativeEvidence writer experiment

执行日期：2026-11-14。目标是验证一次 payload 编码、缓冲 block 写入和 action/battle flush 边界是否能降低共享 evidence writer 成本。实验固定 v0.111.0 / `41cef1ea`、seed `LAB_V0111_STAGE10_M1_20261108`、`slice-skip`、`detailed`，只替换 `NativeEvidence.cs` 的 writer 实现。

## 变体和保留证据

- baseline build：`.build/native-build/perf-t3-baseline-20261114/`，使用保留的旧 writer 源码构建；
- optimized build：`.build/native-build/perf-t3-20261114-b/`，使用当前 writer 构建；
- 第一对：`.build/runs/perf-t3-slice-skip-20261114-baseline/` 与 `.build/runs/perf-t3-slice-skip-20261114-b/`；
- 第二对（先 optimized）：`.build/runs/perf-t3-slice-skip-20261114-pair2-base/` 与 `.build/runs/perf-t3-slice-skip-20261114-pair2-opt/`；
- 第三对（先 baseline）：`.build/runs/perf-t3-slice-skip-20261114-pair3-base/` 与 `.build/runs/perf-t3-slice-skip-20261114-pair3-opt/`；
- 最终当前工作树 build：`.build/native-build/perf-t3-20261114-c/`，smoke evidence：`.build/runs/perf-t3-slice-skip-20261114-final/`；生产 trace review exit 0；
- 失败控制样本：`.build/runs/perf-t3-vanilla-major-elite-20261114-a/` 保留了多行 JSONL 回归；随后 compact writer 修复在全新目录中重跑。

每个目录均由 launcher 生成 `build-manifest.json`、`canonical-input.json`、`input-summary.json`、`process.json`、`result.json`、`timing.json`、`trace-seal.json`、`run-manifest.json` 和 `retention-manifest.json`。六个 `slice-skip` 运行的生产 `--review` 均 exit 0。

## 结果

| Pair | Baseline wall | Optimized wall | Baseline trace scope | Optimized trace scope | Peak RSS | Evidence bytes | Correctness |
|---|---:|---:|---:|---:|---:|---:|---|
| 1 | 4.156 s | 4.146 s | 133.362 ms | 107.763 ms | 152.30 → 152.37 MiB | 799488 → 799488 | all digests equal |
| 2 | 3.518 s | 3.912 s | 99.942 ms | 100.497 ms | 158.44 → 158.73 MiB | 799488 → 799488 | all digests equal |
| 3 | 3.655 s | 3.556 s | 103.112 ms | 90.240 ms | 155.68 → 156.90 MiB | 799488 → 799488 | all digests equal |

配对墙钟中位下降约 0.24%，bootstrap 区间尚未计算到可排除 0 的程度；trace scope 的中位改善约 12.5%，也未达到默认 15% 门槛。峰值工作集和 evidence bytes 没有超过 +10%。因此本轮只报告为 **观测**，不把它写成整体性能收益；T3 的实现和证据链已完成，是否保留为默认 writer 仍需更大样本和 T0 统计工具复测。

baseline 与 optimized 的 `terminal`、`stop`、`lastBoundary`、`stateDigest`、`rngDigest`、`traceDigest`、`lifecycleDigest`、`routeDigest`、`choiceDigest` 和确认动作数均一致。第一对均为 22/22 confirmed，生产 trace review exit 0。

## 实现边界

`NativeEvidence` 现在使用 compact 单行 JSONL、单次 payload UTF-8 编码、64 KiB `StreamWriter` buffer、每 32 事件或 action/battle 边界显式 flush；hash-chain 仍对相同 canonical payload 字节计算，footer、seal、quota、review 和 retention 语义未改。多行 JSONL 的失败尝试被保留为失败证据，避免覆盖历史运行。
