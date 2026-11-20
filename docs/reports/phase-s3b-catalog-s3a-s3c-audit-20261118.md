# S3B catalog audit + S3A/S3C verification

Date: 2026-11-18 (Asia/Shanghai)

Canonical profile: `sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1`  
Profile digest: `20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067`

## Result

| Slice | Classification | Evidence |
| --- | --- | --- |
| S3B catalog / exact `0.113.1` variant | **UNSUPPORTED** | Current RitsuLib catalog exposes only `0.107.1`, `0.111.0`, and `0.113.0`; resolver must fail closed for `0.113.1`. |
| S3A source/repaired digest and cache provenance | **PASS (fixture contract), PARTIAL (real assembly)** | The independent harmless API fixture has a matching source digest, declared repaired digest, stable `PREFLIGHT-REPAIRED-001`, and continuation flag. Real Mod assembly rewriting remains untested. |
| S3C worker/native lineage | **PASS (schema/lineage), RUNTIME_FAILURE/PARTIAL (native execution)** | Current profile and producer identities are present in the profile and Core checks. Retained worker evidence uses the older `bb2bbf9d…` profile; current native probe r4 crashes in Godot interop before an action. |

## S3B exact catalog evidence

The frozen snapshot directory `local-mods/workshop-snapshot-20261116-135113/3747602295/compat` contains:

* `0.107.1/compat-target.txt`
* `0.111.0/compat-target.txt`
* `0.113.0/compat-target.txt`

There is no `0.113.1` directory or target marker. The variant manifest records distinct runtime assembly digests for `0.111.0` (`82aa…30ae`) and `0.113.0` (`439f…fdae`); a directory/minimum-version alias would therefore be unsafe. The profile-bound resolver diagnostics remain `UnsupportedVersion` for `STS2-RitsuLib` and `RandomForeseer`, and no unsupported variant is promoted.

The retained worker run [`run-manifest.json`](../../.build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json) records `MOD-W003`, `coreLoadedModAssembly=false`, and `assemblyLoadContextUnloaded=true`. It is useful stop evidence, but its profile digest is the historical `bb2bbf9d…`; it is not current-profile acceptance.

## S3A source/repaired provenance

The independent fixture [`harmless-api-drift.json`](../../tests/fixtures/preflight-harmless/harmless-api-drift.json) binds source version `0.111.0`, target `0.113.1`, rule `fixture-renamed-api`, source digest `76686438…672bc`, repaired digest `c9ea351c…f031f`, and stable code `PREFLIGHT-REPAIRED-001`. The source bytes remain in [`harmless-api-drift.source`](../../tests/fixtures/stage3-cache/harmless-api-drift.source). The Core cache checks also verify deterministic replay, label-mismatch rejection, and preservation of original bytes.

This proves the clean-room/cache contract for the synthetic fixture only. A real assembly repair and subsequent native load remain **Unrun**.

## S3C worker/native lineage

The active profile declares producers `game-input/v0.113.1`, `workshop-snapshot/v1`, `mod-worker-run/v1`, `native-run/v1`, and `native-run-collector/v1`. The Core contract run below passed profile, catalog, resolver, adapter, and lineage checks (221 checks). The current native probe evidence in [`phase-s2b-native-runtime-audit-20261118.md`](phase-s2b-native-runtime-audit-20261118.md) remains a runtime failure: r4 exits `0xC0000005` during Godot `StringName` initialization before dispatching an action. No flow, content, or stability gate is satisfied.

The routing seam is fail-closed: profile-bound workers require a preflight report, validate the repaired-copy recovery pointer and digest, and substitute repaired bytes for the uniquely matching approved source assembly before discovery. `run-native-slice.ps1` accepts `-RepairedCopyPath`, verifies the preflight Mod ID and repaired digest, stages the copy into the fresh run directory, and passes it to the native resolver. The typed native profile loader and standalone audit script recompute the canonical profile digest and check snapshot content/manifest digests. These checks establish routing and lineage. Runtime compatibility still requires fresh native evidence beyond the synthetic repair and retained Godot crash.

## Reproduction

```powershell
& .\tools\validation\verify-s3-catalog-lineage.ps1
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
```

Observed:

* `verify-s3-catalog-lineage.ps1`: `PASS`; exact target absent, source/repaired provenance valid, profile and snapshot digests recomputed.
* Core checks: `PASS all 223 contract checks` (NuGet audit metadata warning only; no check failure).

## Blocked / Unrun

* **Blocked / UNSUPPORTED:** acquire and lock an exact `STS2-RitsuLib` `0.113.1` variant (and any dependent exact variants).
* **Unrun:** real assembly repair, repaired-copy native load, and fresh current-profile worker/native action after the exact variant is available.
* **Runtime failure:** current native process does not reach an action because Godot interop crashes during initialization.
