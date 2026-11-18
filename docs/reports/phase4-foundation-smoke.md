# 阶段 4：`v0.113.1` shared foundation fresh-process smoke

## 状态

**PARTIAL**。BaseLib 和 MinionLib 完成了独立新进程 worker discovery/isolation，但没有达到最小真实 native action，因此各自关闭为 `Partial/FOUNDATION-ACTION-UNOBSERVED`；STS2-RitsuLib 在精确兼容变体选择处以稳定 `RuntimeFailure/MOD-W003` 停止。NativeRun host 对 `v0.113.1` 编译仍以 `RuntimeFailure/NATIVE-BUILD-004` 失败，因此本报告不把 managed discovery 提升为 native gameplay 或 complete foundation gate。

## Canonical input

- Game: `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Profile: `sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest: `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- Snapshot: `workshop-snapshot-20261116-135113`
- Snapshot content SHA-256: `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2`
- Snapshot manifest SHA-256: `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65`
- Collector: `mod-worker-discovery/v1`; worker: `mod-worker-run/v1`

## Fresh-process evidence

| Library | Result | Dependency closure / ownership | Minimal real action | Cleanup | Evidence |
| --- | --- | --- | --- | --- | --- |
| BaseLib `3.4.8` | **PARTIAL** `FOUNDATION-ACTION-UNOBSERVED` | `BaseLib -> BaseLibCompatibilityHelper`; assemblies owned by BaseLib (`BaseLib.dll`, `BaseLibCompatibilityHelper.dll`) | Worker read approved snapshot bytes and emitted PE identity, manifest and PCK hashes; discovery digest `74b98568d1a4bb473472f3c304b560ef5d9266c1e4832bbec9f27a79681caf9c` | fresh worker process; collectible ALC unloaded; 0 blocked writes; formal save/settings/game-data access false | `.build/runs/mod-worker-20261117-022135-391-f719390cba85413296c4637f01e9dd36/run-manifest.json` |
| MinionLib `0.7.0` | **PARTIAL** `FOUNDATION-ACTION-UNOBSERVED` | `MinionLib`; assembly owned by MinionLib (`MinionLib.dll`) | Worker read approved snapshot bytes and emitted PE identity, manifest and PCK hashes; discovery digest `890e5831a98496e626fc9bd92261c3785d43f85a853928736bebb794cbb7d1e5` | fresh worker process; collectible ALC unloaded; 0 blocked writes; formal save/settings/game-data access false | `.build/runs/mod-worker-20261117-022136-739-2faed4ce0740473d81e9e0138bbd1a40/run-manifest.json` |
| STS2-RitsuLib `0.6.14` | **RuntimeFailure** `MOD-W003` | closure `STS2-RitsuLib`; no assembly selected because exact target variant is absent | Exact-variant resolver ran and stopped before load: `no exact compatibility variant for 0.113.1` | fresh worker process; collectible ALC was **not created** before the pre-load stop; 0 blocked writes; formal save/settings/game-data access false | `.build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json`; input `.build/phase4-ritsulib-input.json` |

The machine-readable aggregate is [.build/evidence/phase4/foundation-smoke-summary.json](../../.build/evidence/phase4/foundation-smoke-summary.json).

## Native boundary

The attempted canonical NativeRun build remains `RuntimeFailure/NATIVE-BUILD-004`: [run-manifest.json](../../.build/native-build/.staging-stage2-current-01131-final-0ca3d556916046a0bc955593f3a009e9/run-manifest.json) and its `run.log` record API drift (`RunState.CreateForNewRun` seed argument, `CardSelectCmd` selector members, merchant inventory/purchase signatures, reward callbacks, and `void`/`Task` changes). No native foundation process was claimed and no old `0.111.0` artifact was renamed or reused.

## Closure and follow-up

- BaseLib/MinionLib discovery smoke: **PARTIAL** overall (`FOUNDATION-ACTION-UNOBSERVED`); the worker isolation/discovery sub-seam itself is PASS, while the minimum native action is unobserved.
- BaseLib and MinionLib reproduction input is the corresponding `phase4-*-input.json`; evidence paths are their run manifests in the table above; follow-up is a canonical native probe after `NATIVE-BUILD-004` is repaired.
- STS2-RitsuLib exact target selection: **RuntimeFailure**, stable code `MOD-W003`, reproducible from `.build/phase4-ritsulib-input.json`; the snapshot exposes `compat/0.107.1`, `compat/0.111.0`, and `compat/0.113.0`, but no `compat/0.113.1`.
- Native foundation smoke: **RuntimeFailure**, stable code `NATIVE-BUILD-004`, reproducible from the build command in phase2 report; host API seams must be updated before native process probes.
- Foundation gate remains **PARTIAL**. It is not `BLOCKED`: every attempted item has a terminal PASS, PARTIAL, or RuntimeFailure classification with evidence, reproduction input, and follow-up range.

## Verification commands

```powershell
dotnet build tools/mod-worker/ModWorker.csproj -c Release --nologo --ignore-failed-sources -p:NuGetAudit=false --no-restore
pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 -InputFile .build/phase4-baselib-input.json -BuildManifest .build/runs/mod-worker-20261116-144305-349-0a2bef6ff62c4f308d217e212a11a4d1/build-manifest.json -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 -InputFile .build/phase4-minionlib-input.json -BuildManifest .build/runs/mod-worker-20261116-144305-349-0a2bef6ff62c4f308d217e212a11a4d1/build-manifest.json -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
pwsh -NoProfile -File tools/mod-worker/run-mod-worker.ps1 -InputFile .build/phase4-ritsulib-input.json -BuildManifest .build/runs/mod-worker-20261116-144305-349-0a2bef6ff62c4f308d217e212a11a4d1/build-manifest.json -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
pwsh -NoProfile -File tools/native-run/build-native-run.ps1 -GamePath .build/pinned-inputs/sts2-0.113.1 -HostSource .build/diag/downfall-native-run -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json -OutputRoot .build/native-build/phase4-foundation-native-retry
```

The first four commands produced the evidence above. The NativeRun build command terminates with `NATIVE-BUILD-004`; its failure is retained and is not converted to BLOCKED or PASS.

## 当前宿主修复后的复核

宿主已经适配 `0.113.1` 的选择器作用域、商店同步器、奖励继续流程、宝箱回调和 `RunState.CreateForNewRun` 参数。构建脚本也支持 profile-bound 的 binary lock，并已用当前快照中的 CombatSolver `0.51.5` 与 RandomForeseer `0.15.2` 完成构建。旧的 `NATIVE-BUILD-004` 不再是当前编译结果。

新的 BaseLib native fixture 已进入实际 `BaseLibMain.Initialize`，随后在离线进程构造 `Godot.StringName` 时触发访问冲突。该运行保留为 `.build/runs/phase4-current-baselib-primary-r4/process.json` 的 `ProcessCrashed`，没有被升级为 native action 或 PASS。STS2-RitsuLib 仍然缺少精确 `compat/0.113.1` 目录，当前快照只提供 `compat/0.113.0`，所以 exact-variant 规则继续保留 `MOD-W003`。
