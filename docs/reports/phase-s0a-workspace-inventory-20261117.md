# S0A / CV-0 workspace and evidence inventory

日期：2026-11-17（Asia/Shanghai）
固定点：`6956e21` (`docs: define one-session cross-version execution path`)

## 结论

**PASS（inventory complete; safe deletion set empty）**。本阶段只读盘点了 dirty/untracked、canonical profile、Workshop snapshot、报告和 `.build`。已有修改和未跟踪输入均保留；没有执行 `git clean`、覆盖、移动或删除。cleanup 使用固定 `-BeforeUtc 2026-11-01T00:00:00Z` 连续运行两次，候选列表相同，`candidates=0`，因此当前没有可安全删除的派生目录。

## 工作区基线

- `git status --short` 在盘点时包含 **38 个 tracked modified、35 个 untracked**，范围覆盖既有文档、维护脚本、native runner，以及新的 ADR、报告、研究和验证脚本；这些不是 S0A 的删除对象。
- `.build` 含 retained runs、pinned inputs、native build/game、诊断和 scratch 输出。忽略文件不等于可删除证据；所有被报告或 manifest 引用的路径均保留。
- 本报告及 S0B 报告只属于本阶段新增文件，主会话负责分开暂存和提交。

## 保护清单

以下路径是不可自动清理的输入、源码或证据边界：

- `docs/`, `src/`, `tests/`, `tools/`, `README.md`, `AGENTS.md`, `GLOSSARY.md`, `.git/`
- `local-mods/` 及其 `*.manifest.json`（Workshop 原始快照副本）
- `.build/pinned-inputs/`（`sts2-0.111.0` 与 `sts2-0.113.1` 输入锁）
- `.build/runs/`（append-only run evidence；retention manifest 和 recovery pointer 由清理规则读取）
- 当前 `0.113.1` profile、旧 profile、ADR、阶段报告和被它们引用的 manifest/lock 文件
- `local-mods/` 当前保留四个带时间戳的快照：旧 `20261106-163352`、`20261116-082333`、当前 `20261116-135113` 和 `20261110-230411-ryoshu-beta`。

清理脚本的实际保护输出为：`nativeBuildRefs=130`、`nativeGameRefs=7`、`skippedReferenced=38`、`skippedRecent=32`、`skippedUnsafe=31`。

## 历史与归档清单

- `0.111.0 / 41cef1ea` 的输入锁、`workshop-snapshot-20261106-163352`、旧 native/worker 运行和旧 M2 报告：保留原名，标记为 `historical` 或 `affected`；不改写为 `0.113.1`。
- 规划期的 `0.113.0` handoff 与 profile seam 研究：保留在 `docs/research/`，作为历史规划证据；不移动到当前 profile 目录。
- 没有满足“无引用、无失败证据、已过保留期、位于允许直接子目录”的归档对象。故本阶段**不执行归档移动**，避免破坏报告链接和复现路径。

## 安全删除清单

**空集。** `cleanup-workspace.ps1 -DryRun` 的固定输出没有候选；所有 scratch 项要么有引用、较新、含失败/阻塞证据，或不满足直接子目录安全边界。`-Apply` 未执行。

## 可复现命令与证据

```powershell
pwsh -NoProfile -File tools/maintenance/inventory-workspace.ps1 -NoWrite
pwsh -NoProfile -File tools/maintenance/cleanup-workspace.ps1 -DryRun -BeforeUtc 2026-11-01T00:00:00Z -RetentionDays 14
pwsh -NoProfile -File tools/maintenance/cleanup-workspace.ps1 -DryRun -BeforeUtc 2026-11-01T00:00:00Z -RetentionDays 14
```

两次 dry-run 的规范化输出一致：`workspace-cleanup candidates=0 logical=0 B`。原始输出暂存于 ignored `.build/s0a-cleanup-dryrun-1.txt`、`.build/s0a-cleanup-dryrun-2.txt`，两者 SHA-256 都是 `fb7b82a4d827eefbc1c4ea93a8214e9e6f25494643aa2b950d6222bd96221283`；inventory 的只读输出为 `.build/s0a-inventory-output.txt`（SHA-256 `f2cbaee13f7258a2bb2e483dd7ba0da9360a61b2d9cd50e744e36665491d6ecc`），审计 JSON 为 `.build/cleanup-workspace-last.json`（SHA-256 `0ea9f1296a83aee5a0c026128c0bc95b438591a40e4992696a96029302d25405`）。这些是 transient transcripts，不是提交输入；固定 cutoff、命令和摘要足以重建它们。

## 后续范围

S0A 只完成 workspace/evidence inventory 和保护边界。S0B 单独冻结 profile/history lineage；后续实现阶段才处理 profile-aware source identity、rule registry 和 preflight。当前没有未解释的 `BLOCKED`、`Unrun` 或悬空 cleanup 失败。