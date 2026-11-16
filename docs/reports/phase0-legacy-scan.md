# Phase 0 legacy `0.111.0` scan

- Date: 2026-11-16 (Asia/Shanghai)
- Canonical target: `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Scope: active source and runner entry points under `src/`, `tools/`, and `tests/`; historical evidence under `docs/`, `.build/`, and the retained `run-v0111-*` validation route.
- Method: `rg -n '0\\.111\\.0|v0\\.111\\.0|111\\.0'` followed by call-site inspection for resolver, catalog, adapter, worker, native-run, and validation entry points.

## Result

The scan found both intentional historical producers and active paths still bound to the old profile. No old string was renamed or reused as `0.113.1` evidence. Existing old snapshots and reports remain append-only historical/affected evidence.

## Historical entry points (retain and label)

| Path | Evidence | Classification |
|---|---|---|
| `src/SimulatorLab.Core/Mods/DependencyResolver.cs` | `Resolve(catalog, requestedModIds?)` delegates to `TargetGameVersion`; comments identify the overload as historical. | Historical compatibility producer. New runs must call the explicit `targetGameVersion` overload. |
| `src/SimulatorLab.Core/Mods/ModAdapterConverter.cs` | `Convert(document, registry?)` delegates to `ModAdapterConstants.TargetGameVersion`; comments identify the overload as historical. | Historical adapter producer. New runs must call `ConvertForTarget`. |
| `tools/validation/run-v0111-offline-kernel.ps1`, `tools/validation/run-v0111-eleanor-v040.ps1`, and their `Test*` scripts | Explicit `v0.111.0/41cef1ea` and old snapshot/hash guards. | Historical replay/validation route; do not retarget in place. |
| `tests/fixtures/stage-one-cases.json`, `tests/fixtures/mods/*.json`, old stage reports and `.build` evidence | Fixture and evidence identities are tied to the old profile. | Historical/affected evidence only. |

## Active entry points with old-profile pins

These paths are reachable from current production-style runners or Core checks and therefore remain active migration seams:

- `src/SimulatorLab.Core/CombatProtocol.cs:7-9` (`GameBuildPin`) still defines `v0.111.0/41cef1ea/222455745`; `CombatCaptureValidator`, vanilla adapters, and native differential code consume it.
- `src/SimulatorLab.Core/RunEvidenceContract.cs` defaults `CanonicalRunInputV1` and its validator to the old profile; this can reject or mislabel a `0.113.1` run when a profile is not supplied.
- `src/SimulatorLab.Core/RunMeasurementContract.cs` validates measurements only against `0.111.0` and `GameBuildPin.Commit`.
- `src/SimulatorLab.Core/RunProgressProtocol.cs` hardcodes the old build in `ValidateIdentity` and its error text.
- `src/SimulatorLab.Core/Mods/ModCatalog.cs:9` (`ModCatalogConstants.TargetGameVersion`) defaults parsing to `0.111.0`; `tools/mods/Program.cs`, Core checks, and worker paths use the default.
- `src/SimulatorLab.Core/Mods/KaguyaStage8.cs`, `MinionStage9.cs`, `MinionStage10.cs`, `RitsuStage7.cs`, and `WatcherStage6.cs` retain old target/snapshot constants and call the legacy resolver/adapter overloads. These are old stage producers, but their public methods are still callable from current code and must be profile-bound before fresh `0.113.1` evidence.
- `tools/mod-worker/Program.cs` passes `ModCatalogConstants.TargetGameVersion` and calls the resolver legacy overload; its error contract still says “exactly 0.111.0”.
- `tools/mod-worker/MinionStage10Program.cs` emits `compat/0.111.0` in its manifest.
- `tools/native-run/build-native-run.ps1`, `run-native-slice.ps1`, `run-native-contract.ps1`, `Program.cs`, `MinionNativeModLoop.cs`, `NativeFoundationModLoop.cs`, and `VanillaCombatRootAdapter.cs` hardcode old game/snapshot/variant identities. They are active runner seams even when invoked for a bounded slice.
- `tools/performance/CoreForkBenchmark/Program.cs` emits old game provenance and measurement metadata; treat its existing output as historical until parameterized by a canonical profile.

## Tests and expected interpretation

`tests/SimulatorLab.Core.Checks/Program.cs` intentionally contains both old fixture assertions and a new explicit `CanonicalInputProfileV1` for `0.113.1` (`ProfileId=sts2-0.113.1-cvc-20261116`). The old assertions exercise retained historical behavior; the profile-bound assertions are the active migration seam. They must not be collapsed into one version pin.

## Follow-up boundary

For phase zero, the scan is complete and there are no unclassified `0.111.0` occurrences in the inspected active paths. Before accepting fresh `0.113.1` run evidence, migrate the active seams above to consume `CanonicalInputProfileV1` (or an equivalent explicit target) and keep the historical overloads/scripts read-only. Existing `0.111.0` evidence remains `historical` or `affected`, never canonical for `0.113.1`.
