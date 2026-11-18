# Phase 0 Workshop Snapshot (v0.113.1)

Captured UTC: 2026-11-16T08:23:33Z (local capture session)

## Result

**PASS** for immutable snapshot capture and inventory verification. The source Workshop tree was copied byte-for-byte into a new snapshot directory. The prior snapshots remain untouched. This report does not submit or package any game or Workshop binary; `local-mods/` is ignored by Git.

## Canonical snapshot identity

- Target game: `v0.113.1`
- Steam App ID: `2868840`
- Source root (read-only): `D:\SteamLibrary\steamapps\workshop\content\2868840`
- Snapshot directory: [`local-mods/workshop-snapshot-20261116-082333`](../../local-mods/workshop-snapshot-20261116-082333)
- Manifest: [`local-mods/workshop-snapshot-20261116-082333.manifest.json`](../../local-mods/workshop-snapshot-20261116-082333.manifest.json)
- Snapshot content SHA-256: `f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00`
- Manifest SHA-256: `f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449`
- Manifest-declared digest formula: `SHA256(UTF8(sorted relativePath|length|sha256 lines with trailing LF))`
- Inventory: 13 Workshop entries, 109 files, 151,572,170 bytes

## Inventory verification

A second read of the source and copied snapshot recomputed every file SHA-256. Results: source rows `109`, snapshot rows `109`, mismatches `0`. The recorded manifest digest and manifest SHA-256 are retained as the snapshot identity; the verifier intentionally does not invent a second aggregate-serialization implementation. This keeps the frozen identity tied to the captured manifest while still checking every input byte independently.

The existing `workshop-snapshot-20261106-163352` and `workshop-snapshot-20261110-230411-ryoshu-beta` directories and manifests were not overwritten. The new snapshot was created under a distinct timestamped name.

## Dependency closure

The manifest records the complete closure discovered from all parseable Workshop metadata. Sixteen Mod IDs are present and every declared edge resolves; `Missing=[]`.

- `BaseLib -> BaseLibCompatibilityHelper (>=0.0.0)`
- `MintySpire2 -> BaseLib (>=3.4.5)`
- `QuickRestart -> BaseLib (>=3.4.5)`
- `RandomForeseer -> STS2-RitsuLib (>=0.4.9)`
- `CombatSolver -> STS2-RitsuLib (>=0.6.11)`

The closure IDs are: `ATA_IronClad`, `BaseLib`, `BaseLibCompatibilityHelper`, `CombatSolver`, `CrossVersionCompat`, `LieRenTVmod`, `MinionLib`, `MintySpire2`, `NecrobinderCardPortraits`, `NecrobinderOstyAnimMod`, `OrchisNecrobinderSkinMod`, `QuickRestart`, `RandomForeseer`, `RestSiteFondleCursorMod`, `STS2-RitsuLib`, `intentgraph2`.

## Target-version observation

The snapshot is frozen for canonical target `v0.113.1`. Compatibility-directory inspection found no exact `0.113.1` directory in the captured packages; `STS2-RitsuLib` exposes `compat/0.113.0`, and `RandomForeseer` exposes `lib/0.15.2`, `lib/0.13.20`, and `lib/0.8.4`. This is a stable **UNSUPPORTED** input observation for exact-variant selection (`SNAPSHOT-VARIANT-UNSUPPORTED`, reproducible from the manifest and snapshot paths); it does not alter the byte snapshot or dependency closure.

## Reproduction

```powershell
$source = 'D:\SteamLibrary\steamapps\workshop\content\2868840'
$snapshot = 'D:\STS2-Simulator-Lab\local-mods\workshop-snapshot-20261116-082333'
$manifest = 'D:\STS2-Simulator-Lab\local-mods\workshop-snapshot-20261116-082333.manifest.json'
```

Run the checked-in verifier, which rechecks the live Workshop state, the source/snapshot inventory, every snapshot file hash, and the pinned game input lock:

```powershell
& .\tools\maintenance\verify-phase01-01131-freeze.ps1
```

Expected result is `109` rows, `151572170` bytes, content digest `f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00`, and manifest digest `f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449`.
