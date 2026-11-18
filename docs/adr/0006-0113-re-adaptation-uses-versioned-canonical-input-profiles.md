# ADR-0006: 0.113.0 re-adaptation uses versioned canonical-input profiles

> This ADR records the initial `0.113.0` planning target. Phase-zero recheck now binds the active route to `0.113.1`; the profile and preflight implementation in ADR-0008 supersede the target value while preserving this decision's evidence-lineage rules.

## Status

Accepted during planning for the post-beta re-adaptation route.

## Context

The M2 evidence set was frozen against game `0.111.0 / 41cef1ea` and the `workshop-snapshot-20261106-163352` Mod snapshot. The beta has moved to `0.113.0`, so the old game build, Mod bytes, dependency variants, collector, and observations no longer describe one canonical input. The existing runners and checks also bind several of those values directly.

The next effort must cover the original native flow, the shared BaseLib/RitsuLib/MinionLib foundation, and the role-bearing roster while preserving the dual gates and the append-only evidence contract.

## Decisions

1. The `0.113.0` route starts by freezing an exact game build and hash, a new Mod snapshot and manifest, its dependency closure, configuration, seeds, collector/adapter versions, and all relevant input digests as a new versioned canonical-input profile.
2. Runners, Mod adapters, tests, and manifests consume the profile rather than carrying independent `0.111.0` or `0.113.0` constants. The `0.111.0` profile remains read-only and reproducible.
3. The role-bearing denominator is regenerated from the new snapshot's catalog, dependency graph, and `affects_gameplay` classification. The prior 12 entries are an expected comparison set, not an entitlement to reuse their old status; any newly discovered registration identity is appended as `Unrun`.
4. Existing `0.111.0` evidence remains append-only historical evidence. Overlapping results become `affected evidence` and must be revalidated under the new profile before they can support a `0.113.0` gate.
5. Re-adaptation preserves the foundation gate, flow gate, content gate, stability contract, and `PASS/PARTIAL/BLOCKED` aggregation. It fully re-runs the M1 original-flow contract and targeted regressions for changed lifecycle boundaries, while keeping UI, Steam, network, and strategy/performance work outside this route.

## Consequences

- The first planning work is input/profile research and seam inventory, not role-specific fixes.
- A single profile digest can bind native runs, Mod worker discovery, content matrices, and reports without silently mixing versions.
- Old evidence can be compared and used to target regression work, but cannot be relabeled as new-version acceptance.
- The route can stop at `PARTIAL` or `BLOCKED` while retaining every unresolved state; the map's destination is a buildable specification, not a claim that compatibility has already passed.
