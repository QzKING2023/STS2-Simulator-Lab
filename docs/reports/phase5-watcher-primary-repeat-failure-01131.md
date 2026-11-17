# 阶段 5：Watcher `0.113.1` Primary/Repeat/Replay/Failure 验证

## Canonical input

- 游戏：`0.113.1`，commit `d09d48e5`，main assembly hash `358281912`
- Profile：`sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest：`bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- 当前 canonical snapshot 不包含 `Watcher`；旧 `0.111.0` Watcher bytes/evidence 仅保留为 historical/affected evidence，未改名复用。

## Fresh-process verification

| 路径 | 最终分类 | 稳定码 | 证据 |
|---|---|---|---|
| Primary | UNSUPPORTED | `MOD-010` | `.build/runs/watcher-stage6-01131-current-final/stage6-report.json` |
| Repeat | UNSUPPORTED | `MOD-010` | `.build/runs/watcher-stage6-01131-repeat-final/stage6-report.json` |
| Replay | UNSUPPORTED | `MOD-010` | `.build/runs/watcher-stage6-01131-replay-final/stage6-report.json` |
| Failure | RUNTIME_FAILURE | `MOD-013` | `.build/runs/watcher-stage6-01131-failure-final/stage6-report.json` |

Primary、Repeat、Replay 使用同一 profile、seed、action script 和新进程；三份 `determinismDigest` 均为 `67d67170dc1af1f6d2112f497caff4e5b6513489d761f4f5a1259166ff676e1f`。Primary/Repeat/Replay 在 catalog preflight 处稳定停止：`Watcher is absent from the canonical 0.113.1 snapshot; historical 0.111.0 evidence cannot be reused.` Failure 使用截断 JSON 请求复现解析错误，未伪造终态。

## Gates

- **Flow gate：UNSUPPORTED**。当前 profile 没有 Watcher 输入，未执行角色选择、起始状态或真实首战；不存在 `RunVictory`/`Death` 声明。
- **Content gate：UNSUPPORTED**。当前 profile 没有可冻结的 Watcher content denominator；历史六张负 canonical-cost token Card 只作为 affected evidence，阶段 5 seam 对 `-1` token 保留稳定码 `WATCHER-TOKEN-COST-UNSUPPORTED`，不强行映射成普通卡。
- **Stability gate：PASS（停止摘要）**。Primary、Repeat、Replay 的输入和停止摘要完全一致；这不等于玩法 flow/content 通过。

后续范围：重新捕获包含 Watcher 的 `0.113.1` canonical snapshot 后，生成新的 worker/native evidence，并重新运行角色初始化、首战、奖励、离战、teardown 与同构建 replay。不得把本报告的 Unsupported 停止或历史 `0.111.0` 运行结果升级为当前 PASS。

