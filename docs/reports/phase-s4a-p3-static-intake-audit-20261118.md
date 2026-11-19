# S4A / P3MakotoMod@1.0.5 static intake and audit

Date: 2026-11-18 (Asia/Shanghai)

## Result

**PARTIAL (static intake), with an UNSUPPORTED profile-bound preflight stop.** The frozen `0.113.1` snapshot contains `P3MakotoMod@1.0.5` and its declared direct dependency. The package bytes, manifest identity, dependency closure, PE identity, and resource-level names are auditable. The canonical worker attempt cannot load the dependency closure because the exact `STS2-RitsuLib` `0.113.1` variant is absent (`MOD-W003`). No native action, lifecycle checkpoint, flow gate, content gate, or stability claim is made.

Static discovery success would not establish gameplay compatibility. In particular, a DLL/PCK inventory, constructor/type names, or managed worker discovery cannot substitute for a native `RunVictory`/`Death` and per-content lifecycle evidence.

## Canonical profile and input summary

| Field | Value |
|---|---|
| Canonical profile | `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1` |
| Profile digest | `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067` |
| Target game | `0.113.1`, commit `d09d48e5`, main assembly hash `358281912` |
| Snapshot | `workshop-snapshot-20261116-135113` |
| Snapshot content / manifest digest | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` / `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| Configuration | `public-beta;single-player;offline;phase-zero-current-workshop` |
| Collector | `mod-worker-discovery/v1` (profile producer `mod-worker-run/v1`) |
| Mod | Workshop `3837782508`, `P3MakotoMod`, manifest version `1.0.5` |
| Frozen files | 3 files, 619,942,849 bytes |

The immutable S1 profile is the canonical input for this audit. The older `phase0-canonical-input-profile-01131-current.json` and the P3 worker run below use the earlier `bb2bbf9d...` profile digest; they are retained as affected/lineage evidence and are not relabeled as S1 acceptance.

## Source-version evidence

| Evidence | Observation | Classification |
|---|---|---|
| `P3MakotoMod.json` `min_game_version` | `0.113.0` | **UNKNOWN / insufficient**: minimum-version hint is not source-version evidence under `GLOSSARY.md`. |
| `compat-target` / explicit target manifest | No P3 `compat-target` file or target field found in its 3-file package | **UNSUPPORTED** for source identity |
| PE assembly identity | `P3MakotoMod`, assembly version `1.0.0.0`, unsigned; no `0.111.0`, `0.113.0`, or `0.113.1` string in PE bytes | **UNKNOWN** source game version |
| Directory / Workshop version | `3837782508`, package `1.0.5` | Package identity only; cannot prove game source version |

Therefore the source game version is not proven. The package may be treated as an input with an unknown source identity only for a fail-closed preflight; it must not be inferred as `0.113.0` or `0.113.1` from the minimum version.

## Dependency closure and exact variants

The P3 manifest declares `STS2-RitsuLib >= 0.6.11`. The profile catalog resolves the expanded closure to:

`ATA_IronClad`, `BaseLib`, `BaseLibCompatibilityHelper`, `CombatSolver`, `CrossVersionCompat`, `intentgraph2`, `LieRenTVmod`, `MinionLib`, `MintySpire2`, `NecrobinderCardPortraits`, `NecrobinderOstyAnimMod`, `OrchisNecrobinderSkinMod`, `P3MakotoMod`, `QuickRestart`, `RandomForeseer`, `RestSiteFondleCursorMod`, `STS2-RitsuLib`.

For the P3-specific worker input, the requested execution closure is `P3MakotoMod -> STS2-RitsuLib`; missing dependency count is zero. The exact variant resolver observes `compat/0.107.1`, `compat/0.111.0`, and `compat/0.113.0` for RitsuLib, but no `compat/0.113.1`. The resolver is required to fail closed; a directory rename, minimum-version hint, or `0.113.0` fallback is not acceptable.

**Exact compatibility variant: UNSUPPORTED** (`SNAPSHOT-VARIANT-UNSUPPORTED`, worker stable code `MOD-W003`). RandomForeseer also lacks an exact `0.113.1` directory in the same snapshot and remains a closure-level follow-up risk, although it is not the direct P3 edge.

## Assembly and resource summary

| Artifact | Size | SHA-256 |
|---|---:|---|
| `P3MakotoMod.dll` | 105,008,640 | `9fc333e0946eb6de95eb91158108e269f3e71a2247aa96ca928802cce0b98322` |
| `P3MakotoMod.json` | 449 | `397bc015fad2e96a99ac411dcebc7b27d749b70b3ed0390fe273e68f727e21c1` |
| `P3MakotoMod.pck` | 514,933,760 | `27c2274a39784453be27d27ee16ecfe05ddb234427881644d21e7233b0600562` |

The managed PE has assembly identity `P3MakotoMod, Version=1.0.0.0`, unsigned. The package metadata declares gameplay impact, a PCK and DLL, and one direct dependency. The PCK contains Godot resources and scenes including `MakotoYukiMerchant`, `CardTrailMakotoYuki`, `CharSelectBgMakotoYuki`, potion/portrait/atlas resources, and `metadata/p3_makoto` strings. These are resource observations, not executed lifecycle evidence.

Static string/metadata discovery in the DLL indicates broad content families and integration points, including:

- character entry points (`MakotoCharacterPatch`, `P3RCharacterTypes`, `SelectCharacter`);
- persona definitions and generated families (`P3Persona*Definition`, `P3Persona*Card`, `P3Persona*Power`);
- card, power, potion, relic, event, enemy/intent, status and skill symbols;
- Makoto-specific pools, merchant/reward hooks, Persona switching, Theurgy and action-point/music/UI patches.

The profile-bound S4A static intake seam [`P3MakotoStaticIntake.cs`](../../src/SimulatorLab.Core/Mods/P3MakotoStaticIntake.cs) repeats this read-only metadata pass without loading the Mod and records 867 deterministic candidate units: 203 Card, 458 Power, 5 Relic, 3 Potion, 2 Event, and 196 Persona. It also records 3,855 deterministic `res://` resource path signals from the PCK. These are static discovery candidates only; they do not prove native registration identities, construction/activation/cleanup checkpoints, or interaction-contract evidence. Lifecycle status remains `Unrun` until a profile-bound worker can load the exact dependency closure and emit `mod-worker-discovery/v1` evidence.

## Evidence paths and observed stops

- Canonical profile: [`phase1-canonical-input-profile-01131-s1.json`](phase1-canonical-input-profile-01131-s1.json)
- Snapshot summary: [`phase0-current-mod-snapshot-01131.md`](phase0-current-mod-snapshot-01131.md)
- Snapshot manifest: [`local-mods/workshop-snapshot-20261116-135113.manifest.json`](../../local-mods/workshop-snapshot-20261116-135113.manifest.json)
- P3 package: `local-mods/workshop-snapshot-20261116-135113/3837782508/`
- Static intake fixture: [`tests/fixtures/p3-intake/p3-makoto-static-intake.json`](../../tests/fixtures/p3-intake/p3-makoto-static-intake.json)
- Static intake contract: [`src/SimulatorLab.Core/Mods/P3MakotoStaticIntake.cs`](../../src/SimulatorLab.Core/Mods/P3MakotoStaticIntake.cs)
- P3 worker input: [`.build/mod-worker-input-01131-p3.json`](../../.build/mod-worker-input-01131-p3.json)
- Affected worker stop: [`.build/runs/stage2-worker-01131-c0d6948507a84050913750449c4310fa/run-manifest.json`](../../.build/runs/stage2-worker-01131-c0d6948507a84050913750449c4310fa/run-manifest.json)
- Current S6A profile-bound stop: [`phase-s6a-p3-native-bootstrap-01131.md`](phase-s6a-p3-native-bootstrap-01131.md)
- Prior catalog/routing audit: [`phase-s3b-catalog-s3a-s3c-audit-20261118.md`](phase-s3b-catalog-s3a-s3c-audit-20261118.md)

The affected worker recorded `status=failed`, `coreLoadedModAssembly=false`, `modRegistrationCount=0`, `harmonyPatchCount=0`, `assemblyLoadContextUnloaded=true`, and `UnsupportedVersion / MOD-W003` before assembly load. It is valid stop evidence, not static content success.

## Reproduction commands

```powershell
Get-Content -Raw docs/reports/phase1-canonical-input-profile-01131-s1.json
Get-Content -Raw local-mods/workshop-snapshot-20261116-135113/3837782508/P3MakotoMod.json
Get-FileHash local-mods/workshop-snapshot-20261116-135113/3837782508/P3MakotoMod.dll -Algorithm SHA256
Get-ChildItem local-mods/workshop-snapshot-20261116-135113/3837782508 -Recurse -File
& .\tools\validation\verify-s3-catalog-lineage.ps1
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
```

For the historical/affected P3 worker reproduction:

```powershell
& .\tools\mod-worker\run-mod-worker.ps1 `
  -InputFile .build/mod-worker-input-01131-p3.json `
  -CanonicalProfilePath docs/reports/phase0-canonical-input-profile-01131-current.json
```

Expected stable stop: `MOD-W003|STS2-RitsuLib|blocking|no exact compatibility variant for 0.113.1`.

## Gate status and unknowns

| Gate / scope | Status | Reason |
|---|---|---|
| Static package intake | **PARTIAL** | Bytes, metadata, PE identity and resource signals captured. |
| Source-version evidence | **UNSUPPORTED / UNKNOWN** | No explicit source target; minimum version is insufficient. |
| Dependency preflight | **UNSUPPORTED** | Exact RitsuLib `0.113.1` variant absent; fail-closed stop. |
| Static content-unit inventory | **PARTIAL** | 867 deterministic PE metadata candidates and 3,855 PCK resource path signals are retained; loaded registration inventory and lifecycle matrix remain `Unrun`. |
| Flow gate | **UNSUPPORTED / Unrun** | No native process action or terminal. |
| Content gate | **UNSUPPORTED / Unrun** | No lifecycle evidence for any frozen P3 content unit. |
| Stability contract | **UNRUN** | No current-profile primary/repeat/replay/failure set. |

Open follow-up is to acquire or explicitly bridge an exact profile-bound `STS2-RitsuLib` `0.113.1` variant, prove P3 source identity from manifest/compat-target/assembly evidence, rerun the worker under the S1 profile, freeze the append-only content inventory, and only then begin native P3 slices. This report does not claim visible-policy compatibility, platform capability compatibility, flow compatibility, or complete content compatibility.
