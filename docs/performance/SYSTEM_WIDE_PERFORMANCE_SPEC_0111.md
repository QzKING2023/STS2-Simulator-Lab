# v0.111.0 System-wide Performance Specification

## Problem Statement

The simulator's end-to-end cost is spread across process startup, Core state capture and immutable forks, search and strategy evaluation, native action bridging, evidence serialization, process lifetime, and scheduling. Existing timing files expose overlapping phase durations and do not provide one comparable contract for per-process, per-action, per-query, per-expanded-node, and evidence-byte cost. Mod workloads are useful stress cells, but a single Mod result cannot prove a shared optimization.

The target baseline is Slay the Spire 2 v0.111.0, game commit `41cef1ea`, with exact build and input provenance retained for every run. Correctness remains binding: action sequence, terminal classification, state/RNG, parent-branch isolation, and trace digest must stay unchanged.

## Solution

Add a versioned benchmark contract and use it to drive a T0–T7 task graph. The contract records immutable input/build provenance, timing scope, resource metrics, workload identity, statistical pairing, and correctness digests. It explicitly separates inclusive and exclusive scopes so overlapping timings are never added together.

The first complete optimization slice is the shared evidence writer. `NativeEvidence.Emit` will use one canonical payload encoding, buffered block writes, and an explicit flush boundary while preserving the existing per-event hash-chain semantics, final seal, detailed audit fields, review behavior, and retention manifest. Its result is accepted only after same-build, same-input, interleaved A/B runs satisfy the statistical gate and all correctness digests match.

The public test seams are: existing Core contract checks, the new benchmark contract and measurement artifacts, and the native evidence manifest/review seam. Internal cache layout, array ownership, and writer buffering are implementation details.

## User Stories

1. As a performance engineer, I want every run bound to the exact game, source, build, snapshot, solver, foreseer, seed, scenario, and collector so that comparisons are reproducible.
2. As a performance engineer, I want startup, Core state/fork, search, bridge, evidence, and wait/GC costs reported separately so that overlapping timers are not double-counted.
3. As a Core maintainer, I want fork curves for empty, first-battle, and late-large states so that copy depth and allocation trends are visible before structural changes are chosen.
4. As a Core maintainer, I want parent and sibling branch digests checked after mutations and RNG advancement so that optimization cannot leak state across branches.
5. As a search maintainer, I want query and member telemetry tied to expanded nodes, allocations, GC, and cancellation reasons so that a total member time is not mistaken for an algorithmic win.
6. As a search maintainer, I want DOP1, DOP2, and DOP4 measured on the same roots with fixed budgets and tie-breaks so that scheduling changes cannot alter the strategy while claiming a speedup.
7. As an evidence maintainer, I want trace serialization to avoid redundant work and system calls so that detailed evidence costs less without weakening its audit contract.
8. As an evidence reviewer, I want the existing chain, state/RNG checks, terminal result, and retention files to remain reviewable after a writer change.
9. As a lifecycle maintainer, I want teardown checks for static state, patches, subscriptions, stores, RNG, caches, and loaded assemblies so that same-process batching is considered only when isolation is proven.
10. As a scheduler maintainer, I want process, query, and workload metrics recorded with CPU and peak working set so that wall-clock improvements are not accepted when they cause unacceptable resource growth.
11. As a strategy maintainer, I want generic telemetry for output, defense, operation, startup, growth, encounter coverage, and route/boss coverage so that policy evaluation is auditable without changing visible-information boundaries.
12. As a compatibility maintainer, I want Kaguya, Minion, Watcher, and Downfall treated as stress workloads so that shared optimizations are regression-tested without creating Mod-specific targets.
13. As a reviewer, I want every experiment to retain build manifest, input binding, process, result, timing, and retention manifest so that an observed change can be audited later.
14. As a release maintainer, I want Core checks, performance A/B, and cross-workload regression results in one closeout report so that the default optimization decision is reviewable.

## Implementation Decisions

- The benchmark contract is versioned metadata bound to `0.111.0 / 41cef1ea` and the existing canonical input/build manifests. It carries source revision, build ID and digest, input digests, solver/foreseer identities, CPU/OS and power-policy context, seed, scenario, observation mode, DOP, run order, and provenance.
- Every measurement records inclusive and exclusive scope labels, wall time, process CPU, peak working set, allocations, GC counts, confirmed actions, queries, expanded nodes, candidate counts, evidence bytes, and cancellation/stop reasons where applicable.
- Every optimization report includes per-process, per-confirmed-action, per-query, per-expanded-node, and evidence-bytes metrics. Phase timers with overlapping scope are never summed.
- The acceptance gate is paired interleaved repetition on identical roots and inputs, with at least three repetitions for early experiments and five when variance requires it. A default optimization claim requires a paired median wall-clock reduction of at least 15%, a bootstrap 95% interval that excludes zero, no more than 10% increase in peak memory or evidence volume, and exact action, terminal, state/RNG, parent-branch, and trace-digest equality.
- Core fork and digest work uses the existing `CombatRootV1`, `CombatSnapshots`, `StateDigest`, and `CombatTraceValidator` seams. Tests observe public behavior and preserve ordered arrays and canonical object-key handling.
- Search work keeps beam, budget, tie-break, visible-information boundary, cancellation, NodeLimit, Unsupported, and DataError classifications unchanged. Cache keys must include all future-relevant public state, RNG/choice context, and budget.
- Evidence work keeps detailed audit semantics, per-event chain verification, final seal, review command, and retention requirements. Minimal evidence may remove redundant payloads only when final state/RNG/trace and terminal checks remain present.
- Lifecycle work keeps one-run-per-process as the default until teardown evidence proves safe reuse. A process pool or same-process batch is an experimental candidate, not an implicit default.
- Mod workloads are regression dimensions only. No Mod receives an independent optimization target or a relaxed correctness gate.
- Historical `.build/runs` and `.build/native-build` artifacts are immutable. New experiments use fresh directories and retain build manifest, input binding, process, result, timing, and retention manifest.

## Testing Decisions

- Run the existing Core contract executable before and after each integration slice; it must remain 137/137 or report an explicit contract change.
- Add benchmark-contract checks for provenance completeness, scope labels, metric normalization, statistical pairing metadata, and correctness-digest requirements.
- Add Core fork benchmark fixtures for 1/10/100/1000 sequential forks across empty, first-battle, and late-large states, with parent/sibling mutation and RNG isolation assertions.
- Exercise the native evidence review seam against fresh detailed and minimal runs plus retained control mutations. Verify chain, seal, state/RNG, terminal, action count, and retention metadata.
- Run search experiments with fixed roots, budgets, beam, tie-break, and DOP order. Compare member telemetry and expanded-node accounting before changing caches or containers.
- Run lifecycle experiments only with fresh processes and explicit teardown evidence; keep unsupported or blocked outcomes as evidence rather than promoting them to success.
- Run the cross-workload matrix only after T1–T5 are complete, preserving the same build and canonical inputs for each A/B pair.

## Out of Scope

- Optimizing one Mod in isolation or changing Mod code, frozen snapshots, or compatibility boundaries.
- Changing action sequences, terminal outcomes, RNG semantics, parent-branch isolation, trace digests, or visible-information boundaries to obtain speed.
- Treating a different build, route, seed, evidence mode, or strategy as a valid A/B comparison.
- Replacing one-run-per-process with process pooling before teardown is proven.
- Rewriting historical evidence or cleaning old `.build/runs` and `.build/native-build` directories.
- Claiming a full-run strategy or solver improvement from the finite native slices currently available.

## Further Notes

The field-level contract is also summarized in `BENCHMARK_CONTRACT_V1.md`. The current retained baseline is documented in `PERFORMANCE_REASSESSMENT_SYSTEM_WIDE_0111.md`. The task graph is intentionally serial at shared schema and NativeTiming seams. T0 is the sole entry point for the measurement contract; T6 is the cross-workload gate; T7 owns integration, review, and documentation closeout.
