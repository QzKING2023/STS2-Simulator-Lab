# S2B / native runtime audit

Date: 2026-11-18 (Asia/Shanghai)
Scope: current `0.113.1` native build/run evidence, Godot initialization, process crashes, and stable runtime classifications.

Canonical profile: sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1, digest 20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067. The older b2bbf9d... build artifacts are retained as affected evidence; they do not establish current-profile runtime success.

## Classification

**RUNTIME_FAILURE / PARTIAL.** The retained phase4 build manifests bind the older `bb2bbf9d...` profile and the `0.113.1` game assembly; they are affected evidence, not current-profile acceptance. Fresh process execution in those runs does not reach a real action, terminal, or cleanup boundary. Earlier failure artifacts remain retained and are not overwritten by later attempts.

## Current profile and build identity

The retained native build manifests under `.build/native-build/phase4-current-probe-r1` through `r5` record:

- game `v0.113.1`, commit `d09d48e5`, numeric main assembly hash `358281912`;
- `sts2.dll` SHA-256 `62ECBE91093E1FA862DE4329AAC865209DCB297804CAF0F0520D92D8C0B4A9C3`;
- profile `sts2-0.113.1-workshop-snapshot-20261116-135113`, digest `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`;
- profile-bound build schema `native-build/v2` and current toolchain `10.0.201`.

The build step itself can pass. This does not imply that a Mod initializer or Godot-native process can run.

## Fresh-process failure sequence

| Run | Stop | Evidence | Interpretation |
| --- | --- | --- | --- |
| `phase4-current-baselib-primary` (r1) | `EngineError`, `RUN-E-ENGINE`, exit `1` | `result.json`, `process.json` | `AssemblyResolver.VerifyGame()` reported `Game hash changed`; no action dispatched |
| `phase4-current-baselib-primary-r2` | `EngineError`, `RUN-E-ENGINE`, exit `1` | same files | profile-bound build manifest was missing; no action dispatched |
| `phase4-current-baselib-primary-r3` | `EngineError`, `RUN-E-ENGINE`, exit `1` | same files | Harmony `ArgumentNullException (key)` while installing `NativeMerchant`; no action dispatched |
| `phase4-current-baselib-primary-r4` | `ProcessCrashed`, `RUN-E-PROCESS`, exit `-1073741819` (`0xC0000005`) | [`process.json`](../../.build/runs/phase4-current-baselib-primary-r4/process.json), [`run-manifest.json`](../../.build/runs/phase4-current-baselib-primary-r4/run-manifest.json), `stderr.log` | Godot `StringName` native interop access violation during `BaseLib.BaseLibMain.Initialize()`; `result.json` absent |

The r4 stack reaches `Godot.NativeInterop.NativeFuncs.godotsharp_string_new_with_utf16_chars` -> `Godot.StringName` -> `Godot.Logger..cctor` -> `BaseLibMain.Initialize`. Console trace stops after bootstrap initialization; `trace.jsonl` is empty. `coreLoadedModAssembly` and lifecycle cleanup cannot be inferred from this crash. The crash is evidence for the affected run input only.

The three earlier failures are useful diagnostics for the build/run seam but are not successful runtime evidence. The r4 crash is the current strongest blocker because the process fails inside Godot-native initialization after the host has passed profile binding.

## Related runtime stops

- STS2-RitsuLib worker: `RuntimeFailure / MOD-W003` for missing exact `0.113.1` variant; collectible ALC unload is observed, Mod assembly load is false.
- CombatSolver + RandomForeseer combination: `RuntimeFailure / NATIVE-BUILD-004`; build failed before launcher in `.build/runs/phase4-combat-solver-randomforeseer-01131/evidence.json`.
- Watcher current profile: repeated `Unsupported / MOD-010` because Watcher is absent from the canonical `0.113.1` snapshot; historical `0.111.0` native evidence is not reusable.
- Historical crashpad diagnosis (`.build/diag/crashpad-20261110/crashpad-summary.json`) is a separate `0.111.0` Godot/Sentry collector failure. The per-worker Sentry override fixed that historical route, but it is not evidence that the current `0.113.1` BaseLib crash is fixed.

## Audit result and risks

- **PASS:** current build manifests and run manifests carry profile/game identity and stable failure evidence.
- **RUNTIME_FAILURE:** current native process crashes before action; no flow gate, content gate, or stability gate can pass.
- **Risk:** treating `EngineError`, `ProcessCrashed`, or a complete bootstrap trace as a native action would create a false compatibility claim. The `0xC0000005` points to Godot interop initialization, not a card/gameplay mismatch, but root-cause isolation still needs a controlled runtime experiment.
- **Risk:** historical Sentry/Crashpad remediation must not be applied as proof for this distinct current crash without a fresh process and matching profile.

## Reproduction commands

```powershell
# Re-run profile/build contract checks
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore

# Inspect current run classifications
Get-Content -Raw .build/runs/phase4-current-baselib-primary-r4/process.json
Get-Content -Raw .build/runs/phase4-current-baselib-primary-r4/run-manifest.json
Get-Content -Raw .build/runs/phase4-current-baselib-primary-r4/stderr.log

# Fresh run (use a new output directory; do not overwrite retained evidence)
& .\tools\native-run\run-native-slice.ps1 `
  -BuildManifest .build/native-build/phase4-current-probe-r4/build-manifest.json `
  -OutputDirectory .build/runs/<new-run> -RunKind primary `
  -Scenario foundation-fixture -Seed PHASE4-CURRENT-BASELIB
```

Expected: Core checks pass; the retained r4 run remains `RuntimeFailure / RUN-E-PROCESS`; any new run must receive a new output directory and profile-bound manifest.

## Follow-up

1. Reproduce the BaseLib initializer crash in a minimal host with the same `sts2.dll`, `GodotSharp.dll`, and profile-bound native libraries.
2. Compare Godot native library load order and `Godot.Logger` construction before/after BaseLib initialization; capture a process dump or equivalent native diagnostic.
3. Only after a fresh process survives initialization, add one real action and verify cleanup/ALC teardown. Keep all intermediate crash evidence append-only.
