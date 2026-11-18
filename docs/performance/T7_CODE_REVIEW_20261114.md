# T7 code review report

固定点：当前 `main` 工作树的既有 dirty 状态；本轮只审阅新增的 `RunMeasurementContract.cs`、Core checks、`NativeEvidence.cs` 和性能文档。由于仓库 `.git` 元数据在当前受限环境中不可写，未创建可提交 integration branch；审阅结论针对工作树 diff 和 fresh build/run artifacts。

## Standards

没有发现违反仓库明确规则的硬性问题。Core checks 通过，NativeEvidence 的生产 review 通过，新的运行目录遵守 fresh-output 和 retention manifest 规则。一个需要后续关注的判断项是 `RunMeasurementMetricsV1` 的归一化方法接受任意 `double`，调用方仍需在报告层明确传入 wall、CPU、allocation 或 evidence bytes，避免把不同量纲混用；这不阻塞本轮行为。

## Spec

1. T0 的 benchmark contract、provenance、scope、metric、correctness、固定 game build 和统计字段已实现并有 5 个 public-contract checks；Core checks 为 142/142。
2. T3 的 writer 实现保持单行 JSONL、hash-chain、seal、review、terminal/action/state/RNG/parent/trace digest 一致，三对交错 A/B 均可复现。
3. T3 尚未满足默认性能收益门槛：整进程墙钟中位改善约 0.24%，trace scope 中位改善约 12.5%，所以报告必须保持 observation，不能把它宣称为 accepted optimization benefit。
4. T1、T2、T4、T5、T6、T7 的代码交付仍未完成；对应 GitHub tickets 保持开放，T3 ticket 也保持开放以等待扩样本或更深 writer 优化。
5. 当前 native run contract 仍把某些历史压力目录的 canonical Mod identity 记为 vanilla；这属于后续 T0/T6 provenance 修复范围，本轮 vanilla slice 不受影响。

## Review disposition

T0 可关闭；T3 实现可保留为实验分支内容，但默认启用与否应等待更大样本和统计工具完成。所有非通过门槛的数字已按“观测”记录。
