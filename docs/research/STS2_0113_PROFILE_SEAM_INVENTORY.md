# 0.113.0 Profile Seam Inventory

- Wayfinder map: [#23](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/23)
- Research ticket: [#25](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/25)
- Scope: identify local code and evidence seams bound to the frozen `0.111.0 / 41cef1ea` profile or the `workshop-snapshot-20261106-163352` snapshot, and decide the highest reusable seam for the `0.113.0` re-adaptation.
- Method: read-only search of tracked source, scripts, tests, and domain documents. No production code or historical evidence was changed.

## Findings

### 1. The existing canonical-input shape is the highest reusable seam

`CanonicalRunInputV1` already carries the fields the new profile needs: target game version, game commit, snapshot identity and digests, Mod identity, dependency closure, seed, worker identity, configuration, adapter, and collector ([`src/SimulatorLab.Core/RunEvidenceContract.cs:14-29`](../../src/SimulatorLab.Core/RunEvidenceContract.cs:14)). Its validator currently rejects every target except `0.111.0` and `GameBuildPin.Commit` ([`src/SimulatorLab.Core/RunEvidenceContract.cs:31-44`](../../src/SimulatorLab.Core/RunEvidenceContract.cs:31)).

The native slice driver already constructs a canonical object with the same fields and writes it into an input summary ([`tools/native-run/run-native-slice.ps1:120-132`](../../tools/native-run/run-native-slice.ps1:120)). The reusable seam is therefore the canonical-input/profile boundary, not each role adapter. The next implementation should inject one versioned profile into this boundary and make the existing validators consume it; it should not duplicate a new set of version constants in every runner.

### 2. The native build and run entry points hard-stop on the old game identity

- The Core game pin is fixed to version `v0.111.0`, commit `41cef1ea`, and main assembly hash `222455745` ([`src/SimulatorLab.Core/CombatProtocol.cs:5-10`](../../src/SimulatorLab.Core/CombatProtocol.cs:5)).
- The native builder checks the old game assembly SHA-256 and rejects any release other than `v0.111.0 / 41cef1ea` ([`tools/native-run/build-native-run.ps1:431-452`](../../tools/native-run/build-native-run.ps1:431)).
- The native slice runner defaults to the old snapshot, Mod version, snapshot digest, and game identity, and rejects a different snapshot or game manifest ([`tools/native-run/run-native-slice.ps1:8-23`](../../tools/native-run/run-native-slice.ps1:8)).
- The same runner emits `canonical-run-input/v1` with `0.111.0 / 41cef1ea` and embeds old Watcher Godot executable/PCK hashes ([`tools/native-run/run-native-slice.ps1:121-132,179-180,235-240`](../../tools/native-run/run-native-slice.ps1:121)).
- The native host header records the old version in its evidence payload ([`tools/native-run/Program.cs:361`](../../tools/native-run/Program.cs:361)).

**Affected evidence:** every M1 native run, repeat/replay comparison, run manifest, Watcher Godot probe, and native validation that uses these inputs. They need a new profile-bound run and targeted regression; old artifacts remain historical.

### 3. Mod catalog, dependency resolution, and adapter errors encode the old target

- `ModCatalogConstants.TargetGameVersion` defaults catalog parsing to `0.111.0`; `ModCatalogParser.Parse` propagates that default and emits `mod-catalog/v1` with the target in the catalog model ([`src/SimulatorLab.Core/Mods/ModCatalog.cs:9-12,40-52,98-100,137`](../../src/SimulatorLab.Core/Mods/ModCatalog.cs:9)).
- The standard adapter error for an unsupported variant tells callers to select an exact `0.111.0`-compatible directory ([`src/SimulatorLab.Core/Mods/ModAdapterErrors.cs:65-70`](../../src/SimulatorLab.Core/Mods/ModAdapterErrors.cs:65)).
- Existing checks assert the old snapshot, target version, RitsuLib variants, YukiMakoto variant, and dependency closure ([`tests/SimulatorLab.Core.Checks/Program.cs:313-340`](../../tests/SimulatorLab.Core.Checks/Program.cs:313)).

**Affected evidence:** the catalog digest, dependency graph, exact compatibility-variant selection, all static discovery reports, and all catalog contract checks. The new snapshot must be parsed from scratch; the old manifest cannot be relabeled.

### 4. Role/library adapters bind snapshot and compatibility identity independently

The stage adapters duplicate the same frozen identity instead of reading a shared profile:

- Ritsu/LexNinja2: constants for game, snapshot, and snapshot digest ([`src/SimulatorLab.Core/Mods/RitsuStage7.cs:9-15`](../../src/SimulatorLab.Core/Mods/RitsuStage7.cs:9)); fixed-input and exact `compat/0.111.0` checks ([`src/SimulatorLab.Core/Mods/RitsuStage7.cs:226-253`](../../src/SimulatorLab.Core/Mods/RitsuStage7.cs:226)).
- Watcher/BaseLib: constants and catalog input ([`src/SimulatorLab.Core/Mods/WatcherStage6.cs:15-17,217`](../../src/SimulatorLab.Core/Mods/WatcherStage6.cs:15)); fixed snapshot, target, probe, and worker-reference checks ([`src/SimulatorLab.Core/Mods/WatcherStage6.cs:330-380,478-482`](../../src/SimulatorLab.Core/Mods/WatcherStage6.cs:330)).
- Kaguya/BaseLib: constants and fixed catalog/probe checks ([`src/SimulatorLab.Core/Mods/KaguyaStage8.cs:17-19,202,322-386`](../../src/SimulatorLab.Core/Mods/KaguyaStage8.cs:17)).
- Shadowverse/Minion/Ritsu closure: constants, exact target, snapshot, and `compat/0.111.0` checks ([`src/SimulatorLab.Core/Mods/MinionStage9.cs:16-18,263,391-446`](../../src/SimulatorLab.Core/Mods/MinionStage9.cs:16)).
- Minion Stage 10 and its native loop also match the old identity; the affected file set is listed by the repository search in [`tools/mod-worker/MinionStage10Program.cs`](../../tools/mod-worker/MinionStage10Program.cs) and [`src/SimulatorLab.Core/Mods/MinionStage10.cs`](../../src/SimulatorLab.Core/Mods/MinionStage10.cs).

**Affected evidence:** all role-specific static closures, runtime probes, registration identities, content inventories, primary/repeat/replay/failure reports, and the fixed-roster matrix. A role may only reuse an old result as a comparison target after a new profile run proves the same boundary.

### 5. The Mod worker has its own fixed-snapshot gate and collector schemas

The worker hard-codes the snapshot leaf and `mod-worker-run/v1` schema ([`tools/mod-worker/Program.cs:11-13`](../../tools/mod-worker/Program.cs:11)). It parses the catalog with the old target and rejects a different target ([`tools/mod-worker/Program.cs:71-77`](../../tools/mod-worker/Program.cs:71)). It rejects any directory other than the old snapshot and checks the snapshot identity/digest ([`tools/mod-worker/Program.cs:180-202`](../../tools/mod-worker/Program.cs:180)). Discovery and run outputs identify `mod-worker-discovery/v1` and `mod-worker-run/v1` ([`tools/mod-worker/Program.cs:364-375,403-424`](../../tools/mod-worker/Program.cs:364)) and variant selection compares candidates against the old target ([`tools/mod-worker/Program.cs:470-496`](../../tools/mod-worker/Program.cs:470)).

**Affected evidence:** every worker discovery/run manifest, source selection decision, worker identity, and Mod catalog digest. A collector or schema identity change must be recorded in the new profile and makes prior worker evidence affected.

### 6. Legacy validation scripts are profile-specific, not generic entry points

The Eleanor/native validation kernel enforces the old game release and assembly hash, Ritsu `compat/0.111.0`, old Mod minimum version, and old input locks ([`tools/validation/run-v0111-offline-kernel.ps1:19-52,72`](../../tools/validation/run-v0111-offline-kernel.ps1:19)). It then repeats the old version/commit assertions for differential, battle replay, cross-turn, and run-loop evidence ([`tools/validation/run-v0111-offline-kernel.ps1:408-409,473-474,611-614,701-704,789-792`](../../tools/validation/run-v0111-offline-kernel.ps1:408)). The dedicated Eleanor script has the same old release, hash, Mod, and Ritsu variant checks ([`tools/validation/run-v0111-eleanor-v040.ps1:27-30,37-73`](../../tools/validation/run-v0111-eleanor-v040.ps1:27)).

These scripts should remain reproducible historical entry points. The re-adaptation needs a profile-aware successor or a parameterized entry point; changing the old script in place would blur the evidence boundary.

## Evidence impact map

| Boundary | Current seam | 0.113.0 impact | Treatment |
| --- | --- | --- | --- |
| Game identity | `GameBuildPin`, native build/run scripts | All native evidence is affected | New profile + full M1 regression; old artifacts remain append-only |
| Mod snapshot/catalog | `ModCatalogConstants`, worker fixed leaf, catalog tests | Catalog/dependency/content denominators change | New snapshot, manifest, digest, and fresh catalog |
| Shared foundation | Watcher/Ritsu/Kaguya/Minion stage constants and exact variants | Foundation probes and dependent acceptance are affected | Re-run foundation fixtures before role acceptance |
| Role content | Stage adapters and worker manifests | Registration identities and lifecycle matrices may change | Regenerate inventory; new identities start `Unrun` |
| Collector/adapter | `native-header/v1`, `canonical-run-input/v1`, `mod-worker-discovery/v1`, `mod-worker-run/v1`, adapter/collector fields | Any producer or schema change invalidates reuse | Bind producer identity and version to the profile |
| Legacy regression | v0111 validation scripts and fixture JSON | Old scripts are not evidence for 0.113.0 | Keep read-only; add profile-aware 0.1130 entry points |

## Highest reusable profile seam

Use the existing `CanonicalRunInputV1` + `RunEvidenceContract` boundary as the first profile seam:

1. Add a typed/versioned profile object that supplies game build/hash, snapshot and manifest digests, dependency closure, configuration, seeds, worker, adapter, and collector identities.
2. Pass that profile into `ModCatalogParser`, the Mod worker, native build/run scripts, and role adapters instead of changing each constant independently.
3. Keep old `v0111` scripts and evidence as immutable historical producers. New reports should carry the new profile digest and a fresh build/run manifest.
4. Only bump evidence schemas when the profile cannot be represented by the existing fields; a game version change alone should not force a schema rewrite.

## Unresolved questions for downstream tickets

- What exact `0.113.0` release/commit, main assembly hash, and Godot/Watcher input hashes are locally available?
- Do the new snapshot and exact compatibility directories contain updated BaseLib, RitsuLib, MinionLib, YukiMakoto, and role binaries, or do they require a human-provided capture?
- Should the profile be a checked-in JSON manifest, a typed Core record loaded by scripts, or a generated manifest referenced by both?
- Does `canonical-run-input/v1` remain structurally sufficient, or is a schema version needed to identify profile and producer lineage explicitly?
- Which role adapters can be parameterized generically, and which should remain separate because their content contracts differ?
- Which M1 regression subsets are affected by changed game APIs versus merely needing a new input identity?

## Conclusion

The repository already has the right conceptual boundary for versioned re-adaptation, but it is implemented as repeated constants and fixed-input checks. The highest-value planning decision is to make the canonical-input profile authoritative and keep old runners/evidence intact. Until the exact 0.113.0 input and new snapshot exist, implementation and role acceptance are blocked; seam inventory and profile contract decisions can proceed.
