# S5A / CV-5 BaseLib foundation

## Classification

`RUNTIME_FAILURE` for the native BaseLib lifecycle under the canonical `0.113.1` profile. Registration evidence passes. Initialization is entered but does not complete. The minimum action and cleanup boundaries remain unobserved. The controlled failure path is evidenced by a process crash with no result or terminal.

## Canonical input

- Game `0.113.1`, commit `d09d48e5`, main assembly hash `358281912`
- Profile `sts2-0.113.1-workshop-snapshot-20261116-135113`
- Profile digest `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- Snapshot content / manifest `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65`
- Input digest `b3e39ba9171ce409c32ef45bc07983786cc7277959af6a0b8f570859ab49805a`

## Lifecycle matrix

| Capability | Status | Evidence |
| --- | --- | --- |
| BaseLib manifest registration | `PASS` | `.build/runs/mod-worker-20261117-022135-391-f719390cba85413296c4637f01e9dd36/run-manifest.json` |
| BaseLib and BaseLibCompatibilityHelper native registration | `PASS` | Native stderr records both assemblies associated with their Mods |
| BaseLibCompatibilityHelper dependency and assembly selection | `PASS` | Same worker manifest and `.build/phase4-current-baselib-config.json` |
| `BaseLibMain.Initialize` entry | `PARTIAL` | `.build/runs/phase4-current-baselib-primary-r4/stderr.log` contains the initializer stack |
| Initialization completion | `RUNTIME_FAILURE` | Godot `StringName` access violation before `result.json` |
| Minimum BaseLib action | `RUNTIME_FAILURE` | No action result or trace was emitted |
| Cleanup | `UNOBSERVED` | Process crashed before cleanup evidence |
| Failure path | `PASS` | `.build/runs/phase4-current-baselib-primary-r4/process.json`, raw exit `-1073741819` (`0xC0000005`), no false terminal |

The native stack reaches `Godot.NativeInterop.NativeFuncs.godotsharp_string_new_with_utf16_chars` through `Godot.StringName`, `Godot.Logger`, and `BaseLib.BaseLibMain.Initialize`. This is retained as `RUN-E-PROCESS` and is not promoted to native action or cleanup success.

## Evidence and reproduction

Machine-readable evidence is [`baselib-stage5-evidence.json`](../../.build/evidence/phase5a/baselib-stage5-evidence.json). The public evidence model is [`BaseLibStage5.cs`](../../src/SimulatorLab.Core/Mods/BaseLibStage5.cs), with retained-input checks in [`BaseLibStage5Checks.cs`](../../tests/SimulatorLab.Core.Checks/BaseLibStage5Checks.cs).

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore -- --write-baselib-evidence
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

Fresh reproduction must use a new output directory and the profile-bound build manifest.

```powershell
& .\tools\native-run\run-native-slice.ps1 `
  -BuildManifest .build/native-build/phase4-current-probe-r4/build-manifest.json `
  -OutputDirectory .build/runs/<new-run> -RunKind primary `
  -Scenario foundation-fixture -Seed PHASE4-CURRENT-BASELIB
```

## Follow-up

Repair or isolate the Godot native initialization seam, then rerun a fresh process that observes one BaseLib minimum action and complete cleanup. Existing crash evidence remains append-only.
