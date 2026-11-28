# 跨版本适配框架规范

> **状态：历史参考。** 当前实现路线已转为 profile-bound Developer Compatibility Preview（GitHub #52 及 #53–#57）。本规范保留跨版本 profile、证据 lineage 和适配边界的背景决策，不再产生新的活动 wayfinder 票据。

## Problem Statement

SimulatorLab 已在 `0.111.0` 正式版下证明原版离线执行和模拟框架基本可用。当前目标运行时是 `0.113.x`，但大部分角色 Mod 的程序集或兼容目录没有随游戏测试版同步更新。仅等待每个 Mod 上游发布新版本，会让基础库已经可用的工作被角色 Mod 更新节奏阻塞。

仓库已经有 profile-bound 的输入、catalog、dependency resolver、worker 和 preflight 雏形，但它们还没有组成一条可以持续复用的跨版本适配路线。旧 `0.111.0` 证据、当前 `0.113.1` 输入和未来 patch-level 数据差异也必须保持可区分，不能通过重命名目录、覆盖快照或改写报告来制造兼容结论。

## Solution

建立一套独立于单个角色 Mod 的跨版本适配框架。框架以 canonical profile 为边界，先确认输入身份和 source version，再从版本化的 `source family → target family` 规则注册表生成 preflight 计划，必要时写出受控修复副本，最后把结果交给 profile-bound worker/native runner。原始 Mod 字节只读保留，修复副本有自己的摘要和恢复指针。

第一阶段做 `0.111.0 → 0.113.1` 单向桥接，目标运行时属于 `0.113.x` runtime family。`0.113.0` 和 `0.113.1` 可以共享运行时规则，但卡牌、数值和内容差异使用独立 data profile 验收。第一条纵切片使用当前快照的 `P3MakotoMod@1.0.5`；历史 `YukiMakoto` 只作为有明确 `lib/0.111.0` 变体的对照输入。

适配器 v1 的规则注册表覆盖声明式 API、元数据、加载路径、Harmony 目标和资源映射。当前 clean-room 执行器先实现无害 API drift fixture，其他规则类型在具备真实输入模型前保持稳定的 `Unsupported` 停止，不得伪造 `Repaired`。未知 IL、native 扩展和玩法语义直接产生稳定的 `Unsupported`、`RuntimeFailure` 或 `Blocked`。只有 `Ready` 或 `Repaired` 可以进入运行；适配结果自身不满足 flow、content 或 stability gate。

## User Stories

1. 作为项目维护者，我希望冻结一个包含游戏、Mod 快照、依赖、配置、seed、collector、adapter 和 digest 的 canonical profile，以便每次兼容结论都能重建。
2. 作为项目维护者，我希望保留 `0.111.0` 的历史输入和证据，以便比较新旧版本而不篡改历史。
3. 作为适配器，我希望从 manifest、`compat-target` 或程序集事实取得 source version，以便未知来源时安全停止。
4. 作为适配器，我希望把 runtime family 和 patch-level data profile 分开，以便共用运行时规则而不掩盖卡牌和数值差异。
5. 作为规则作者，我希望用稳定 ID、适用条件、输入/输出 digest 和风险级别登记规则，以便每次修复都有审计记录。
6. 作为规则执行器，我希望只读取原始输入的只读副本，以便不修改或覆盖用户提供的 Mod。
7. 作为规则执行器，我希望把修复写入独立副本，以便失败时能恢复原始输入并比较两个摘要。
8. 作为运行器，我希望只接受 profile 一致且 preflight 为 `Ready` 或 `Repaired` 的输入，以便不会静默回退到错误版本。
9. 作为维护者，我希望未知 IL、native 或玩法差异有明确停止分类，以便 `Unsupported` 不被误读为成功。
10. 作为维护者，我希望通过 CVC 的黑盒行为观察寻找候选差异，但不复制其私有实现、规则文件或未知许可内容。
11. 作为验证者，我希望首条 P3Makoto 纵切片能完成角色选择、首战、奖励、清理和受控 failure，以便判断适配器是否穿过真实运行边界。
12. 作为验证者，我希望 primary、repeat、replay 都绑定同一 profile、输入摘要和依赖闭包，以便检查稳定性和重放完整性。
13. 作为内容验收者，我希望把内容单元、生命周期检查点和交互风险与运行证据关联，以便加载成功不被误报为完整内容兼容。
14. 作为维护者，我希望当前快照的每个角色 Mod 都经过同一适配框架得到 `PASS`、`PARTIAL` 或 `UNSUPPORTED`，以便失败分母可比较。
15. 作为版本维护者，我希望新增游戏补丁只需新增 profile、数据差异和必要规则，以便不必把旧证据重写。
16. 作为仓库维护者，我希望旧入口、过时 prompt 和派生构建可以被归档或删除，但保留被报告引用的证据和固定快照，以便清理不会损坏复现能力。
17. 作为审阅者，我希望适配器通过和玩法 gate 通过分开显示，以便知道问题在输入桥接、基础库、运行器还是 Mod 内容。

## Implementation Decisions

- 以 canonical profile 作为最高边界。profile 绑定 target game build、runtime family、data profile、snapshot、依赖闭包、配置、seed、collector、adapter 版本和摘要；接受后不可变。
- 在 catalog/resolution seam 记录 source identity。source version 只接受 manifest、兼容目标文件或程序集证据；最低版本、目录名称和失败后的猜测不能独立证明 source version。
- 建立版本化规则注册表，键为 `source family → target family`。规则包含稳定 ID、前置条件、输入/输出 digest、风险级别和变更说明。
- 在 preflight seam 生成规则计划并决定 `Ready`、`Repaired`、`Unsupported`、`RuntimeFailure` 或 `Blocked`。没有完整规则条件时停止；缺少精确 patch 目录时，resolver 可选择最近的 runtime-family 变体，并保留原始目录标签和选择模式。
- 修复副本和原始输入分离。原始 DLL/PCK/resource/manifest 不覆盖、不重打包、不写回；修复副本必须带 source digest、repaired digest、规则 ID 和 profile digest。
- runner、worker、adapter 和 evidence collector 显式消费 profile，不再依赖散落的旧版本常量。历史 `0.111.0` overload 只用于复现旧证据。
- 首条纵切片使用当前快照的 `P3MakotoMod@1.0.5`。`YukiMakoto` 只作历史对照，不合并 registration identity 或内容矩阵。
- 首条纵切片要求新进程角色选择、首战、奖励、清理、primary/repeat/replay/failure 和完整 lineage。稳定失败可以关闭诊断切片，但只有真实 Victory/Death 才能关闭 flow gate。
- Foundation gate 仍由 BaseLib、RitsuLib、MinionLib 的可复用语义决定；单个角色的专用修复不能绕过共享 foundation 缺口。
- content gate、flow gate、stability gate 和 platform capability 分开统计；preflight 成功不能提升任何一个 gate。
- `0.113.x` runtime family 可以共用适配规则，但 `0.113.0` 和 `0.113.1` 必须有独立 data profile 和 patch-level 数值回归。
- CVC 只作为黑盒行为参考；独立 clean-room 实现和许可边界沿用 ADR-0008。

## Testing Decisions

- 纯契约检查验证 profile digest、source identity、规则表、修复副本、缓存 provenance、fail-closed 分类和 report round-trip；相同输入重复运行必须得到稳定摘要。
- fixture 覆盖无害 API drift、缺规则、legacy IL、foundation binding、resource/native extension 和 major gameplay change；每类失败都要有稳定错误码和停止证据。
- catalog、resolver、preflight 和 adapter 测试验证依赖闭包、精确变体选择、runtime-family 回退、路径隔离、原始字节不变和输入摘要绑定。
- 首条 P3Makoto 验收使用独立 fresh-process primary、repeat、replay 和 failure，并检查角色身份、首战、奖励、清理、状态/RNG/trace、终态和进程退出。
- 可达内容必须关联真实流程；不可达内容只能通过真实注册、真实回调和真实清理的受控 probe 补齐。probe 不证明 visible-policy compatibility。
- patch data profile 使用有代表性的卡牌、数值、奖励和内容差异做独立回归；runtime family 的加载通过不能代替数据正确性。
- 共享 foundation 和 runner 改动必须回归已有 `0.111.0` 历史入口、当前 `0.113.1` profile、Watcher/Minion/既有 adapter 契约和证据保留规则。
- 每个阶段保留失败分母、Unsupported、RuntimeFailure、Blocked、Unrun 和 Partial，不通过删除失败样本来提高聚合状态。

## Out of Scope

- 任意 IL 重写、运行时打补丁、替换 native 扩展、重写 Mod 原有代码或为单个角色维护专用 shim。
- UI、正式存档、Steam、网络、云端、多人、公开 Mod SDK 和零售版等平台能力。
- 用 CVC 的私有实现、反编译结果或规则文件作为本项目发布内容。
- 把 preflight、加载成功、首战成功或预测死亡当作完整 flow/content/stability 通过。
- 在第一阶段支持任意 source→target 版本矩阵；先完成 `0.111.0 → 0.113.1`，再扩展规则和 profile。
- 性能调优、策略胜率、全局最优路线和全组合内容穷举。

仓库中保留的历史性能报告和基准工具属于 archival evidence，不属于本适配器交付物，也不改变本阶段的范围边界。

## Further Notes

- 当前 `0.113.1` foundation 报告为 `PARTIAL`，RitsuLib 没有精确 `compat/0.113.1` 目录；这必须作为显式缺口推进，不能通过改名 `0.113.0` 变体解决。
- 当前 profile 的 role-bearing 分母由 `affects_gameplay`、依赖分类和运行时发现共同决定；目前只有 `P3MakotoMod` 是角色入口。旧 M2 的 21 条目/旧角色阵容只能作为 historical/affected evidence，不能直接成为新 profile 的工作清单。
- 当前工作区有大量未提交修改和新文件。清理阶段先分类并保护当前 profile、ADR、报告、源代码、快照和被引用证据；现有 cleanup dry-run 没有安全删除候选。
- GitHub [wayfinder map #42](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/42) 及 CV-0 至 CV-8 的子票据 #43–#51 已发布，原生 blocking edges 已验证；[CROSS_VERSION_ADAPTATION_TICKETS.md](CROSS_VERSION_ADAPTATION_TICKETS.md) 是本地可读镜像。
- 规划阶段的完成标准是路线、规范、术语和票据边界清楚；代码实现从 CV-2/CV-3 的实现票据开始，并继续沿用 TDD、独立验证和 code review。
