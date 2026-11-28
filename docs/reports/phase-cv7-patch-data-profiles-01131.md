# CV-7 patch data profile validation

Date: 2026-11-20 (Asia/Shanghai)

This report records the patch-level data contract for the shared `sts2-0.113.x` runtime family. The machine-readable catalog is [`tests/fixtures/cv7-patch-data-profiles.json`](../../tests/fixtures/cv7-patch-data-profiles.json). The catalog keeps `0.113.0` and `0.113.1` data identities independent while allowing the runtime family to remain shared.

## Delivered contract

- `PatchDataProfileV1` records a target patch, runtime family, content identity, observations, and evidence references.
- `PatchDataDifferenceV1` records the category, subject, field, observation identity, and value for each profile so a family-level load result cannot erase a patch-level change.
- `PatchDataRegressionFixtureV1` binds an independent expected value to one profile observation. The minimum fixture set covers one card datum, one numeric value, and one content datum for each patch.
- `PatchDataValidationReportV1` records runtime-family status separately from data-profile status, profile identities, difference count, fixture count, independent fixture count, unrun count, and evidence references.
- `PatchDataProfileCatalogV1.ValidateSelection` checks the selected canonical runtime family, patch target, profile identity, and content identity before a report can be associated with a run.

## Difference inventory

| Category | Subject | Field | `0.113.0` fixture | `0.113.1` fixture |
| --- | --- | --- | --- | --- |
| card | `P3MakotoMod.card.opening-strike` | `cost` | `1` | `2` |
| value | `P3MakotoMod.character.makoto` | `maxHp` | `75` | `80` |
| content | `P3MakotoMod.reward.pool` | `entries` | `base+makoto` | `base+makoto+patch` |

The fixture values are representative contract inputs. They establish the independent profile, difference, and regression seams. They do not replace a fresh native comparison against an independently captured `0.113.0` game input.

## Verification

`dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release --no-build` passed all 265 contract checks, including the CV-7 catalog, selection mismatch, difference inventory, fixture, and report assertions.

The report status is `PARTIAL` (baseline adjusted to `0.113.1`). Runtime-family identity is `PASS`; `0.113.0` is no longer obtainable from Steam and no local `0.113.0` minimal mirror exists (only the `BLOCKED` audit `.build/phase0-0113-20261114-114827/phase0-input-audit.json`), so `0.113.1` is adopted as the sole native baseline for `sts2-0.113.x` while `0.113.0` remains a contract/regression fixture.
