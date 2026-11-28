# NativeRun Decoupling Seams for Solver-Free Stats Cohort Mode

- Wayfinder map: [#58](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/58)
- Research ticket: [#60](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/60)
- Architecture premise: [ADR-0013](../adr/0013-mod-developer-workbench-dual-mode-architecture.md), [ADR-0004](../adr/0004-execution-probes-do-not-prove-visible-policy.md), [DEFENSE_BOUNDARY_POLICY.md](../architecture/DEFENSE_BOUNDARY_POLICY.md), [GLOSSARY.md](../../GLOSSARY.md)
- Method: Primary-source audit of `tools/native-run/` and `src/SimulatorLab.Core/`. No production code was modified.

---

## Executive Summary

1. **`CombatSolver` coupling**: Already isolated behind `#if SOLVER_GATE` at compile time ([`build-native-run.ps1`](../../tools/native-run/build-native-run.ps1#L646-L657)), **except** that the player-visible battle loop (`VisibleBattle` / `VisiblePolicyProbe`) is still gated by `#if SOLVER_GATE` solely for a `ContinuationStamp` purity check ([`NativeVisibleBattle.cs`](../../tools/native-run/NativeVisibleBattle.cs#L49-L86), [`NativeVisiblePolicyProbe.cs`](../../tools/native-run/NativeVisiblePolicyProbe.cs#L11-L42)), and `NativeFullRun` / `NativePerformancePilot` read run limits and character selection from `NativeSolverCoordinator.Configuration` ([`NativeFullRun.cs`](../../tools/native-run/NativeFullRun.cs#L14), [`NativePerformancePilot.cs`](../../tools/native-run/NativePerformancePilot.cs#L52-L56)).
2. **Per-step serialization & single-run filesystem coupling**: Every confirmed root action in `Program.Action` serializes `Program.State()` **5 times** (including full 9+3+1 RNG stream states, `deck`, `relics`, `potions`, and `combat` piles), hashes JSON twice with SHA-256, and rewrites entire JSON array files (`events.json`, `route.json`, `choices.json`) on disk ([`Program.cs`](../../tools/native-run/Program.cs#L128-L176)). `NativeObservation.HistoryChanged` calls `Program.StateStamp()` on every combat history mutation **even when observation mode is `off` or `minimal`** ([`NativeObservation.cs`](../../tools/native-run/NativeObservation.cs#L67)). `HeadlessGodot.ConfigureRunRoot` and `run-native-slice.ps1` hard-bind one OS process to one `.build/runs/<run>/` directory ([`HeadlessGodot.cs`](../../tools/native-run/HeadlessGodot.cs#L92-L123), [`run-native-slice.ps1`](../../tools/native-run/run-native-slice.ps1#L23-L32,L371-L410)).
3. **Cleanest architectural seam**: Split `SimulatorLab.NativeRun` (`!SOLVER_GATE`) along three boundaries:
   - **Observer / Sink Seam (`IRunObserver`)**: Keep `AuditRunObserver` (`Audit repro mode`) unchanged with full `State()` + `trace.jsonl` + `NativeTraceContract` evidence; add `StatsCohortObserver` (`Stats cohort mode`) with zero `State()` calls, zero `StateStamp()` hashing, zero per-step JSON/disk writes, and direct typed reads on `CombatManager.Instance.History.Changed` aggregated in memory.
   - **Run & Policy Driver Seam (`NativeRunDriver` + `INativeDecisionPolicy`)**: Decouple `Full-run cohort` progression and `Encounter cohort` setup (`EnterRoomDebug` + deck/relic/potion/HP setup) from `NativeSolverCoordinator` and `SOLVER_GATE`, driving `VisibleCombatPolicy` + optional `Policy hint` extensions directly from live `CombatState` / `Player` objects.
   - **Execution Topology (Multi-Process Pooled Workers)**: In-process multi-threading is **blocked** by STS2, Godot, and harness process-global singletons (`RunManager.Instance`, `CombatManager.Instance`, `SaveManager.Instance`, `ModelDb`, `NGame._mainThreadId`, `SynchronizationContext`). Conversely, **pooled single-threaded worker processes** (one OS process per CPU worker bound to a fixed Mod closure, sequentially executing $N$ runs/encounters via a per-run reset seam and periodic worker recycle) avoid repeating the heavy one-time `GameBootstrap` / `HeadlessGodot` / `GodotNativeTripwire` / `ModManager` / `ModelDb` startup per seed.

---

## 1. Coupling Audit: `CombatSolver`, Serialization, and Single-Run Filesystem

### 1.1 `CombatSolver` Coupling Points

| Layer | File & Symbol | Coupling Detail | Impact on `Stats cohort mode` |
| --- | --- | --- | --- |
| Build & assembly | [`build-native-run.ps1`](../../tools/native-run/build-native-run.ps1#L646-L657) | Without `-SolverSnapshot`, builds `SimulatorLab.NativeRun` without `SOLVER_GATE` or `CombatSolver` DLL references. | Already clean at build level; `Stats cohort mode` targets `!SOLVER_GATE`. |
| Assembly resolver & profile guard | [`AssemblyResolver.cs`](../../tools/native-run/AssemblyResolver.cs#L22-L30), [`NativeSolverProfile.cs`](../../tools/native-run/NativeSolverProfile.cs#L11-L59) | Under `!SOLVER_GATE`, `NativeSolverProfile.Ensure()` blocks `CombatSolver`, and only allows Mod assemblies if one of 4 legacy stage env vars is set (`SIMULATORLAB_*`). | Must generalize Mod loading beyond the 4 hardcoded stage flags (`NativeFoundationModLoop`, `WatcherNativeModLoop`, `KaguyaNativeModLoop`, `MinionNativeModLoop`) via a generic profile/Mod list seam. |
| Visible battle loop | [`NativeVisibleBattle.cs`](../../tools/native-run/NativeVisibleBattle.cs#L49-L86), [`NativeVisiblePolicyProbe.cs`](../../tools/native-run/NativeVisiblePolicyProbe.cs#L11-L42) | `VisibleBattle()` is wrapped in `#if SOLVER_GATE` because `VisiblePolicyProbe()` calls `CombatSolver.ContinuationStamp.CaptureLive(combat)` for purity diagnostics, and writes `visible-execution-*.json` + `visible-boundary-*.json`. | `VisibleCombatPolicy` itself ([`VisibleCombatPolicy.cs`](../../src/SimulatorLab.Core/VisibleCombatPolicy.cs#L14-L41)) has **zero** `CombatSolver` or `sts2.dll` dependencies; `VisibleBattle` must be decoupled from `#if SOLVER_GATE`. |
| Full-run limits & character selection | [`NativeFullRun.cs`](../../tools/native-run/NativeFullRun.cs#L14), [`NativePerformancePilot.cs`](../../tools/native-run/NativePerformancePilot.cs#L52-L56), [`NativeSolverCoordinator.cs`](../../tools/native-run/NativeSolverCoordinator.cs#L13-L41) | `NativeFullRun.Configuration` reads `NativeSolverCoordinator.Configuration?.Run`; `NativePerformancePilot.Select()` reads `NativeSolverCoordinator.Configuration!.Character`; `NativeSolverCoordinator.Configure()` requires a replay prefix file and `solver-coordinator-prefix/v1` JSON. | Solver-free `Full-run cohort` cannot depend on `NativeSolverCoordinator.Plan`; character, act/action budgets, and policy config need an independent `CohortRunConfig`. |
| Battle loop & lifecycle callbacks | [`Program.cs`](../../tools/native-run/Program.cs#L159,L222-L227,L367,L376,L379,L413), [`NativeHost.cs`](../../tools/native-run/NativeHost.cs#L132), [`NativeLifecycle.cs`](../../tools/native-run/NativeLifecycle.cs#L63) | `Battle()` switches to `SolverJourneyBattle()` when `NativeSolverJourney.Active`; `NativeHost.ObserveBattleVictory` and `NativeLifecycle.LossBefore` call `Program.CaptureSolverTerminal` (already a no-op when `!SOLVER_GATE`, [`NativeSolverBattle.cs`](../../tools/native-run/NativeSolverBattle.cs#L80)). | Safe under `!SOLVER_GATE` once scenario dispatch does not enter `NativeSolver*` scenarios. |

### 1.2 Per-Step Full-State / RNG Serialization & Reflection Hotspots

Every single root action (`PlayCard`, `EndTurn`, `Travel`, `EventOption`, `RoomOption`, `TakeGold`, `TakeCard`, `SkipRewards`, `EnterAct`, `ActReady`, etc.) pays multiplicative serialization and disk-rewrite overhead:

1. **`Program.State()` ([`Program.cs:128-153`](../../tools/native-run/Program.cs#L128-L153))**:
   - Serializes an anonymous object containing `run.Rng.ToSerializable()`, `player.PlayerRng.ToSerializable()`, `EventRng()` (reflection lookup of `_multiplayerOptionSelectionRng`, [`NativeFixtures.cs:16-21`](../../tools/native-run/NativeFixtures.cs#L16-L21)), `powers`, full `deck`, `relics`, `potions`, and full `combat` piles (`hand`, `draw`, `discard`, `exhaust`, `enemies`) via `JsonSerializer.SerializeToElement`.
   - When `NativeLifecycle.Active` is true, parses that JSON back into `JsonNode` (`JsonNode.Parse(state.GetRawText())`), appends `lifecycle`, `rooms`, `merchant`, `mapHistory`, `transactionRelics`, `inventory`, `majorCombat`, `naturalMap`, and re-serializes to `JsonElement`.
2. **5× `State()` + 2× SHA-256 + full-array file rewrites per `Program.Action()` ([`Program.cs:154-176`](../../tools/native-run/Program.cs#L154-L176))**:
   - `State().GetRawText()` + `Hash(before)` (`L161`, `L164`);
   - `State().GetRawText()` + `Hash(...)` inside `ticket.Consume(...)` (`L165`);
   - `Observe("dispatch", selected)` -> calls `State()`, emits to `trace.jsonl`, adds to `Events`, rewrites entire `events.json` (`L168`, `L154`);
   - Executes native action, then `var after = State()` + `Hash(after.GetRawText())` (`L171-L172`);
   - Appends to `Route` and **rewrites entire `route.json` and `choices.json`** on every step (`L175`);
   - `Observe("confirmed", entry)` -> calls `State()` and rewrites `events.json` again (`L175`).
3. **Mandatory `StateStamp()` inside `CombatHistory.Changed` ([`NativeObservation.cs:59-75`](../../tools/native-run/NativeObservation.cs#L59-L75))**:
   - Fires on every combat event (each card play, damage, block, energy spend, draw, power tick).
   - Reflects over all public properties of every `CombatHistory` entry (`L66`) and **unconditionally invokes `_ = Program.StateStamp();`** (`L67`) even when `NativeEvidence.Mode` is `"off"` or `"minimal"`!
4. **Policy, Choice, and Reward `StateStamp()` & JSON round-trips**:
   - `NativeChoices.Resolve` ([`NativeChoices.cs:88-129`](../../tools/native-run/NativeChoices.cs#L88-L129)) and `NativeRewards.Begin` ([`NativeRewards.cs:54-86`](../../tools/native-run/NativeRewards.cs#L54-L86)) call `Program.StateStamp()`, register every object in `NativeIdentity` (`NativeEvidence.Emit("identity", ...)`), and append to `Transcript`.
   - `NativePolicy.Choose` ([`NativePolicy.cs:10-18`](../../tools/native-run/NativePolicy.cs#L10-L18)) serializes each candidate to `JsonElement` just to extract `"model"` and appends to `PublicRequests`.
   - `PreparedCandidates` ([`NativePreparation.cs:114-140`](../../tools/native-run/NativePreparation.cs#L114-L140)) and `ThirdDefencePotion` ([`NativeThirdPolicy.cs:96-120`](../../tools/native-run/NativeThirdPolicy.cs#L96-L120)) call `StateStamp()` twice per evaluation to assert policy non-interference.
5. **`Program.Observe` ignores `NativeEvidence.Mode` ([`Program.cs:154`](../../tools/native-run/Program.cs#L154))**:
   - `if (NativeEvidence.Mode == "detailed")` only gates `combat-history` inside `NativeObservation.HistoryChanged`; `Program.Observe` always computes `State()`, emits to `trace.jsonl`, and rewrites `events.json` (except when `NativeMajor.Active`, which writes `events.json` once at teardown, `Program.cs:512`).

### 1.3 Single-Run Filesystem & Process Orchestration Assumptions

- **`.build/runs/<run>/` lock**: `Program.cs:358-362` and `HeadlessGodot.ConfigureRunRoot` ([`HeadlessGodot.cs:92-123`](../../tools/native-run/HeadlessGodot.cs#L92-L123)) refuse any `output` / `runOutputRoot` outside `<LabRoot>/.build/runs/`, and eagerly create `<runRoot>/user/`, `user/cache/`, `user/tmp/`.
- **Single static `output` & single-file `NativeEvidence`**: `Program.output` (`Program.cs:37`) and `NativeEvidence.writer` (`NativeEvidence.cs:31,53-58`) assume one `FileMode.CreateNew` `trace.jsonl` per process lifetime, plus mandatory writes of `profile.json` (+ SHA-256 `profile-lock`, `Program.cs:47-48`), `choices.json`, `public-requests.json`, `trace-seal.json`, `final-state.json`, `result.json`, and `timing.json` (`Program.cs:506-524`).
- **Process-per-run launcher**: [`run-native-slice.ps1:371-410`](../../tools/native-run/run-native-slice.ps1#L371-L410) clears/creates a fresh directory in `.build/runs/`, spawns `dotnet SimulatorLab.NativeRun.dll` for one seed/scenario, buffers stdout/stderr into `console.log`/`stderr.log`, writes `process.json`, and computes post-run SHA-256 digests (`stateDigest`, `rngDigest`, `traceDigest`, `routeDigest`, `choiceDigest`, `inputDigest`) in `Write-NativeRunEvidenceManifest` (`L184-L243`).

---

## 2. Cleanest Architectural Seam for Dual-Mode Native Execution

Preserving `Audit repro mode` (all existing `NativeTraceContract`, `NativeBoundaryContract`, `NativeEvidence`, and diagnostic bundle contracts) while enabling high-throughput `Stats cohort mode` requires **three orthogonal seams** inside `!SOLVER_GATE` (`SimulatorLab.NativeRun` + `SimulatorLab.Core`), without writing any per-Mod combat mirror ([ADR-0013](../adr/0013-mod-developer-workbench-dual-mode-architecture.md)):

```text
                    +-------------------------------------+
                    |  Cohort Coordinator (CLI / GUI)     |
                    |  - Spawns P worker processes        |
                    |  - Dispatches Run/Encounter specs   |
                    |  - Reduces stats; routes fails to   |
                    |    Audit repro mode (single-run)    |
                    +------------------+------------------+
                                       | (batch NDJSON / stdin-stdout)
                                       v
+-----------------------------------------------------------------------------+
| Worker Process: SimulatorLab.NativeRun (!SOLVER_GATE)                       |
|                                                                             |
|  1. One-time Boot: AssemblyResolver -> GameBootstrap -> HeadlessGodot ->    |
|                    GodotNativeTripwire -> NativeHost -> ModLoader -> ModelDb|
|                                                                             |
|  2. Per-Run / Per-Encounter Scope (Loop over N tasks in pooled mode):       |
|     +--------------------------------------------------------------------+  |
|     | NativeRunDriver (Full-run cohort  OR  Encounter cohort)            |  |
|     |  - Drives STS2 native APIs (RunManager, CombatManager, Commands)   |  |
|     |  - Queries INativeDecisionPolicy (Visible baseline + Policy hint)  |  |
|     +-----------------+-----------------------------+--------------------+  |
|                       |                             |                       |
|        +--------------v-----------+   +-------------v--------------+        |
|        | StatsCohortObserver      |   | AuditRunObserver           |        |
|        | (Stats cohort mode)      |   | (Audit repro mode)         |        |
|        | - Zero State() / hashing |   | - Full State() + StateStamp|        |
|        | - Typed History.Changed  |   | - trace.jsonl + seal +     |        |
|        |   in-memory aggregation  |   |   route/choices/result     |        |
|        +--------------------------+   +----------------------------+        |
|                                                                             |
|  3. Per-Run Teardown: ResetRunScope() (keeps ModelDb & Harmony intact)      |
+-----------------------------------------------------------------------------+
```

### Seam A: `IRunObserver` — Separating Execution Authority from Audit Serialization

Replace direct calls to `Program.State()`, `Program.StateStamp()`, `Program.Observe()`, `Write()`, and `NativeEvidence.Emit()` inside the run loop with an injected `IRunObserver`:

- **`AuditRunObserver` (`Audit repro mode`)**: Delegates directly to today's `Program.State()`, `NativeIdentity`, `NativeDecisionTicket` stamp checks, `NativeEvidence.Open/Emit/Finish`, and per-run artifact writes (`trace.jsonl`, `route.json`, `choices.json`, `final-state.json`, `result.json`). Zero semantic change to existing audit/regression scenarios.
- **`StatsCohortObserver` (`Stats cohort mode`)**:
  - `CaptureStamp()` returns a lightweight constant/no-op token (skipping `State()` and SHA-256).
  - `OnActionDispatched` / `OnActionConfirmed` / `OnChoice` / `OnReward` increment integer counters (`dispatched`, `confirmed`) and update in-memory card-pick / skip / deck-delta accumulators directly from `CardModel` / `RelicModel` references (no `NativeIdentity` dictionary or JSON serialization).
  - `OnCombatHistoryEntry(object entry)` (fed by `CombatManager.Instance.History.Changed` at [`NativeObservation.cs:19`](../../tools/native-run/NativeObservation.cs#L19)): inspects STS2's typed `CombatHistory` entry classes directly (e.g., `DamageReceivedEntry`, `CardPlayStartedEntry`/`FinishedEntry`, `BlockGainedEntry`, `EnergySpentEntry`) without `GetProperties()` JSON reflection, accumulating per-card damage dealt, effective vs wasted block, player HP lost per encounter, and turns elapsed in memory.
  - Emits one compact `CohortRunSummary` record at run/encounter end. If an unhandled exception, `TaskHelper.UnobservedFault`, `GodotNativeUnavailableException`, or action/turn budget timeout occurs, emits a failure record carrying the exact `(seed, scenario/encounter, modClosure, policyId)` tuple so the coordinator/GUI can launch `Audit repro mode` on that seed.

### Seam B: Solver-Free `NativeRunDriver` & `INativeDecisionPolicy` (No `SOLVER_GATE` Dependency)

1. **Direct Live Policy Projection**: Build `VisibleCombatObservation` ([`VisibleCombatPolicy.cs:11-12`](../../src/SimulatorLab.Core/VisibleCombatPolicy.cs#L11-L12)) directly from live `Player`, `PlayerCombatState`, and `CombatState` fields without serializing `Program.State()` to JSON and without `CombatSolver.ContinuationStamp`. This allows `VisibleCombatPolicy.Decide(...)` (plus optional lightweight `Policy hint` scoring hooks for Mod cards/resources) to run inside `!SOLVER_GATE` builds.
2. **Unified `Full-run cohort` & `Encounter cohort` Entry Points**:
   - **`Full-run cohort`**: Extract the natural Act 0–2 loop from `Program.Opening` + `NativeNaturalBoss` + `NativeThirdAct` + `NativeThirdShop` + `NativeFullRun` + `NativeTerminalProbe.CompleteArchitect` into a single solver-free controller driven by `INativeDecisionPolicy` (supporting any `CharacterModel` registered in `ModelDb`, including Mod characters, replacing `NativePerformancePilot.Select`'s vanilla-only / stage-env-var switch).
   - **`Encounter cohort`**: Generalize the proven native setup seam already used in [`KaguyaNativeEncounter.cs:39-49`](../../tools/native-run/KaguyaNativeEncounter.cs#L39-L49), [`NativeRooms.cs:119-123`](../../tools/native-run/NativeRooms.cs#L119-L123), and [`NativeSolverOnline.cs:27-41`](../../tools/native-run/NativeSolverOnline.cs#L27-L41):
     1. Create `RunState` + `Player` (`SetUpNewSingleplayer(..., shouldSave: false)` + `FinalizeStartingRelics()` + `Launch()`).
     2. Apply declared cohort fixture inputs natively: `CardCmd` / `Player.Deck` cards (with upgrades/enchantments), `RelicCmd.Obtain` (with counters), `PotionCmd.TryToProcure`, and `CreatureCmd.SetCurrentHp` for starting HP.
     3. Enter target `EncounterModel` via `RunManager.Instance.EnterRoomDebug(encounter.RoomType, model: encounter.ToMutable(), showTransition: false)` -> wait for `Play` boundary (`Ready()`).
     4. Execute `Battle()` until `BattleVictory` (`NativeHost.BattleVictories` / `!CombatManager.Instance.IsInProgress`) or `Death` (`NativeLifecycle.Losses`), then call `room.Exit(run)` and emit `EncounterResult`.

### Seam C: Generic Mod Loader Config (Replacing 4 Stage Env Vars)

Unify `NativeFoundationModLoop`, `WatcherNativeModLoop`, `KaguyaNativeModLoop`, and `MinionNativeModLoop` behind a single `NativeModClosureConfig` JSON (Mod manifest/DLL paths, dependency closure, target character/encounter filters) passed to the worker at startup, replacing `SIMULATORLAB_FOUNDATION_FIXTURE` / `WATCHER_STAGE6` / `KAGUYA_STAGE8` / `MINION_STAGE9`. Keep `HeadlessGodot` `user://` isolation pointing to a worker-scoped directory under `.build/` (or an explicit `--worker-root` passed by the coordinator) and retain all mandatory defenses in [`DEFENSE_BOUNDARY_POLICY.md`](../architecture/DEFENSE_BOUNDARY_POLICY.md#L20-L41).

---

## 3. Process Reuse Audit: Static/Singleton State in STS2, `NativeHost`, and `HeadlessGodot`

### 3.1 Inventory of Process-Global Singletons and Static State

| Component | Static / Singleton State | Mutability & Lifecycle Behavior | Evidence |
| --- | --- | --- | --- |
| **STS2 Run & Combat** | `RunManager.Instance`, `CombatManager.Instance`, `NetCombatCardDb.Instance` | Mutable per-run/combat singletons. `RunManager.CleanUp(graceful: false)` does **not** fully sever `readonly` synchronizer fields or stop a re-queued `ActionExecutor` task on `ActionQueueChanged`; `CombatManager.History.Changed` retains static subscribers (`NativeObservation`); `CombatManager.StateTracker` holds fields across battles unless reset. | [`Program.cs:63-92`](../../tools/native-run/Program.cs#L63-L92), [`NativeFoundationModLoop.cs:957-1076`](../../tools/native-run/NativeFoundationModLoop.cs#L957-L1076), [`NativeObservation.cs:19`](../../tools/native-run/NativeObservation.cs#L19) |
| **STS2 Save & Platform** | `SaveManager.Instance` (`MemorySaveStore`), `TestMode.IsOn`, `SteamInitializer.Initialized`, `NGame._mainThreadId` | `MemorySaveStore` is in-memory; `SaveManager.Instance.Progress` is mutated once (`ObtainEpochOverride` / `UniqueId`, [`Program.cs:403-405`](../../tools/native-run/Program.cs#L403-L405)); `NGame.IsMainThread()` pins `Environment.CurrentManagedThreadId` ([`GameBootstrap.cs:160`](../../tools/native-run/GameBootstrap.cs#L160)). | [`GameBootstrap.cs:113-163`](../../tools/native-run/GameBootstrap.cs#L113-L163), [`NativeHost.cs:139-150`](../../tools/native-run/NativeHost.cs#L139-L150) |
| **STS2 Type & Model Registries** | `ModelDb`, `ModelIdSerializationCache`, `AbstractModelSubtypes`, `ReflectionHelper._modTypes/_allTypes`, `AssemblyInfo`, `MessageTypes`, `ActionTypes`, `ModManager`, `MaxEnumValueCache`, `SerializationConditionExtensions` | One-time per-Mod-closure registration. Tearing down and reloading Mods in-process requires ~800 lines of reflection + `RunAndCollect` IL setters and still requires Godot-bearing dependency assemblies (`BaseLib`, `RitsuLib`) to remain in `AssemblyLoadContext.Default`. | [`GameBootstrap.cs:106-179`](../../tools/native-run/GameBootstrap.cs#L106-L179), [`NativeFoundationModLoop.cs:487-492,898-955,1141-1438`](../../tools/native-run/NativeFoundationModLoop.cs#L487-L492) |
| **Godot & Headless Adapter** | `HeadlessGodot` (`_installed`, `_runRoot`, `_userRoot`, `ProjectSettingsStore`, `ConditionalWeakTable`s), `GodotNativeTripwire` (`_installed`, `RetainedDetours`), `Godot.Bridge.ScriptManagerBridge` (`_alcData`, `_pathTypeBiMap`, `_scriptTypeBiMap`), `GameBootstrap._bypassesApplied` | Harmony patches & MonoMod detours are process-global and idempotent (`if (_installed) return`), while `NativeHost.Install()` throws `"Unexpected patch on ..."` if called twice ([`NativeHost.cs:96,105`](../../tools/native-run/NativeHost.cs#L96)). `ScriptManagerBridge` maps retain Mod types unless manually scrubbed ([`NativeFoundationModLoop.cs:416-478`](../../tools/native-run/NativeFoundationModLoop.cs#L416-L478)). `HeadlessGodot.ConfigureRunRoot` allows re-pointing `_userRoot` under `lock (Sync)`. | [`HeadlessGodot.cs:56-146`](../../tools/native-run/HeadlessGodot.cs#L56-L146), [`GodotNativeTripwire.cs:41-110`](../../tools/native-run/GodotNativeTripwire.cs#L41-L110), [`GameBootstrap.cs:34-37`](../../tools/native-run/GameBootstrap.cs#L34-L37) |
| **Harness Globals** | `Program` static fields (`run`, `player`, `sequence`, `dispatched`, `confirmed`, `terminal`, `Route`, `Events`, `controlledAct`, `sessionRoom`, `roomNumber`, etc.), `NativeHost` counters/faults, `NativeLifecycle` counters, `NativeObservation` (`historyIndex`, `historyEpoch`), `NativeIdentity.ids`, `NativeChoices`, `NativeRewards`, `NativePreparation.locked`, `NativeTiming`, `NativeEvidence` | Currently written as static one-shot fields; `NativePreparation.Configure` throws `"Capability configuration already locked"` if called twice ([`NativePreparation.cs:16`](../../tools/native-run/NativePreparation.cs#L16)). Needs an explicit `ResetRunScope()` (or moving per-run state into a `RunSessionContext` object). | [`Program.cs:27-112`](../../tools/native-run/Program.cs#L27-L112), [`NativeLifecycle.cs:18-26`](../../tools/native-run/NativeLifecycle.cs#L18-L26), [`NativeHost.cs:29-42`](../../tools/native-run/NativeHost.cs#L29-L42), [`NativeChoices.cs:65-74`](../../tools/native-run/NativeChoices.cs#L65-L74) |
| **Third-party Mod Statics** | Arbitrary static caches, `SpireField<,>`, `Harmony` patches, `AppDomain` event handlers inside Mod DLLs | Loaded once during `ModManager.Initialize`. May retain per-run state across runs if a Mod caches `RunState`/`Player`/`CardModel` in a static field without clearing on `RunManager` cleanup. | [`NativeFoundationModLoop.cs:539-568,930-955,1114-1269`](../../tools/native-run/NativeFoundationModLoop.cs#L1114-L1269) |

### 3.2 Architecture Decision: Process-Per-Run vs. Pooled Workers vs. In-Process Threads

| Model | Verdict | Rationale grounded in codebase |
| --- | --- | --- |
| **In-process multi-threading** (multiple runs concurrently in 1 process) | **Not viable** | `RunManager.Instance`, `CombatManager.Instance`, `SaveManager.Instance`, `NGame.IsMainThread()`, `MainLoopContext`, and `HeadlessGodot._lastFileOpenError` are single-threaded process-global singletons. |
| **Process-per-run** (current `run-native-slice.ps1`) | **Viable only for `Audit repro mode`** | Cleanest isolation, but repeats .NET startup, `GameBootstrap.ApplyGodotBypasses()`, `HeadlessGodot.Install()`, `SkipAssemblyGodotStaticConstructors(sts2)`, `GodotNativeTripwire.Install()` IL scan, `ModManager.Initialize()`, and `ModelDb.Init()` on **every** seed. Prohibitive for 1,000+ encounter/run cohorts. |
| **Pooled Worker Processes (1 fixed Mod closure per worker, $P$ processes in parallel)** | **Recommended for `Stats cohort mode`** | Boots `sts2.dll` + `HeadlessGodot` + `ModManager` + `ModelDb` **once** per worker, then loops over $N$ seeds/encounters sequentially on the single main thread using a lightweight `ResetRunScope()`. Never unloads Mod `AssemblyLoadContext`s or unpatches `GameBootstrap`/`NativeHost` between runs. |

### 3.3 Required `ResetRunScope()` Contract for Pooled Workers (Same Mod Closure)

To safely reuse a worker process across consecutive runs/encounters within the same Mod closure:

1. **Keep across runs (boot once)**: `AssemblyResolver`, `GameBootstrap.ApplyGodotBypasses`, `HeadlessGodot.Install`, `SkipGodotNodeStaticConstructors`, `GodotNativeTripwire.Install`, `NativeHost.Install`, `ModManager.Initialize`, `ModelDb.Init` / `FinishModelDb` / `WarmModelDb`, `MessageTypes`, `ActionTypes`, `SaveManager.MockInstanceForTesting` (`MemorySaveStore`), and the single `CombatManager.Instance.History.Changed` subscription.
2. **Reset between runs (`ResetRunScope()`)**:
   - Stop `RunManager.Instance.ActionExecutor` (`Unpause` + `Cancel` + wait up to 2s + `CleanUp(graceful: false)` + re-cancel, [`Program.cs:65-92`](../../tools/native-run/Program.cs#L65-L92)), plus `CombatManager.Instance.Reset(graceful: false)`, `CombatManager.Instance.History.Clear()`, and `NetCombatCardDb.Instance.ClearCardsForTesting()` ([`NativeFoundationModLoop.cs:1052-1076`](../../tools/native-run/NativeFoundationModLoop.cs#L1052-L1076)), **without** calling `ModelDb.ResetForTest()` or clearing `ModManager`.
   - Clear `RunSessionContext` (or reset `Program` run/room fields, `NativeHost.Faults` / `BattleVictories` / `LastVictoriousRoom`, `NativeLifecycle` counters, `NativeObservation` `historyIndex = 0` / `historyEpoch = 0`, `NativeChoices`, `NativeRewards`, `NativeIdentity`).
   - Clear ephemeral files inside the worker's `HeadlessGodot` `user://` directory (or rotate per-task subfolder under the worker root) and reset `MemorySaveStore` / `Progress` state so Mod disk/save writes cannot bleed between seeds.
   - **Worker recycle & Mod-leak safety**: Recycle each worker process every bounded batch size (e.g., $K = 200\text{--}500$ runs/encounters or working-set cap) to bound Mod-side static leaks/heap growth, and route any flagged/anomalous/failing seed to a fresh-process `Audit repro mode` execution for deterministic verification.

---

## 4. Recommended Implementation Sequence for Downstream Spec/Tickets

1. **Decouple `VisibleBattle` & `NativeFullRun` from `#if SOLVER_GATE` / `NativeSolverCoordinator`**: Extract `LiveCombatObservationProjector` (`CombatState` -> `VisibleCombatObservation`) and a solver-free `CohortRunConfig` in `SimulatorLab.Core` + `SimulatorLab.NativeRun`.
2. **Introduce `IRunObserver` + `RunSessionContext`**: Isolate `AuditRunObserver` (unchanged `trace.jsonl` / `State()` / `NativeTraceContract`) from `StatsCohortObserver` (zero `State()`, typed `CombatHistory` aggregation).
3. **Add `Encounter cohort` & `Full-run cohort` drivers + `INativeDecisionPolicy`**: Unify natural multi-act progression and `EnterRoomDebug` encounter entry with custom deck/relic/potion/HP initialization and optional `Policy hint` extension points.
4. **Add `--worker-loop` mode + `ResetRunScope()`**: Accept NDJSON task stream on stdin, emit NDJSON `CohortRunSummary` on stdout, enforce `MemorySaveStore` / `HeadlessGodot` / `TaskHelper.UnobservedFault` / worker-recycle invariants, and hand off failing seeds to `Audit repro mode`.
