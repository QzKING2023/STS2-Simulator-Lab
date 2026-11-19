# Phase 5B: RitsuLib foundation on the `0.113.1` profile

> This exact-directory stop predates the profile-bound runtime compatibility evidence in [`mod-runtime-compatibility-01131.md`](mod-runtime-compatibility-01131.md). Keep it for lineage, but do not use it as a current blocker when the evidence file validates.

## Classification

**UNSUPPORTED for the exact current variant**. The canonical `0.113.1` snapshot contains RitsuLib `0.6.14` with `compat/0.107.1`, `compat/0.111.0`, and `compat/0.113.0`. It has no `compat/0.113.1` directory. The foundation seam therefore stops before claiming hook invocation, registration, persistence, or native cleanup for the current profile.

Stable code `SNAPSHOT-VARIANT-UNSUPPORTED`.

The historical `0.111.0` row remains in the evidence matrix with its original assembly hashes. The `0.113.0` row remains a distinct runtime input and is not promoted through the `0.113.1` profile.

## Canonical input

| Field | Value |
| --- | --- |
| Profile | `sts2-0.113.1-workshop-snapshot-20261116-135113` |
| Profile digest | `bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a` |
| Game | `0.113.1` / commit `d09d48e5` |
| Main assembly hash | `358281912` |
| Snapshot content digest | `9d92b9f0586bb08f20d37e8c7edb6246c13d0c592254067d5760dc564aedbec2` |
| Snapshot manifest digest | `5ad41846cbaef7691a06fe16e8462aeb29d7ec0a591023f99971e9145d447e65` |
| RitsuLib | `STS2-RitsuLib@0.6.14` |
| Variant input digest | `7fd9e69bfa259bba18d3d197d3d1ffa1a15b498d1783afb6305e71db3ddb3536` |

## Variant matrix

| Target | Directory | Runtime assembly SHA-256 | Core assembly SHA-256 | Classification |
| --- | --- | --- | --- | --- |
| `0.107.1` | `compat/0.107.1` | `01c6b8e3b20da9910b0f277e95e8ba0c889446dfa8fddd5b0274969fa219d45b` | `06c167b64f57b516558a191fb6961703ed1c9ea4d54228b463e61c28a08bee29` | historical available |
| `0.111.0` | `compat/0.111.0` | `82aaae03b873c285d44b56e8e2504fc07e03ce5bcb2c22d3f4dfca46bb630ae2` | `41feff62fb0767b5fab9b29506defeb803cecd955b84aaedd3b221d7870f2b7b` | historical lineage retained |
| `0.113.0` | `compat/0.113.0` | `439fbc197226e0ae2d4333a3481811176716021f2b46f8f67bbc0266948fdaae` | `cb1281f8045b9f1a2f181fce751188b7ca56e32fc95956cc1cd99e9188d8b8df` | adjacent patch, not an exact target |
| `0.113.1` | `compat/0.113.1` | absent | absent | **Unsupported** |

The exact directory selector remains fail-closed. A directory name, minimum game version, or `0.113.0` binary cannot establish exact `0.113.1` compatibility.

## Capability matrix

| Capability | Current evidence | Result |
| --- | --- | --- |
| Exact variant | `compat/0.113.1` absent | `Unsupported` |
| Hook registration and invocation | no exact target assembly can be loaded | `Unsupported` prerequisite gap |
| Registration identity resolution | no exact target assembly can be loaded | `Unsupported` prerequisite gap |
| Profile-scoped persistence round trip | no exact target assembly can be loaded | `Unsupported` prerequisite gap |
| Cleanup and patch-owner teardown | no exact target process reached | `Unsupported` prerequisite gap |

The report keeps these capabilities explicit instead of treating the historical worker discovery stop as runtime proof. No current flow, content, or stability gate is closed by this evidence.

## Evidence

Machine-readable evidence is [`ritsulib-foundation-01131.json`](../../.build/evidence/phase5b/ritsulib-foundation-01131.json). Its schema is `ritsulib-stage5-foundation/v1` and its evidence digest is `b2b1a984667262cc28f28b0e4e64035965bfc5d35b5c8f13c115c49a1370bfb1`.

The implementation seam is [`RitsuLibStage5.cs`](../../src/SimulatorLab.Core/Mods/RitsuLibStage5.cs). Focused checks are in [`RitsuLibStage5Checks.cs`](../../tests/SimulatorLab.Core.Checks/RitsuLibStage5Checks.cs). The checks cover profile-bound validation, deterministic JSON round-trip, historical lineage retention, unsupported exact-variant classification, and the complete-capability pass shape for a future exact package.

## Reproduction

```powershell
dotnet build tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-restore
Get-Content -Raw local-mods/workshop-snapshot-20261116-135113/3747602295/ritsulib-variants.manifest
git diff --check
```

The exact-variant stop is reproducible from the frozen manifest and the three observed compatibility directories. Follow-up scope is to capture and verify a profile-bound `compat/0.113.1` package, then rerun hook, registration, persistence, and cleanup probes in a fresh process.
# Historical exact-directory stop

> The `SNAPSHOT-VARIANT-UNSUPPORTED` result below predates the profile-bound runtime compatibility evidence in [`mod-runtime-compatibility-01131.md`](mod-runtime-compatibility-01131.md). Keep the result for lineage, but do not use it as a current blocker when the evidence file validates.
