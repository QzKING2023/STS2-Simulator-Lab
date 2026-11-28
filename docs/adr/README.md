# Architecture decisions

Decisions governing the M2 Mod compatibility boundary:

- [ADR-0001: M2 uses library-first compatibility with dual acceptance gates](./0001-m2-library-first-dual-compatibility-gates.md)
- [ADR-0002: M2 proves content units with bounded interaction coverage](./0002-bounded-content-interaction-coverage.md)
- [ADR-0003: M2 uses an append-only inventory and risk-based content evidence](./0003-append-only-inventory-and-risk-based-content-evidence.md)
- [ADR-0004: Execution probes remain separate from visible-policy compatibility](./0004-execution-probes-do-not-prove-visible-policy.md)
- [ADR-0005: M2-0 freezes the role denominator and evidence contract](./0005-m2-0-frozen-denominator-and-evidence-contract.md)
- [ADR-0006: 0.113.0 re-adaptation uses versioned canonical-input profiles](./0006-0113-re-adaptation-uses-versioned-canonical-input-profiles.md)
- [ADR-0007: Store re-adaptation profiles as versioned metadata with explicit evidence lineage](./0007-versioned-profile-and-evidence-lineage.md)
- [ADR-0008: Treat CVC as a black-box reference and keep compatibility preflight profile-bound](./0008-cvc-black-box-and-clean-room-preflight.md)
- [ADR-0009: Treat `0.113.x` as a runtime family with separate data profiles](./0009-0113-runtime-family-and-data-profiles.md)
- [ADR-0010: Runtime evidence outranks a missing patch directory](./0010-runtime-evidence-overrides-directory-label.md)
- [ADR-0011: Centralize headless Godot adaptation with per-run user:// isolation](./0011-headless-godot-adapter-and-per-run-user-isolation.md)
- [ADR-0012: Publish a profile-bound developer compatibility preview](./0012-profile-bound-developer-compatibility-preview.md)
- [ADR-0013: Mod Developer Workbench uses a GUI thin shell over dual-mode headless native execution](./0013-mod-developer-workbench-dual-mode-architecture.md)
