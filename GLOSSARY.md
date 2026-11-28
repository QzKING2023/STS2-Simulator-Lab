# STS2 Simulator Lab

This glossary defines the domain language for native run execution and Mod compatibility decisions.

## Compatibility

**Flow-compatible**:
A legal, auditable run can proceed through the native lifecycle and end in an actual native `RunVictory` or actual native `Death`. This term alone does not claim that every declared content item has been exercised.
_Avoid_: terminal-compatible, victory-compatible

**Complete content compatibility**:
The Lab can load and use every frozen content unit declared or registered by an in-scope Mod—such as cards, custom events, Ancient encounters, relics, enemies, Powers, Minions, and rewards—without changing the Mod's original code, while also meeting the `flow-compatible` boundary.
_Avoid_: DLL-loaded, static-compatible, partial content compatibility

**Content unit**:
A uniquely identifiable gameplay object or registration supplied by a Mod, tracked individually for discovery, lifecycle evidence, and terminal status.
_Avoid_: content type sample, representative item

**Flow gate**:
The per-Mod acceptance gate requiring an actual native `RunVictory` or actual native `Death` under the fixed run contract.

**Content gate**:
The per-Mod acceptance gate requiring lifecycle evidence for every frozen content unit; loading or construction alone is insufficient.

**Content interaction contract**:
The declared or observed cross-content behavior a content unit must preserve, such as targeting, stacking, registration, reward, or persistence semantics.

**Lifecycle checkpoint**:
An evidence point appropriate to a content type, such as discovery, construction, activation, effect resolution, persistence, or cleanup.

**Registration identity**:
A distinct content identity produced by a Mod under a fixed game version, snapshot, configuration, and runtime condition.

**Platform capability**:
A host or product surface such as UI, save, map, network, Steam, or cloud behavior that is tracked outside the gameplay content gate.

**Generic compatibility interface**:
An external adapter boundary that expresses reusable semantics for more than one Mod or content family without embedding a single-Mod special case.
_Avoid_: Mod-specific shim, one-off adapter

**Headless Godot adapter**:
The reusable host boundary in `OfflineSearchHarness` that redirects `GodotSharp` platform services (`OS`, `ProjectSettings`, `FileAccess`, `DirAccess`, `ResourceLoader`, `Time`, `Engine`, `GD`, `Logger`, `Timer`, `RandomNumberGenerator`, and `ScriptManagerBridge`) to managed memory or a per-run sandbox directory (`.build/runs/<run>/user/`) without modifying game or Mod domain behavior.
_Avoid_: Mod-specific Godot bypass, shared host userdata

**Runtime compatibility family**:
A set of game patch versions that share an evidenced adapter and runner contract for loading and executing inputs. Family membership does not imply identical cards, values, or content data.
_Avoid_: version alias, patch-equivalent runtime

**Data profile**:
The patch-specific card, value, content, and input identity used to evaluate semantic correctness within a runtime compatibility family.
_Avoid_: balance blob, patch alias

**Source-version evidence**:
An explicit manifest, compatibility-target, or assembly fact that identifies the game version a Mod input was built for; minimum-version hints and directory names alone are insufficient.
_Avoid_: guessed source version, inferred compatibility

**Adapter rule**:
A versioned, auditable mapping from a declared source compatibility family to a target compatibility family, with explicit conditions and input/output digests.
_Avoid_: patch hack, Mod-specific shim

**Compatibility preflight**:
A fail-closed inspection and staging step that decides whether a profile-bound input is `Ready`, `Repaired`, `Unsupported`, `RuntimeFailure`, or `Blocked` before a runner loads it.
_Avoid_: compatibility proof, gameplay acceptance

**Library compatibility foundation**:
The shared BaseLib, RitsuLib, and MinionLib behavior required by dependent Mods before per-Mod compatibility work is accepted.

**Foundation gate**:
The prerequisite acceptance gate for the shared library compatibility foundation.

**Eleanor frozen baseline**:
The retained Eleanor v0.4.1 compatibility evidence used as an independent regression baseline; it is not part of the current M2 role-bearing denominator.
_Avoid_: Eleanor main denominator

## Mod scope

**Role-bearing**:
A Mod whose declared or observed content changes the playable character or the run/combat lifecycle and therefore belongs in the M2 full-run denominator.

**Dependency**:
A Mod required to load or execute another in-scope Mod, but not counted as an independent role-bearing entry.

**Functional**:
A gameplay-adjacent Mod that provides utility or behavior without being a role-bearing content package.

**Resource-only**:
A package that supplies non-gameplay resources or presentation assets without entering the role-bearing denominator.

**Excluded**:
An entry deliberately outside the M2 denominator for a documented scope reason.

## Run evidence

**Primary**:
The first new-process run for a fixed Mod, seed, snapshot, dependency closure, and configuration.

**Repeat**:
An independent new-process execution of the same fixed inputs used to check boundary and terminal consistency.

**Replay**:
A reproduction based on the primary route that must pass the complete state, RNG, and trace checks.

**Stable**:
A Mod whose primary, repeat, and replay evidence agree on lifecycle boundaries and terminal classification under the same fixed inputs, with no unexplained budget or unsupported stop.

**Unsupported**:
A deliberate stop because the required native or Mod semantics are not modeled or cannot be safely executed; it is not a terminal success.

**Partial**:
A result where one acceptance gate or a declared content unit remains incomplete, while the evidence and completed scope are retained for follow-up.

**Covered**:
A content unit whose required lifecycle checkpoints and applicable interaction contracts have evidence under the frozen inputs.

**Unrun**:
A content unit that has been identified but has not yet received the required lifecycle evidence.

**RuntimeFailure**:
A content unit or run whose required execution could not complete because the native or Mod process failed, distinct from a deliberate `Unsupported` stop.

**Append-only inventory**:
A frozen content inventory that may gain newly discovered registration identities but never silently drops or rewrites an existing unit.

**Risk-based evidence**:
A rule that every content unit receives a fresh-process lifecycle proof, while stateful, random, cross-room, or interaction-sensitive units receive additional repeat, replay, or probe evidence.

**Execution compatibility**:
Evidence that native execution can load, drive, observe, and clean up a Mod content unit under the fixed run boundary, independent of what information a player-facing strategy may see.

**Visible-policy compatibility**:
Evidence that a strategy can operate within the declared player-visible information boundary; execution probes using hidden or Oracle state do not satisfy this term.

**Lifecycle matrix**:
The per-content-type table of required lifecycle checkpoints, evidence references, interaction contracts, and status.

**Interaction risk table**:
The evidence plan linking each content interaction contract to its normal, boundary, or failure scenarios.

**Sample denominator**:
The separately reported set of new Workshop Mods evaluated under M2-7; it does not silently enlarge the frozen fixed-array denominator.

**Blocked**:
A stage cannot safely proceed because a prerequisite foundation or environment condition is unresolved; the blocking evidence remains part of the report.

**Evidence matrix**:
The traceable record connecting each Mod, content unit, lifecycle checkpoint, interaction contract, input identity, evidence artifact, and status.

**Affected evidence**:
Previously accepted evidence whose input, dependency, adapter, or observation semantics changed and therefore must be revalidated before reuse.

**Canonical input**:
The fixed version, snapshot, dependency closure, configuration, seed, and collector identity used as the reference for a compatibility claim.

**Flow stop**:
A deliberate terminal classification such as `Unsupported`, `RuntimeFailure`, budget exhaustion, or environment blocking that is retained as evidence and never promoted to `RunVictory` or `Death`.

## M2-0 frozen boundaries

**Foundation gate status**:
The shared BaseLib, RitsuLib, and MinionLib semantic prerequisite. `PARTIAL` means some reusable semantics have evidence; `BLOCKED` means dependent full-run acceptance cannot proceed until the missing shared semantics are closed. A Mod-specific adapter cannot satisfy a blocked foundation item.

**Failure path**:
The controlled `failure` execution in the four-path contract. It must terminate with an explicit `Unsupported`, `RuntimeFailure`, budget, or environment classification and must prove that no false `RunVictory` or `Death` was emitted.

**State aggregation**:
The deterministic rule that rolls content-unit states into a Mod state: any `RuntimeFailure` or `Blocked` prerequisite blocks the applicable gate; otherwise any `Unrun` or `Unsupported` required unit makes the content gate incomplete; any `Partial` gate keeps the Mod `Partial`; only both gates and stability can produce `PASS`.

**Random Workshop sample**:
A Mod selected for M2-7 from a newly captured snapshot using a recorded selection seed. Samples have their own denominator and cannot change the frozen 21-entry fixed-array denominator.

**Canonical collector**:
The named evidence producer bound into canonical input. Static evidence uses `SimulatorLab.ModWorker` with `mod-worker-discovery/v1` and `mod-worker-run/v1`; native evidence uses the isolated NativeRun/GameProbe collector and its declared probe schema. A collector change affects prior evidence.

**Exact compatibility variant**:
The version-specific directory selected for the target game, such as RitsuLib `compat/0.111.0` or YukiMakoto `lib/0.111.0`. When the exact directory is absent, the resolver may select a nearest compatible family variant and must retain the original directory label and selection mode. Runtime evidence may authorize a family variant explicitly.

**Runtime compatibility evidence**:
A profile-bound observation from the actual game process that records a Mod load, the selected package bytes, the target runtime family, and the observed run boundary. It can authorize an existing family variant whose directory label does not equal the target patch. It never renames the directory, changes its bytes, or satisfies the content gate by itself.

**Runtime-evidence selection**:
An explicit dependency-resolution result selected from validated runtime compatibility evidence. It is distinct from `exact-directory` selection and retains the original variant label and evidence ID.

**Irreversible M2 boundary**:
The fixed snapshot, manifest, DLL/PCK/resource bytes, target game version, dependency closure, registration identities, and accepted evidence are append-only inputs. They are never rewritten, replaced, re-packed, patched, or silently reclassified to make a gate pass.

**Canonical-input profile**:
A versioned, auditable description of the target game build, Mod snapshot, dependency closure, configuration, seeds, collector, adapter versions, and input digests used by a compatibility claim. Each profile is immutable after acceptance; a new game or collector version requires a new profile.

**Re-adaptation baseline**:
The first compatibility baseline established for a new canonical-input profile. It revalidates the applicable original flow, shared foundation, role-bearing roster, dual gates, and stability contract without converting evidence from an earlier profile into evidence for the new one.

## Community preview

**Developer compatibility preview**:
A public, profile-bound release of the Lab runner and diagnostic tooling for Mod authors to exercise local compatibility. It is an experiment and evidence-collection surface, not a stable public Mod SDK or a promise of broad Mod compatibility.

**Community diagnostic bundle**:
A user-exported, sanitized package containing the profile, Mod and dependency metadata, classification, reproduction parameters, and permitted trace data for maintainer triage. It is uploaded explicitly by the user; it is not background network telemetry.

**Local telemetry**:
Measurements and classifications collected during a local run for diagnosis and evidence, without sending data to a remote service.
_Avoid_: automatic telemetry, background telemetry

**Triage submission**:
An unverified community report or diagnostic bundle received for investigation. It remains a lead until maintainers reproduce it under the same canonical-input profile.

**Maintainer-reproduced evidence**:
Evidence produced when maintainers reproduce a triage submission under the same canonical-input profile and collector, after which the result may enter the evidence matrix with its observed classification.

**Profile-bound preview**:
A preview release whose supported target, inputs, and evidence lineage are tied to one canonical-input profile. A profile change creates a new preview and report version; earlier reports remain unchanged.

**Preview execution trust boundary**:
The preview loads user-supplied Mod code in an isolated process for local execution, but it is not an operating-system sandbox for hostile code. Users are responsible for the Mods they choose to run.

## Mod developer workbench

**Full-run cohort**:
A batch of headless native runs starting from normal run initialization through map progression, rewards, events, and acts to `RunVictory`, `Death`, or an explicit flow stop, used for full-run win-rate, draft-policy, survival, and regression statistics.
_Avoid_: full simulation, macro win-rate test

**Encounter cohort**:
A batch of headless native combat executions entering a specified encounter with declared deck, relic, potion, and HP inputs, used to isolate per-card damage, block, HP-loss, and win-rate metrics against specific enemies.
_Avoid_: single fight test, combat micro-sim

**Stats cohort mode**:
High-throughput headless native execution mode that omits CombatSolver search and per-step full-state serialization, aggregating run and combat statistics in memory across concurrent workers.
_Avoid_: fast mode, unchecked mode

**Audit repro mode**:
Full-fidelity single-run execution mode that retains complete state/RNG traces and sanitized diagnostic bundle output, used to reproduce crashes, softlocks, or anomalous seeds surfaced by a stats cohort.
_Avoid_: debug mode, full trace mode

**Policy hint**:
A lightweight, Mod-author-supplied scoring or priority extension for the native player-visible baseline policy, guiding custom resources or synergies without implementing a combat simulator mirror.
_Avoid_: Mod mirror, custom solver



