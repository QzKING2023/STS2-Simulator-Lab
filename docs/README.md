# Documentation map

The documentation is grouped by the question it answers. Reports keep their original filenames so existing references remain recognizable.

## Start here

- [Validation entry](validation/VALIDATION.md) gives the current validation entry points.
- [Milestone status](milestones/MILESTONE_STATUS.md) records the latest milestone state.
- [M1 final acceptance](milestones/M1_FINAL_ACCEPTANCE.md) is the sealed M1 result and its declared limits.
- [Long-term roadmap](milestones/LONG_TERM_ROADMAP.md) records the current direction.
- [Cross-version adaptation roadmap](milestones/CROSS_VERSION_ADAPTATION_ROADMAP.md) is the current planning route for the `0.111.0 → 0.113.x` adapter and its cleanup boundary.
- [Cross-version adaptation spec](milestones/CROSS_VERSION_ADAPTATION_SPEC.md) records the problem, user stories, implementation decisions, testing decisions and scope.
- [Single-session execution path and prompts](prompts/CROSS_VERSION_EXECUTION_PATH.md) splits the route into one-session stages, model routing, commit gates, Issue closure and final push.
- [Cross-version adaptation ticket mirror](milestones/CROSS_VERSION_ADAPTATION_TICKETS.md) mirrors the dependency-ordered GitHub wayfinder tickets until the final cleanup stage removes local tracking copies.
- [M2 full-run plan](mods/MOD_FULL_RUN_EXECUTION_PLAN.md) defines the role-Mod flow/content compatibility gates and phase gates.
- [Consolidated `0.113.0` re-adaptation prompts](prompts/MOD_RE_ADAPTATION_PHASE_PROMPTS_0113.md) are retained as historical beta execution material; [current `0.113.1` session prompts](prompts/STS2_01131_SESSION_PROMPTS.md) and the [cross-version adaptation roadmap](milestones/CROSS_VERSION_ADAPTATION_ROADMAP.md) are the active route.
- [Current `0.113.1` phase-zero recheck](research/STS2_01131_PHASE0_RECHECK_20261116.md) records the active game and Workshop identities.
- [`0.113.1` phase 0/1 freeze](reports/phase0-1-01131-freeze.md) records the real game input pin, immutable Workshop snapshot, and explicit exact-variant boundary.
- [`0.113.1` current Mod snapshot](reports/phase0-current-mod-snapshot-01131.md) records the latest 14-item Workshop capture and current profile.
- [`0.113.1` current input audit](reports/phase1-01131-current-input-audit.md) records the 17-Mod closure and exact-variant boundary for that snapshot.
- [`0.113.1` runtime compatibility verification](reports/mod-runtime-compatibility-01131.md) records the 17-Mod game-process observation and the evidence-backed family-variant selection rule.
- [Historical copy-ready `0.113.1` session prompts](prompts/STS2_01131_SESSION_PROMPTS.md) remain for comparison; the active one-session route is [CROSS_VERSION_EXECUTION_PATH.md](prompts/CROSS_VERSION_EXECUTION_PATH.md).
- [M2 phase prompts](prompts/MOD_FULL_RUN_PHASE_PROMPTS.md) are the handoff prompts for each independent session.
- [Architecture decisions](adr/README.md) indexes the M2 compatibility-boundary ADRs.
- [Agent operating docs](agents/) describe issue tracking, triage labels, and domain-document rules.

## Topic directories

- `architecture/` contains contracts, trust rules, storage policy, and development principles.
- `milestones/` contains milestone plans, acceptance batches, and current status reports.
- `native-run/` contains native run implementation, lifecycle, evidence, review, and handoff reports.
- `combat-solver/` contains CombatSolver integration and online execution reports.
- `performance/` contains performance and visible-execution pilot reports.
- `validation/` contains cross-cutting validation, compatibility, provenance, and retained foundation reports.
- `prompts/` contains execution prompts intended to be used with maintenance work.
- `history/` contains superseded roadmaps and historical entry pages.

- [Defense boundary policy](architecture/DEFENSE_BOUNDARY_POLICY.md) defines which offline/isolation/path/correctness defenses are kept and which blocking over-defenses are removed and forbidden going forward.
- [Evidence retention and workspace storage policy](architecture/EVIDENCE_RETENTION_POLICY.md) records the historical M2 evidence retention classes (enforcement sidecars and cleanup caps are superseded by [Defense boundary policy](architecture/DEFENSE_BOUNDARY_POLICY.md)).

## Report naming

Validation, review, repair, contract, and next-handoff files stay together in the topic directory they describe. A `*_NEXT_HANDOFF.md` file is an execution pointer. It does not replace the corresponding validation or review report.

Historical files remain available for provenance. Current status belongs in the milestone and validation entry points above.
