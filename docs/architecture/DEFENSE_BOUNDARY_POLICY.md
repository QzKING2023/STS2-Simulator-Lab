# 防御边界策略（Defense Boundary Policy）

本文档定义 `STS2-Simulator-Lab` 中**唯一允许保留的必要防御**与**明确禁止的过度防御**。
今后在本仓库新增代码、脚本、契约或 AI 协作任务时，必须遵守本边界，避免再次引入阻塞版本推进、构建迭代和实验复现的过度防御措施。

---

## 一、核心原则

`STS2-Simulator-Lab` 是面向本地离线研究、原生执行观察与可复现决策实验的实验室，不是公网多租户服务或防恶意篡改审计系统。

1. **防御只服务于两个真实目标**：
   - **环境与文件安全**：防止污染真实 Steam 账号/存档/遥测/创意工坊目录，防止路径穿越或误删宿主机重要文件。
   - **领域与运行时正确性**：确保战斗状态、RNG 确定性、依赖拓扑和单次决策生命周期真实可靠，不产生假阳性结果。
2. **禁止为了“防伪造假设”或“防人类改文件”而阻断开发流程**：
   - 禁止通过硬编码版本号、SHA-256 指纹锁、JSON 自检摘要一致性拒绝、逐行日志哈希链或“拒绝覆盖目录”来卡死合法的本地开发、跨版本适配（如 `0.111.0 -> 0.113.x`）与调试工作流。

---

## 二、必须保留的必要防御（Keep）

以下防御保护本机真实环境、避免破坏性事故或保障核心实验正确性，**必须保留**：

### 1. 无头与离线隔离（Headless / Offline Isolation）
- 游戏宿主强制保持无 UI 与离线保存隔离：`MemorySaveStore`、`SkipReplay = true`、`SkipProgress = true`、`SkipTelemetry = true`、`TestMode.IsOn`、`!SteamInitializer.Initialized`、`--force-steam off`、`NGame.Instance == null`。
- `Ensure-SentryDisabledGameRoot`：自动写出禁用了 Sentry/遥测的 `override.cfg` 覆盖根（当配置陈旧时**自动刷新覆盖**，而非抛错中断）。
- `TaskHelper.UnobservedFault` 异常显式暴露，避免静默吞错。

### 2. 文件系统与破坏性删除安全（Filesystem & Deletion Safety）
- 清理脚本与输出覆盖逻辑（`tools/maintenance/cleanup-workspace.ps1`、`tools/maintenance/cleanup-native-build.ps1`、`tools/native-run/run-native-slice.ps1` 等）必须：
  - 始终使用 `-LiteralPath`；
  - 校项目标路径严格落在允许的工作目录（如 `.build/`）之内；
  - 检查并跳过/拒绝删除 `[IO.FileAttributes]::ReparsePoint`（符号链接 / Junction），防止沿链接删毁仓库外文件或真实游戏目录。
- 路径穿越校验：`ModCatalogParser` 中的 `SafeRelative` / `IsWithin`、`RepairedCopyCache` 中的 `ResolveUnderRoot`。
- Mod 运行写隔离：`ModWorker` 禁止向真实 `/steamapps/workshop/`、`/saves/` 或快照原目录写入。

### 3. 核心正确性与运行时不变量（Correctness & Runtime Invariants）
- **战斗与状态校验**：`CombatCaptureValidator` 对战斗状态、牌堆、HP 与 9 路 RNG 流的真实性检查；`StateDigest` 仅用于实际战斗状态与重放结果的一致性比对。
- **依赖图结构检查**：`DependencyResolver` 的循环依赖（cycle）、缺失依赖及最小游戏版本不兼容检测。
- **执行守卫**：`NativeDecisionTicket` 一次性使用守卫、`Wait-NativeProcessBudget` 进程超时终止、`ApprovedLoadContext` 加载上下文清理，以及真实的 `InvalidAction` / `DataError` / `Unsupported` 语义分类。

---

## 三、明确禁止的过度防御（Removed & Forbidden）

以下过度防御模式已被清理，**禁止在未来新增或重新引入**：

1. **硬编码游戏版本 / Commit / 二进制 SHA-256 指纹锁**
   - 禁止在运行时、构建脚本或契约校验中写死具体游戏版本号（如 `0.111.0`、`0.113.1`）、Commit（`41cef1ea`、`d09d48e5`）、`MainAssemblyHash`、静态 `sts2.dll`/`.exe`/`.pck` SHA-256 或 Steam `.acf` `LastBuildID` 冻结校验。
   - 如 `AssemblyResolver.VerifyGame()` 只检查 `sts2.dll` 是否存在；构建/运行通过参数指定游戏目录或 Profile 即可，无需改源码解锁新版本。

2. **自指 JSON 摘要拒载与多文件血缘全等校验**
   - 禁止在各类 `*.Validate()` 中强制要求 `ProfileDigest`、`ReportDigest`、`TableDigest`、`RegistryDigest`、`EvidenceDigest`、`RuleSetDigest`、`SnapshotContentSha256`、`SnapshotManifestSha256` 等与重算摘要或硬编码常量全等。
   - 摘要字段可保留作为辅助标识信息，但不得因摘要字段缺失或内容微调而拒绝加载/执行（`CanonicalInputProfileV1.Validate(requireDigest = false)` 等）。

3. **启动前 / 构建后大规模文件重哈希（Pre/Post-Run Re-Hashing）**
   - 禁止在构建或运行前对整套源目录（数百个 `.cs`）、已缓存的 Mod 目录（`cache-integrity`）、或 >2 GiB 的 PCK/DLL（`ModWorker` `ValidateFile`、`CheckBinding`）重复做全量 SHA-256 校验。
   - 如 `prepare-solver-*-inputs.py` / `prepare-foreseer-reflections-inputs.py` 只校验源码编辑锚点是否存在，不再校验基线百余文件的历史 SHA。

4. **密码学逐行 Trace 哈希链（Cryptographic Trace Hash-Chaining）**
   - 禁止在 `trace.jsonl` 中维护逐行 `prev`/`hash` SHA-256 链条。
   - `NativeEvidence` 仅验证结构合法性（schema）、单调行序 `seq` 与生命周期配对完整性；负向控制测试如需重排序号，使用 `tools/native-run/resequence_control.py` 更新 `seq` 与 `trace-seal.json` 行数统计，不再引入 `reseal-native-control.ps1` 或 `wronghash` 控制。

5. **Fail-Closed 精确变体拒载、强制前置链条与静态补丁清单抛错**
   - `DependencyResolver` 遇到没有精确匹配目标版本目录（例如无 `compat/0.113.1`）的 Mod 时，**必须按兼容回退规则选择最近可用变体**（`SelectionMode = "fallback-variant"`），不再直接 fail-closed 阻断依赖闭环。
   - `ModWorker` 等工具允许独立按需执行，不强制绑定多重 `CanonicalProfile` / `Preflight` / `RuntimeEvidence` 阻塞链条。
   - `NativeHost.Ensure()` 不再对第三方 Harmony 补丁数量/清单做静态库存抛错（`patchStamp` 检查已移除）。

6. **“拒绝覆盖目录”、不可变账本锁与 Sidecar 清理官僚**
   - 禁止脚本以 `Refusing to overwrite`、`Fresh Lab directory required`、`Immutable output exists`、`Never reset an existing ledger` 卡死重试。只要路径位于 `.build/` 等受控区域且非重解析点（reparse point），构建/运行/准备脚本应支持 `-Force` 或安全递归清理后直接覆写。
   - 废弃独立 `retention-manifest.json` sidecar 机制、全仓文档引用扫描阻塞（`Get-ReferenceSets`）以及硬编码 100 GiB / 200 目录数量阈值阻塞。`cleanup-workspace.ps1` 与 `cleanup-native-build.ps1` 回归直接基于 `-DaysOld` 时间窗、`.build/` 边界与 reparse-point 安全的轻量清理。
   - 移除 `run-native-slice.ps1` 中超过 120s 超时的硬编码场景白名单限制，允许任意合法场景按需指定 `-ProcessTimeoutSeconds`。

---

## 四、已精简与移除的旧入口说明

以下过度防御专用脚本已被直接删除，请勿在文档或工具链中继续引用：
- `tools/maintenance/verify-phase01-01131-freeze.ps1` / `verify-current-mod-snapshot-01131.ps1`（静态版本/创意工坊冻结锁检查）
- `tools/maintenance/backfill-run-retention-manifests.ps1` / `write-run-retention-manifest.ps1` / `test-evidence-retention.ps1`（retention sidecar 官僚工具）
- `tools/maintenance/register-workspace-cleanup.ps1` / `run-workspace-cleanup-task.ps1`（计划任务清理包装器）
- `tools/native-run/reseal-native-control.ps1`（被轻量无哈希链的 [`resequence_control.py`](../../tools/native-run/resequence_control.py) 替代）

---

## 五、新代码自检清单（PR / Agent 提交前核对）

在提交新代码、脚本或校验逻辑前，请核对以下问题：
- [ ] 我是否写死了任何游戏版本号、Commit、BuildID 或二进制 SHA-256？若是，**立即删除**，改为参数传入或仅作可选元数据记录。
- [ ] 我是否要求先重算 JSON 内嵌 Digest 并与原值比对才放行？若是，**立即删除**（唯一例外：真实战斗/重放状态比对 `StateDigest`）。
- [ ] 我是否在运行前对已有目录直接报错“Refusing to overwrite”？若是，在确认路径边界与 reparse-point 安全后，改为自动安全清理或提供 `-Force` 覆写。
- [ ] 我是否保留了 `MemorySaveStore`、禁遥测/禁 Steam/禁 UI、`ReparsePoint` 跳过、`-LiteralPath` 与路径穿越检查？若是，**保持原样**。
