# 阶段 4：`v0.113.1` foundation end-to-end slice

## 状态

**PARTIAL**。本阶段完成了 profile-bound fresh-process worker smoke、组合 native build lineage verification、统一 evidence seam 和可重放校验。BaseLib、MinionLib 的 worker discovery/isolation 子 seam 为 `PASS`，整体项为 `PARTIAL/FOUNDATION-ACTION-UNOBSERVED`；STS2-RitsuLib 的精确变体选择为 `RuntimeFailure/MOD-W003`；CombatSolver + RandomForeseer 组合在 native launcher 前以 `RuntimeFailure/NATIVE-BUILD-004` 停止。没有遗留 `BLOCKED`、`Unrun` 或未解释失败。

## Canonical input

- Game: `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Profile: `sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest: `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- Snapshot content / manifest: `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65`

## Results

| Slice | Final classification | Stable code | Evidence |
| --- | --- | --- | --- |
| BaseLib fresh-process worker | `PARTIAL` overall; discovery/isolation sub-seam `PASS` | `FOUNDATION-ACTION-UNOBSERVED` | [`phase4-foundation-smoke.md`](phase4-foundation-smoke.md), `.build/runs/mod-worker-20261117-022135-391-f719390cba85413296c4637f01e9dd36/run-manifest.json` |
| MinionLib fresh-process worker | `PARTIAL` overall; discovery/isolation sub-seam `PASS` | `FOUNDATION-ACTION-UNOBSERVED` | [`phase4-foundation-smoke.md`](phase4-foundation-smoke.md), `.build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/run-manifest.json` |
| STS2-RitsuLib fresh-process worker | `RuntimeFailure` | `MOD-W003` | [`phase4-foundation-smoke.md`](phase4-foundation-smoke.md), `.build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json` |
| CombatSolver + RandomForeseer combination | current build passes; native fixture remains `RuntimeFailure` | `RUN-E-PROCESS` / process crash during Mod initialization | [`phase4-combat-solver-randomforeseer.md`](phase4-combat-solver-randomforeseer.md), `.build/native-build/phase4-current-probe-r4/build-manifest.json` |

The worker evidence records dependency closure, load order, assembly ownership, approved snapshot reads, and collectible ALC cleanup. Its discovery/isolation sub-seam passes, while the overall BaseLib and MinionLib items remain `PARTIAL` because no minimum native action was observed. The current combination build records the current binary artifact hashes and compiles successfully. The native fixture then stops during the Godot-native BaseLib initializer, so runtime action and cleanup remain unobserved. Historical CombatSolver `0.50.1` and RandomForeseer `0.13.19` inputs remain affected evidence and are not reused as current `0.113.1` success.

## Public evidence seam

[`FoundationSmokeEvidenceV1`](../../src/SimulatorLab.Core/FoundationSmokeEvidence.cs) validates canonical profile identity, closure/load-order coverage, assembly ownership, minimum action, cleanup, digest, and stable stop fields. The core checks exercise the valid, round-trip, missing-ownership, and non-pass stop cases. The verifier [`verify-phase4-foundation.ps1`](../../tools/validation/verify-phase4-foundation.ps1) replays all current machine-readable evidence and fails closed on missing lineage or open classifications.

## Verification

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
pwsh -NoProfile -File tools/validation/verify-phase4-foundation.ps1
git diff --check
```

The Core checks pass all 204 contract checks. The phase4 verifier passes the three worker manifests and two combination attempt manifests. `git diff --check` is clean for the changed tracked files. A NuGet audit-source warning may appear because the environment cannot reach `api.nuget.org`; it does not change the command exit code.

## Follow-up range

The host API seams are now adapted for the `0.113.1` game assembly. The native build accepts binary-only profile-bound locks for the current CombatSolver `0.51.5` and RandomForeseer `0.15.2` Workshop inputs. A fresh BaseLib fixture reaches the real `BaseLibMain.Initialize` call, then terminates with an access violation when the offline process constructs `Godot.StringName` through `Godot.Logger`; this is retained as `RuntimeFailure` in `.build/runs/phase4-current-baselib-primary-r4/process.json` and is not promoted to a native action.

The exact RitsuLib `0.113.1` directory is still absent. The snapshot only exposes `compat/0.113.0`, so the resolver continues to fail closed with `MOD-W003` until a profile-bound bridge or an exact package is supplied. The foundation gate remains `PARTIAL` because the real action and cleanup boundary are still unobserved.
