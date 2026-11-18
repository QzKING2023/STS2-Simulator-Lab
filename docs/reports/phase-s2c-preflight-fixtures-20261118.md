# S2C / CV-2 replayable preflight fixtures

日期：2026-11-18（Asia/Shanghai）
Canonical profile：`sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1`  ���digest `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067`

## 结论

**PASS（fixture/classifier contract）；runtime scope remains explicit.** The harmless API-drift fixture is replayable and classified `Repaired`; legacy IL, foundation binding, resource/native extension, and major gameplay change are replayable `Unsupported` stops. `Ready` and `Repaired` are the only outcomes that can continue to a runner. No fixture promotes preflight to a flow, content, or stability gate.

## Input summary and evidence

| Case | Outcome | Stable evidence |
| --- | --- | --- |
| `preflight-harmless/harmless-api-drift.json` | `Repaired` | source/repaired digests and expected output in the fixture; `CleanRoomRuleExecutor` UTF-8 seam |
| `preflight-unsupported/legacy-il-transpiler.json` | `Unsupported` | `PREFLIGHT-IL-001`, replay input, evidence path and follow-up scope |
| `preflight-unsupported/foundation-binding.json` | `Unsupported` | `PREFLIGHT-FOUNDATION-001`, replay input, evidence path and follow-up scope |
| `preflight-unsupported/resource-native-extension.json` | `Unsupported` | `PREFLIGHT-RESOURCE-001`, replay input, evidence path and follow-up scope |
| `preflight-unsupported/major-gameplay-change.json` | `Unsupported` | `PREFLIGHT-GAMEPLAY-001`, replay input, evidence path and follow-up scope |
| `preflight-unsupported/missing-rule.json` | `Unsupported` | `PREFLIGHT-RULE-001`, replay input, evidence path and follow-up scope |
| `preflight-stops/runtime-failure.json` | `RuntimeFailure` | `PREFLIGHT-RUNTIME-001`, replay input, evidence path and follow-up scope |
| `preflight-stops/blocked.json` | `Blocked` | `PREFLIGHT-BLOCKED-001`, replay input, evidence path and follow-up scope |

The fixture metadata is append-only and contains source/target versions, expected outcome, `canContinue`, stable code, reproduction input, evidence path, and follow-up scope. CVC was used only as a black-box behavioral reference; no CVC implementation, payload, or rule file is copied into the repository.

## Classifier contract

`ModCompatibilityClassifierV1` validates a report against the canonical profile before allowing continuation. Null report/profile, invalid successful reports, and unknown enum values fail closed. `Unsupported`, `RuntimeFailure`, and `Blocked` retain their stable stop evidence. `SatisfiesFlowGate` and `SatisfiesContentGate` remain false for every preflight report.

## Reproduction

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

Observed: `PASS all 220 contract checks`; `git diff --check` exits 0 (repository line-ending warnings only). The fixture matrix has no `Unrun` or unexplained failure; `Blocked` and `RuntimeFailure` are explicit replayable stops. Native loading remains separately classified by the S2B audit as `RUNTIME_FAILURE / PARTIAL` and is not inferred from these Core fixtures.

## Follow-up

Use the registry and classifier only after an exact target variant and a fresh-process runtime probe are available. A repaired copy must preserve the original bytes and carry source/repaired digests; a successful preflight still requires independent native flow, content, and stability evidence.