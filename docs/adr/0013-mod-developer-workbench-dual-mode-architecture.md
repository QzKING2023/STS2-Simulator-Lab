# ADR-0013: Mod Developer Workbench uses a GUI thin shell over dual-mode headless native execution

## Status

Accepted on 2026-11-28. Supersedes the `0.113.1`-bound scope expansion of [ADR-0012](./0012-profile-bound-developer-compatibility-preview.md) while retaining historical `0.111.0` and `0.113.1` evidence unchanged.

## Context

In-game combat solvers and vanilla single-encounter calculators already serve vanilla players well, but they rely on re-implemented combat mirrors and cannot execute arbitrary third-party character Mods or full-run progression. Meanwhile, many STS2 Mod authors rely on vibe-coding workflows and need a clear GUI rather than complex CLI flags, while still needing high-throughput batch balance statistics and reproducible crash diagnostics across rolling STS2 patches (`0.114.0+`).

## Decision

Target the Mod Developer Workbench at rolling active game versions (`0.114.0+`) using two structural boundaries:

1. **GUI thin shell over a headless engine**: All compatibility checkups, cohort execution, telemetry aggregation, and diagnostic exports live in the headless engine and CLI/local protocol; the GUI acts as an approachable orchestration and visualization shell so both Mod authors (via GUI) and AI coding agents/CI (via CLI) share one authoritative runtime.
2. **Dual execution modes without Mod mirrors**: Separate `Stats cohort mode` (high-throughput native execution without CombatSolver or per-step full-state serialization, driven by a player-visible baseline policy plus optional lightweight `Policy hint` extensions) from `Audit repro mode` (full state/RNG trace and diagnostic bundle reproduction for failing or anomalous seeds). We explicitly reject writing per-Mod combat simulator mirrors.

## Consequences

- Third-party Mod characters and cards can run both `Full-run cohort` and `Encounter cohort` workloads natively without mirror maintenance.
- Batch win-rate and draft metrics are explicitly framed as controlled baseline-policy relative measurements (suited for A/B patch comparisons, effective-block/damage attribution, and anomaly detection) rather than optimal human win rates, preserving [ADR-0004](./0004-execution-probes-do-not-prove-visible-policy.md).
- Separating high-throughput aggregation from full-trace audit reproduction unlocks multi-process batch scale without sacrificing deterministic seed-level crash diagnosis.
