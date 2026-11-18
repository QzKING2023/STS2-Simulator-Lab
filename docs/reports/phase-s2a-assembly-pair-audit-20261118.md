# S2A / assembly-pair audit

Date: 2026-11-18 (Asia/Shanghai)
Scope: source/target assembly identity, exact compatibility variants, and preflight rule lineage for the `0.111.0` -> `0.113.1` bridge.

Canonical profile: sts2-0.113.1-workshop-snapshot-20261116-135113-s1-cv1, digest 20b5c68518fcacb855333c63aed072de16171e59fba829800788f6b975339067 (see docs/reports/phase1-canonical-input-profile-01131-s1.json). Older b2bbf9d... artifacts referenced below are retained as affected evidence and are not relabeled.

## Classification

**PARTIAL / fail-closed.** The pair identity and deterministic rule-set seam pass metadata checks. No production code change is required by this audit. A real target load remains unsupported until every required Mod has an exact `0.113.1` variant and a fresh runtime probe.

## Pair evidence

| Input | Evidence | Result |
| --- | --- | --- |
| historical game | `.build/pinned-inputs/sts2-0.111.0/release_info.json`; `sts2.dll` SHA-256 `0861BFA1DF347538D932F22D580E75420F08082792EB914E53B4882764ACDBE9`; commit `41cef1ea`; `main_assembly_hash=222455745` | historical source identity |
| active game | `.build/pinned-inputs/sts2-0.113.1/release_info.json`; `sts2.dll` SHA-256 `62ECBE91093E1FA862DE4329AAC865209DCB297804CAF0F0520D92D8C0B4A9C3`; commit `d09d48e5`; `main_assembly_hash=358281912` | canonical target identity |
| rule fixture | `tests/fixtures/stage3-assembly-rules.json` | source `0.111.0`, target `0.113.1`, two deterministic rules; digest round-trip PASS |
| typed guard | `src/SimulatorLab.Core/Mods/AssemblyProfileValidation.cs` | target pinned to `0.113.1` / `d09d48e5` / `358281912`; mismatched pair rejected |

The game files are managed PE assemblies with the same simple assembly name (`sts2`, version `0.1.0.0`) but different byte lengths and SHA-256 values. Assembly name equality therefore cannot substitute for build identity.

## Exact Mod variant audit

The frozen current snapshot `local-mods/workshop-snapshot-20261116-135113/3747602295` declares `compat/0.107.1`, `compat/0.111.0`, and `compat/0.113.0`; it has no `compat/0.113.1` directory. `compat-target.txt` values agree with those directory targets. The runtime DLL hashes are distinct:

- `0.111.0/STS2-RitsuLib.Runtime.dll`: `82AAAE03B873C285D44B56E8E2504FC07E03CE5BCB2C22D3F4DFCA46BB630AE2`
- `0.113.0/STS2-RitsuLib.Runtime.dll`: `439FBC197226E0AE2D4333A3481811176716021F2B46F8F67BBC0266948FDAAE`

This is evidence that a directory label or minimum game version cannot be treated as a target assembly identity. It does not establish card/value equivalence or permit aliasing `0.113.0` to `0.113.1`.

The profile-bound resolver and worker retain this stop as `UnsupportedVersion` / `MOD-W003` in `.build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json`. The worker created and unloaded its collectible load context but did not load the Mod assembly (`coreLoadedModAssembly=false`), so this is a preflight stop rather than runtime compatibility evidence.

## Audit result and risks

- **PASS:** source/target game metadata, profile binding, deterministic rule ordering/digest, and mismatch rejection.
- **PARTIAL:** rule fixture models API drift only; it is not proof that an actual assembly was rewritten or that native behavior is preserved.
- **UNSUPPORTED:** exact target variant for STS2-RitsuLib at `0.113.1`.
- **Risk:** promoting the `0.113.0` directory, a minimum-version hint, or historical `0.111.0` evidence would violate the exact-variant and append-only lineage rules.

## Reproduction

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
Get-Content -Raw .build/pinned-inputs/sts2-0.111.0/release_info.json
Get-Content -Raw .build/pinned-inputs/sts2-0.113.1/release_info.json
Get-ChildItem local-mods/workshop-snapshot-20261116-135113/3747602295/compat -Directory
Get-Content -Raw .build/runs/mod-worker-20261117-022138-119-de89d703b34a491bbef27682a897765e/run-manifest.json
```

Expected: all 219 Core checks pass; the exact-variant gap remains explicit and no preflight result is promoted to a flow/content gate.

## Follow-up

Acquire and lock an exact `0.113.1` RitsuLib variant (or document an explicit unsupported boundary), then run a new worker and native process with the S1 profile. Keep the current rule fixture as metadata evidence only.
