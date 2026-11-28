# 跨版本适配票据镜像

> **状态：历史镜像。** GitHub wayfinder map #42 与 CV-6/CV-7/CV-8（#49–#51）已于 2026-11-21 关闭并标记为 `wontfix`。当前 Preview 任务图是 #52 的 #53–#57；本文只保留旧决策和证据入口。

GitHub [wayfinder map #42](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/42) 及其子票据 [#43–#51](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/43) 曾经发布，原生 blocking edges 曾经建立。本文保留可读镜像；Issue 正文、状态、评论和依赖关系是历史权威来源。

每张票据是一条可独立验收的决策或纵切片，使用 `wayfinder:task` 或 `wayfinder:grilling` 标签；它们不是 `ready-for-agent` 实现票据，直到规划决策闭合后再转换为实现 tickets。

| 本地编号 | GitHub Issue | 阻塞于 |
| --- | --- | --- |
| CV-0 | [#43](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/43) | 无 |
| CV-1 | [#44](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/44) | #43 |
| CV-2 | [#45](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/45) | #44 |
| CV-3 | [#46](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/46) | #45 |
| CV-4 | [#47](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/47) | #46 |
| CV-5 | [#48](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/48) | #46, #47 |
| CV-6 | [#49](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/49) | #48 |
| CV-7 | [#50](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/50) | #44, #47 |
| CV-8 | [#51](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/51) | #49, #50 |

## CV-0：冻结当前 `0.113.1` 基线并完成工作区分类

**Blocked by:** None

**Question:** 当前未提交文件、profile、快照、报告和 `.build` 输出哪些属于 active revalidation，哪些属于 historical，哪些可以归档或删除？

**Resolution needed:** 一份保护清单、归档清单和安全删除清单；不得用 `git clean` 删除未分类的源码或证据。

## CV-1：确定 source identity 与 runtime family/data profile 契约

**Blocked by:** CV-0

**Question:** 如何用 manifest、`compat-target`、程序集和资源摘要明确 source version，并把 `0.113.x` runtime family 与补丁级 data profile 分开？

**Resolution needed:** profile 字段、来源优先级、未知来源的稳定停止码、历史 `0.111.0` 证据的 lineage 规则。

## CV-2：确定跨版本规则注册表与 clean-room preflight

**Blocked by:** CV-1

**Question:** 哪些声明式 API/元数据/加载路径/Harmony/资源规则可以进入 v1，哪些差异必须停下？

**Resolution needed:** 规则 ID、适用条件、输入/输出 digest、风险级别、缓存/修复副本边界，以及 `Ready/Repaired/Unsupported/RuntimeFailure/Blocked` 分类。

## CV-3：确定修复副本和运行器路由边界

**Blocked by:** CV-2

**Question:** preflight 结果如何传给 worker/native launcher，如何保证原始 Mod 字节只读、精确依赖闭包选择、运行器和 evidence collector 一致？

**Resolution needed:** profile-bound runner contract、修复副本恢复指针、进程隔离和 lineage 字段。

## CV-4：P3Makoto 首条跨版本纵切片

**Blocked by:** CV-3

**Question:** 当前 `P3MakotoMod@1.0.5` 是否能在明确 source-version 证据和目标 runtime family 下完成首战、奖励、清理、primary/repeat/replay/failure？

**Resolution needed:** 真实 Victory/Death 或稳定失败报告；只有真实终态才能关闭 flow gate，稳定失败只能关闭诊断切片。

## CV-5：BaseLib、RitsuLib、MinionLib foundation 闭合

**Blocked by:** CV-3、CV-4 暴露的共享缺口

**Question:** 哪些共享注册、初始化、生命周期、跨房间状态和清理语义必须补齐，才能让角色 Mod 复用同一适配器？

**Resolution needed:** foundation capability matrix、精确变体/桥接证据、共享回归，不允许用单 Mod 特判替代。

## CV-6：当前角色快照的逐 Mod flow/content/stability 矩阵

**Blocked by:** CV-5

**Question:** 按什么顺序推进当前快照的 role-bearing Mod，哪些内容单元和交互风险先做，哪些保持 `PARTIAL` 或 `UNSUPPORTED`？

**Resolution needed:** 每个 Mod 独立 profile-bound 结果、内容矩阵、失败分母和下一步；单 Mod 失败不扩大为全局阻塞。

## CV-7：`0.113.0` / `0.113.1` data profile 验收

**Blocked by:** CV-1、CV-4

**Question:** 哪些卡牌、数值和内容差异需要独立验证，如何避免 runtime family 的可加载结论覆盖 data profile 的错误？

**Resolution needed:** patch-level data profile、差异清单、最小回归样本和报告字段。

## CV-8：跨版本适配总体验收与维护入口

**Blocked by:** CV-6、CV-7

**Question:** 何时可以把当前角色快照标为完成，未来新版本到达时最小复用步骤是什么？

**Resolution needed:** 总体 PASS/PARTIAL/UNSUPPORTED 分母、规则版本、证据保留、准入清单和下一版本唯一入口。
