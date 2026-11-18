# 阶段 2：0.113.1 native / Mod worker / evidence manifest

日期：2026-11-16

Canonical profile：[phase0-canonical-input-profile-01131-current.json](phase0-canonical-input-profile-01131-current.json)

本阶段把 `native build/run`、独立 Mod worker 和四路径 evidence manifest 绑定到 `sts2-0.113.1-workshop-snapshot-20261116-135113`。绑定字段包括 profile ID/digest、`d09d48e5`、main assembly hash `358281912`、snapshot content/manifest digest、依赖闭包、worker、adapter、collector 和 seed。旧 `0.111.0` 输入仍由历史脚本保留，未改名为当前证据。Native host 在 build 阶段失败，所以四路径 contract 没有伪造 primary/repeat/replay 结果；failure control 现在只接受 `RuntimeFailure` 或 `EnvironmentBlocked`。

## 可验证结果

| Slice | 状态 | 稳定码 | 证据 |
| --- | --- | --- | --- |
| Native build against 0.113.1 | `RuntimeFailure` | `NATIVE-BUILD-004` | `.build/native-build/.staging-stage2-current-01131-final-0ca3d556916046a0bc955593f3a009e9/run-manifest.json` |
| Native primary/repeat/replay/failure contract | `RuntimeFailure` (build prerequisite) | `NATIVE-BUILD-004` | 同一 native build failure manifest；四路径 launcher 已改为要求 `RuntimeFailure`/`EnvironmentBlocked` failure stop |
| Mod worker `P3MakotoMod` | `RuntimeFailure` | `MOD-W003` | `.build/runs/mod-worker-20261116-144305-349-0a2bef6ff62c4f308d217e212a11a4d1/run-manifest.json` |
| Historical Eleanor 0.111.0 command | `UNSUPPORTED` | `HISTORICAL-INPUT-MISSING` | `.build/runs/stage2-historical-0111-fb904c2d9ec54be298d1c221b71fbc97/verification.json` |

Native failure是旧 host source 针对 0.113.1 API 的编译不兼容：`MerchantRoom` inventory、`MerchantEntry` purchase wrapper、`CardSelectCmd` selector、`RunState` seed 参数和若干 `void`/`Task` 签名。构建脚本仍写出 profile lineage、reproduction input、稳定错误码和 `run.log`。

Worker failure来自当前 profile 没有 `STS2-RitsuLib` 的精确 `0.113.1` compatibility variant。manifest 保留完整 profile lineage、本次输入 digest、依赖闭包、稳定错误码和证据路径；没有把 `0.111.0` variant 回退成成功。

历史命令使用冻结的 `0.111.0 / 41cef1ea` game path 和 CombatSolver source 执行到输入检查。仓库缺少旧 Eleanor pinned input lock，因此保留为 `UNSUPPORTED`，不影响当前 `0.113.1` profile。

## 验证命令

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore -- --validate-evidence-manifest
dotnet build tools/mod-worker/ModWorker.csproj -c Release --no-restore
pwsh -NoProfile -File tools/validation/TestModWorker.ps1
pwsh -NoProfile -File tools/native-run/build-native-run.ps1 -GamePath .build/pinned-inputs/sts2-0.113.1 -HostSource .build/diag/downfall-native-run -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json -DryRun
pwsh -NoProfile -File tools/native-run/run-native-contract.ps1 -BuildManifest <profile-bound-build-manifest> -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
git diff --check
```

结果：Core checks `PASS all 182 contract checks`；evidence lineage checks 全部 PASS；Mod worker checks PASS；native dry-run PASS；native actual build 和当前 worker slice 按上表稳定分类。
