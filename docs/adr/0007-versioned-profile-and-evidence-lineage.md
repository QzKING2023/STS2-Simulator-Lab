# ADR-0007: Store re-adaptation profiles as versioned metadata with explicit evidence lineage

## Status

Accepted during planning for the post-beta re-adaptation route.

## Context

The repository already has a `CanonicalRunInputV1` and `RunEvidenceContract`, but the current runners and adapters repeat game, snapshot, collector, and adapter constants. The `0.113.0` route needs one reusable profile without committing proprietary game or Mod bytes, while old `0.111.0` evidence must remain reproducible and distinguishable from active revalidation.

## Decisions

1. The canonical-input profile is a versioned JSON metadata document read through one typed loader. The repository carries the schema and safe template; local game/Mod bytes and input locks remain in `.build` and are referenced by digests.
2. Existing `canonical-run-input/v1` remains the outer evidence shape. The profile adds explicit `profileId`, `profileDigest`, and producer lineage for the game, snapshot, worker, adapter, and collector. The schema only moves to v2 if those fields cannot be represented without ambiguity.
3. Runners, Mod adapters, tests, manifests, and reports consume the typed profile rather than independent version constants. The old `0.111.0` entry points remain read-only historical producers.
4. Evidence from an older profile remains `historical`; overlapping evidence is `affected` until revalidated; executions in progress are `active revalidation`; evidence is `superseded` only after a replacement and recovery pointer exist. Superseded evidence is never deleted merely to improve an aggregate.

## Consequences

- One profile digest can bind native, worker, catalog, content, and report evidence without mixing versions.
- The first implementation seam is the profile loader and `CanonicalRunInputV1` integration, followed by runner and adapter migration.
- Reports can explain exactly why an old artifact is retained, being revalidated, or no longer canonical.
- A schema bump is exceptional; a new game version alone does not justify rewriting the evidence contract.
