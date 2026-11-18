# ADR-0008: Treat CVC as a black-box reference and keep compatibility preflight profile-bound

## Status

Accepted for the `0.113.1` re-adaptation route on 2026-11-16.

## Context

Workshop item `3783150604` (CVC, version `v0.10.0`) is installed locally and reports support for selected renamed APIs, signature changes, fields, name lookups, Harmony targets, and overrides. GitHub and the Workshop page provide no public source repository or license. The item is currently removed from the Workshop for a guideline violation, so its local bytes are evidence of one installation, not a redistribution grant.

The project needs to unblock role Mods without changing the frozen Mod bytes or promoting an interface repair into flow or complete content compatibility. The active game profile is `0.113.1`; the previous `0.111.0` evidence remains historical.

## Decisions

1. CVC is used only as a black-box behavioral reference during controlled probes. Its assemblies, rules, and payloads are not copied, decompiled, or committed to this repository.
2. SimulatorLab implements an independent, profile-bound preflight seam. Every report records the canonical profile, source assembly digest, optional repaired digest, explicit rule and issue identities, and preservation of the original bytes.
3. The preflight outcome is limited to `Ready`, `Repaired`, `Unsupported`, `RuntimeFailure`, or `Blocked`. A `Ready`/`Repaired` report cannot retain an unresolved issue, and no preflight outcome satisfies the existing flow gate or content gate by itself.
4. Resolver and adapter entry points accept an explicit profile target. Their historical overloads remain pinned to `0.111.0` so old evidence can be reproduced without silently relabeling it.
5. The first runtime validation uses one harmless API-drift fixture and one real role Mod probe under the `0.113.1` profile. Unsupported IL layout, foundation binding, resources, native extensions, and major gameplay changes remain explicit stops.

## Consequences

- The absence of a CVC license no longer blocks independent implementation, while avoiding a redistribution risk.
- A compatibility result is traceable to exact game, snapshot, dependency, adapter, collector, and source bytes.
- The role-Mod route can distinguish an interface repair from a real native run and from complete content evidence.
- The next implementation slice is a clean-room rule executor and cached-copy writer, followed by fresh-process probes and the existing dual gates.
