# Phase 0 canonical input profile report

Date: 2026-11-16 (Asia/Shanghai)
Target: STS2 `v0.113.1`, commit `d09d48e5`, main assembly hash `358281912`

## Final classification

**CLOSED FOR FROZEN INPUT** (`SNAPSHOT-VARIANT-UNSUPPORTED`). The real `v0.113.1` game identity, the minimal local game input pin, Workshop snapshot, dependency closure, seeds, configuration, adapter, collector, profile digest, and Core checks are complete and reproducible. The captured Workshop packages do not contain an exact `0.113.1` compatibility directory, so exact-variant selection remains an explicit `UNSUPPORTED` input classification. It is a scoped handoff boundary for the re-adaptation phase, not an open `BLOCKED` item.

## Accepted inputs

| Boundary | Result | Evidence |
|---|---|---|
| Game release/commit/hash/Steam BuildID | PASS | [phase0-release-verification.md](phase0-release-verification.md) |
| Minimal real-game input pin | PASS | [phase0-1-01131-freeze.md](phase0-1-01131-freeze.md); ignored `.build/pinned-inputs/sts2-0.113.1/input-lock.json` |
| Workshop byte snapshot and stable digest | PASS | [phase0-workshop-snapshot.md](phase0-workshop-snapshot.md); local manifest `local-mods/workshop-snapshot-20261116-082333.manifest.json` |
| Dependency closure | PASS | [phase0-snapshot-manifest.json](phase0-snapshot-manifest.json), 16 resolved IDs, 5 edges, `Missing=[]` |
| Phase 1 static input audit | CLOSED | [phase1-01131-input-audit.md](phase1-01131-input-audit.md), 16 logical IDs, exact-variant gap explicitly classified |
| Canonical profile schema and digest | PASS | [phase0-canonical-input-profile.json](phase0-canonical-input-profile.json), digest `bbb769e85975199c81b162d6ddfe058047ad62bd89103d2070ff2a90003efa05` |
| Profile public validation | PASS | [phase0-baseline.md](phase0-baseline.md); `.build/phase0-profile-validation.log`, `errors=0` |
| Core checks | PASS | [phase0-baseline.md](phase0-baseline.md); `.build/phase0-core-baseline.log`, exit `0`, 178 checks |
| Historical input lineage | PASS | [phase0-legacy-scan.md](phase0-legacy-scan.md) |

## Canonical profile identity

- Profile ID: `sts2-0.113.1-workshop-20261116-082333`
- Profile digest: `bbb769e85975199c81b162d6ddfe058047ad62bd89103d2070ff2a90003efa05`
- Release info SHA-256: `8157f563549c40a03ac60487954b3d3fd6c1177a089d0d4097105d525e776ae6`
- `sts2.dll` SHA-256: `62ecbe91093e1fa862de4329aac865209dcb297804caf0f0520d92d8c0b4a9c3`
- Snapshot content SHA-256: `f2c14e17851f071d5fef66f4abfb89384a97419f6d7b8c53a9110dc194665b00`
- Snapshot manifest SHA-256: `f771ed47b78ffa2a4aa19f5e20f905aabe7dd9c0f450a32175eb02d4066e0449`
- Steam AppID / BuildID: `2868840 / 26660232`
- Configuration: `public-beta;single-player;offline;phase-zero`
- Seeds: `STS2-01131-PHASE0-PRIMARY`, `STS2-01131-PHASE0-REPEAT`
- Producers: `game-input/v0.113.1`, `workshop-snapshot/v1`, `mod-worker-run/v1`, `native-run/v1`, `native-run-collector/v1`

Steam BuildID and the `sts2.dll` SHA-256 are recorded in the release verification report as local game provenance. The v1 profile schema binds the release-info digest and numeric main assembly hash; those additional installation facts remain external evidence and are not copied into the repository.

## Closed unsupported input

- Stable code: `SNAPSHOT-VARIANT-UNSUPPORTED`
- Classification: `UNSUPPORTED`
- Reproduction input: `local-mods/workshop-snapshot-20261116-082333.manifest.json` and the captured snapshot directory.
- Evidence: [phase0-workshop-snapshot.md](phase0-workshop-snapshot.md), which records the absent exact `0.113.1` directory and the observed `STS2-RitsuLib compat/0.113.0` variant.
- Scope: exact compatibility-variant selection and dependent fresh runtime evidence remain outside this input-freeze slice; the immutable game pin, Workshop snapshot, and profile remain valid for the next re-adaptation phase.

## Evidence lineage

The old `0.111.0 / 41cef1ea` snapshot and run evidence remain `historical` or `affected`. The stale `0.113.0` handoff remains historical planning evidence. None was renamed, overwritten, or reused as `0.113.1` acceptance. Existing snapshots were left intact; the new snapshot uses a distinct timestamped ID.

## Reproduction commands

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
git diff --check
```

Snapshot and game-input reproduction are documented in [phase0-workshop-snapshot.md](phase0-workshop-snapshot.md) and [phase0-1-01131-freeze.md](phase0-1-01131-freeze.md). The profile can be loaded and validated from [phase0-canonical-input-profile.json](phase0-canonical-input-profile.json).
