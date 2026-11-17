# 阶段 3：`0.113.1` profile-bound compatibility preflight

## 状态

**PARTIAL**：独立 preflight 纵切片可验证通过；未建模语义保持 `Unsupported`，不进入 flow/content gate。

## Canonical input

- Profile: `docs/reports/phase0-canonical-input-profile-01131-current.json`
- Profile ID: `sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest: `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- Game: `0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Previous `0.111.0` inputs remain historical and are used only as the source side of fixture version pairs.

## 完成项

- `ModCompatibilityRuleTableV1`：profile-bound、稳定排序、digest 和七类规则（RenamedApi、MethodSignature、Field、ReturnType、NameLookup、HarmonyTarget、Override）。
- `AssemblyProfileTargetV1` / `AssemblyVersionPairV1` / `ModCompatibilityRuleSetV1`：校验精确 target/profile，并拒绝错误 source/target pair。
- `RepairedCopyCacheV1`：保留 source bytes，写出独立 repaired copy，记录 source/repaired SHA-256，报告可重放，缓存损坏和请求不匹配返回稳定 `CACHE-*` 错误。
- `ModCompatibilityRuleExecutorV1`：仅对 harmless UTF-8 synthetic fixture 执行显式 `RenamedApi` 替换；不解析、改写或重打包真实 assembly。
- harmless API drift synthetic fixture：`tests/fixtures/stage3-cache/harmless-api-drift.source`；原始 bytes hash 在修复前后不变。
- unsupported fixtures：旧 IL transpiler、foundation binding、resource/native extension、major gameplay change，均带稳定错误码、复现输入、证据路径和后续范围。

## Unsupported 分母

| Fixture | 稳定码 | 复现输入 | 证据路径 | 后续范围 |
| --- | --- | --- | --- | --- |
| legacy-il-transpiler | `PREFLIGHT-IL-001` | `tests/fixtures/preflight-unsupported/legacy-il-transpiler.json` | `.build/evidence/stage3/legacy-il-transpiler.json` | fresh target-build IL probe |
| foundation-binding | `PREFLIGHT-FOUNDATION-001` | `tests/fixtures/preflight-unsupported/foundation-binding.json` | `.build/evidence/stage3/foundation-binding.json` | shared foundation revalidation |
| resource-native-extension | `PREFLIGHT-RESOURCE-001` | `tests/fixtures/preflight-unsupported/resource-native-extension.json` | `.build/evidence/stage3/resource-native-extension.json` | isolated capability probe |
| major-gameplay-change | `PREFLIGHT-GAMEPLAY-001` | `tests/fixtures/preflight-unsupported/major-gameplay-change.json` | `.build/evidence/stage3/major-gameplay-change.json` | dedicated native/content slice |

每个 unsupported report 的 `SatisfiesFlowGate` 和 `SatisfiesContentGate` 都是 `false`；preflight 的 `Ready`/`Repaired` 结果也只表示接口层准备完成，不能伪装为 native `RunVictory`/`Death` 或 complete content compatibility。

真实 role-Mod fresh-process probe 仍为 `RuntimeFailure`，稳定码 `MOD-W003`，复现输入和证据保留在 `.build/runs/mod-worker-20261116-144305-349-0a2bef6ff62c4f308d217e212a11a4d1/run-manifest.json`。下一范围是补齐精确 `0.113.1` foundation variant 后重新运行该 probe；本阶段不把它改写为 PASS。

## 验证

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

结果：`PASS all 199 contract checks`；`git diff --check` 对已跟踪 diff 无输出，新增 fixture/core 文件由同一命令编译并执行契约检查。Core checks 可能出现 NU1900 网络漏洞源 warning，但不影响退出码和契约结果。

## 边界

未读取、复制、反编译、重打包或提交 CVC DLL、规则或 payload；没有修改本地游戏或 Workshop 二进制。未完成的 native fresh-process role-Mod probe 仍由阶段 2 的 `RuntimeFailure` 证据保留，不能被本阶段 preflight 晋级。
