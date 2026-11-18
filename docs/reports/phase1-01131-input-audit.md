# 阶段 1：`0.113.1` Mod 输入审计结论

日期：2026-11-16。目标版本：`0.113.1`。输入为冻结的 `workshop-snapshot-20261116-082333` 和真实游戏锁 `sts2-0.113.1`。

## 阶段状态

**CLOSED（静态审计完成；精确变体明确 UNSUPPORTED）**。

阶段 1 已完成来源、manifest、最低版本、依赖闭包、兼容目录和适配边界盘点。快照缺少精确 `0.113.1` 目录，但该事实已被稳定错误码和快照清单固定；解析器不会回退到 `0.113.0`、`0.111.0` 或把 `RandomForeseer/lib/0.15.2` 当成目标目录。

## 机器事实

| 项目 | 结果 |
| --- | --- |
| Workshop 条目 | 13 |
| 文件 | 109 / 151,572,170 bytes |
| 逻辑 Mod ID | 16 |
| 声明依赖边 | 5 |
| 缺失依赖 | 0 |
| 最小 foundation 闭包 | 6 个 ID |
| Snapshot content SHA-256 | `f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00` |
| Snapshot manifest SHA-256 | `f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449` |

## 精确目录盘点

| Mod | 观察到的目录 | `0.113.1` 精确选择 |
| --- | --- | --- |
| `STS2-RitsuLib` | `compat/0.107.1`、`compat/0.111.0`、`compat/0.113.0` | `UNSUPPORTED` |
| `RandomForeseer` | `lib/0.8.4`、`lib/0.13.20`、`lib/0.15.2` | `UNSUPPORTED`（manifest 的 `minGameVersion` 不等于目录 target） |
| `BaseLib`、`BaseLibCompatibilityHelper`、`MinionLib`、`CombatSolver` | 无显式 target 目录，最低版本声明满足 `0.113.1` | 静态可解析；运行时仍需下一阶段证据 |

## 边界和后续入口

- 阶段 1 只证明输入可审计和依赖闭包可解析，不证明任何角色 Mod 的 native 加载、完整流程或内容兼容。
- CVC 的 Workshop 包被作为黑盒参考保留；无公开仓库/许可证的私有实现不进入仓库，也不通过重命名目录解决版本差异。
- 下一阶段应以 canonical profile、真实游戏锁和该快照为唯一输入，生成 profile-bound preflight；每条 bridge 规则必须记录源版本、目标版本、原始程序集摘要、修复摘要和 `Unsupported`/`RuntimeFailure` 停点。

验收复核：`& .\tools\maintenance\verify-phase01-01131-freeze.ps1`；Core contract checks：`PASS all 175 contract checks`。
