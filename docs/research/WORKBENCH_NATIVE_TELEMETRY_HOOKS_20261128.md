# Workbench Native Telemetry Hooks Inventory (STS2 v0.114.0+ & NativeRun)

- Wayfinder map: [#58](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/58)
- Research ticket: [#61](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/61)
- Scope: Inventory the exact native STS2 combat/run APIs (`sts2.dll` `v0.114.0`, commit `a7b9a9c0`, main assembly hash `-1918903744`) and `OfflineSearchHarness` (`tools/native-run/`) observation points that expose draft choices, direct/indirect damage attribution, block gain vs. absorption vs. turn-end decay, encounter HP loss / turn counts / outcomes, and unhandled exceptions / softlocks without perturbing RNG or game state.
- Method: Primary-source inspection of `tools/native-run/*.cs`, `src/SimulatorLab.Core/*.cs`, `docs/adr/0013-mod-developer-workbench-dual-mode-architecture.md`, `docs/architecture/DEFENSE_BOUNDARY_POLICY.md`, and read-only `.NET` PE metadata reflection (`System.Reflection.Metadata.PEReader`) on `D:\SteamLibrary\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64\sts2.dll` (`v0.114.0`). No game binary was copied or decompiled, and no game code was executed.

---

## Executive Summary

| Telemetry Axis | Authoritative Native STS2 Surface (`v0.114.0`) | Existing `NativeRun` Observation Point | Key Caveat / Accounting Rule Required |
| --- | --- | --- | --- |
| **(a) Card Drafts (Rewards)** | `RewardsSet.testSelector`, `CardReward` (`Cards`, `CanReroll`, `CanSkip`, `Reroll`), `SpecialCardReward`, `ICardSelector.GetSelectedCardReward`, `Hook.BeforeCombatRewardOffered` / `AfterRewardTaken`, `PlayerMapPointHistoryEntry.CardChoices` | `NativeRewards.Collect` / `CardChoice`, `NativeChoices.GetSelectedCardReward`, `NativeRewardClosure` (`CardPileCmd.Add`) | `NativeChoices.GetSelectedCardReward` omits `alternatives` (`Skip`/`REROLL`) unless routed via `NativeRewards.Collect`; `Reroll()` generates a second offer generation (`generation` counter). `UpdatePlayerStatsInMapPointHistory` is gated on `TestMode.IsOn`. |
| **(a) Card Drafts (Shops)** | `MerchantInventory` (`CharacterCardEntries`, `ColorlessCardEntries`, `BlitzEntries`), `MerchantCardEntry` (`CreationResult`, `IsOnSale`, `IsStocked`, `PurchaseCompleted`), `Hook.AfterItemPurchased`, `PlayerMapPointHistoryEntry.BlitzMerchantChoices` / `BoughtColorless` | `NativeMerchant.Snapshot` / `Entry`, `NativeMerchant.Install` (`Hook.AfterItemPurchased`), `NativeThirdShop` / `NativeMerchantExpansion` | **`PlayerMapPointHistoryEntry` does NOT record unbought normal shop cards or colored shop buys separately.** Shop offered/skipped requires snapshotting `MerchantInventory` on shop enter, tracking `RestockAfterPurchase`, and marking remaining `IsStocked` cards as skipped on `MerchantRoom.Exit`. |
| **(a) Card Drafts (Events)** | `EventModel.CurrentOptions`, `EventSynchronizer`, `CardSelectCmd.From*`, `CardPileCmd.Add`, `AncientChoiceHistoryEntry` | `NativeRooms.SelectRoomOption`, `NativeChoices` (`CardSelectCmd.From*` + `BundleTranspiler`), `NativeRewardClosure` / `NativeAncientAcquisition` | `NativeRooms.EnterAuditedEvent` currently throws `NotSupportedException` for un-audited events, and `NativeChoices.Install` rejects unlisted `CardSelectCmd.From*` methods. Workbench must generalize event entry and `CardSelectCmd` observation. |
| **(b) Direct Card Damage** | `CombatHistory` (`DamageReceivedEntry.CardSource`, `Result: DamageResult`), `AttackCommand.FromCard` / `FromOsty`, `Hook.AfterDamageGiven` / `AfterDamageReceived` | `NativeObservation.HistoryChanged` (`CombatManager.Instance.History.Changed`) | `DamageReceivedEntry.CardSource` is exact for direct card damage (`CardModel != null`); `DamageResult` separates `IntendedHpLoss`, `BlockedDamage`, `UnblockedDamage`, `OverkillDamage`, `TotalDamage`. |
| **(b) Indirect Damage (Powers / Orbs / Minions)** | `DamageReceivedEntry` (`CardSource == null`, `Dealer`), `Hook.AfterPowerAmountChanged(..., cardSource)`, `PowerModel.Applier`, `OrbModel` (`Passive`/`Evoke`), `SummonedEntry`, `Creature.IsPet` | `NativeObservation` (currently logs `"not-recorded-by-native-damage-history"` on fatal entry); `MinionNativeCombatSlice` (pet HP deltas) | **`DamageReceivedEntry.CardSource` is `null` for Poison/Orb/Power/Minion ticks.** Exact native attribution splits `direct_card_damage` vs. `indirect_source_damage` (by `PowerModel`/`OrbModel`/`Minion`); attributing indirect ticks back to the *originating card* requires an explicit stack/slot provenance ledger fed by `Hook.AfterPowerAmountChanged` / `OrbCmd.Channel` / `CardPlayStarted..Finished`. |
| **(c) Effective Block Accounting** | `BlockGainedEntry` (`Amount`, `Props`, `CardPlay`), `Hook.AfterBlockGained(..., cardSource)`, `DamageReceivedEntry.Result.BlockedDamage`, `Creature.BlockChanged`, `CreatureCmd.LoseBlock`, `Hook.ShouldClearBlock` / `AfterBlockCleared` / `AfterPreventingBlockClear` / `AfterBlockBroken` | `NativeEvidence.Review` aggregates `BlockGainedEntry.Amount` and `DamageReceivedEntry.Result.BlockedDamage` at run level | Damage absorption (`BlockedDamage`) is strictly distinguishable from turn-end clear (`AfterBlockCleared`) and explicit `LoseBlock`. **However, `Creature.Block` is a scalar `int` with no per-source layer stack**, so multi-card/mixed-source block in one turn **requires an explicit accounting rule** (recommended: Proportional Turn-Pool Attribution, keeping raw `block_gained` and power/orb/relic block separate). |
| **(d) HP Loss, Turns, Outcomes, Exceptions/Softlocks** | `CombatState.RoundNumber`, `PlayerCombatState.TurnNumber`, `CombatManager` (`CombatWon`, `CombatEnded`, `TurnStarted`, `TurnEnded`, `ProcessPendingLoss`), `Creature.CurrentHpChanged` / `Died`, `MapPointRoomHistoryEntry.TurnsTaken`, `PlayerMapPointHistoryEntry.DamageTaken`, `TaskHelper.UnobservedFault`, `CardSelectCmd.ReportSoftlock`, `ActionExecutor` | `NativeHost` (`EndCombatInternal`, `TaskHelper.UnobservedFault`), `NativeLifecycle` (`ProcessPendingLoss`, `OnEnded`, `WinRun`, `EnterNextAct`), `NativeChoices.Softlock`, `Program.Ready` / `Action` timeouts | Pure read-only listeners + scalar projections never advance `Rng`. In `Stats cohort mode` (ADR-0013), omit `Program.StateStamp()` / per-step JSON trace serialization while keeping `CombatHistory.Changed` + `TaskHelper.UnobservedFault` + bounded action/turn/wall budgets. |

---

## (a) Card Offered / Picked / Skipped Decisions (Rewards, Shops, Events)

### 1. Post-Combat & Custom Card Rewards

**Native STS2 APIs (`sts2.dll` `v0.114.0`):**
- `MegaCrit.Sts2.Core.Rewards.RewardsSet`:
  - `public Func<RewardsSet, Task> testSelector` — non-UI headless hook invoked by `RewardsSet.Offer()`.
  - `Rewards` (`List<Reward>`), `DisallowSkipping` (`bool`), `AllRewardsSuccessfullySelected` (`bool`), `Room` (`AbstractRoom`).
- `MegaCrit.Sts2.Core.Rewards.CardReward : Reward`:
  - `Cards` (`IEnumerable<CardModel>`), `CanReroll` (`bool`), `CanSkip` (`bool`), `IsPopulated` (`bool`), `AfterGenerated` (`event Action`), `OnSelect()`, `OnSkipped()`, `Reroll()`.
- `MegaCrit.Sts2.Core.Rewards.SpecialCardReward : Reward`:
  - Private `_card` (`CardModel`), `_wasTaken` (`bool`).
- `MegaCrit.Sts2.Core.TestSupport.ICardSelector`:
  - `CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)`.
  - Each `CardCreationResult` carries `CardModel Card`, `IEnumerable<RelicModel> ModifyingRelics`, `bool HasBeenModified`.
- `MegaCrit.Sts2.Core.Hooks.Hook`:
  - `BeforeCombatRewardOffered(RewardsSet rewards, IRunState runState, CombatRoom room)`
  - `ModifyCardRewardCreationOptions(...)`, `TryModifyCardRewardOptions(...)`, `ModifyCardRewardAlternatives(...)`, `AfterModifyingCardRewardOptions(...)`
  - `AfterRewardTaken(IRunState runState, Player player, Reward reward)`
  - `ShouldAllowSelectingMoreCardRewards(IRunState runState, Player player, CardReward reward)`
- `MegaCrit.Sts2.Core.Runs.PlayerMapPointHistoryEntry` & `MegaCrit.Sts2.Core.Runs.History.CardChoiceHistoryEntry`:
  - `CardChoices` (`List<CardChoiceHistoryEntry>` where each item has `SerializableCard Card` + `bool wasPicked`), `CardsGained` (`List<SerializableCard>`).
  - `MegaCrit.Sts2.Core.Runs.Metrics.CardChoiceMetric` (`List<string> picked`, `List<string> skipped`).

**`NativeRun` Observation Points & Findings:**
- `NativeRewards.Collect(RewardsSet)` (`tools/native-run/NativeRewards.cs:96-139`) installs via `RewardsSet.testSelector` (`Program.cs:278,414`; `NativeEventFlow.cs:40`), iterates `set.Rewards`, calls `RunManager.Instance.RewardsSetSynchronizer.SelectLocalReward(reward)` or `SkipLocalRewardsSet()`, and inspects `SpecialCardReward._card` via reflection (`NativeRewards.cs:94`).
- `NativeChoices.CardRewardBefore` / `CardRewardAfter` patches `CardReward.OnSelect` (`tools/native-run/NativeChoices.cs:171,193-194`), scoping `NativeRewards.EnterCard(cardReward)`.
- `NativeChoices.GetSelectedCardReward` (`tools/native-run/NativeChoices.cs:163-168`) delegates to `NativeRewards.CardChoice(options, alternatives)` (`NativeRewards.cs:140-149`) when `NativeRewardProbe.Active && NativeRewards.InSession`, or falls back to `Resolve(options, 1, 1, "CardReward")`.
- `NativeRewardClosure` (`tools/native-run/NativeRewardClosure.cs:42-81`) patches `CardReward.Reroll` and `CardPileCmd.Add(CardModel, PileType, ...)` to track reroll generations (`generation`), `Skip` vs. `REROLL` alternatives (`NativeRewardClosure.cs:52-66`), and replacement/transformed deck additions (`rc-add-return`).
- **Telemetry gaps to close for Workbench**:
  1. When `NativeRewardProbe.Active && NativeRewards.InSession` is `false`, `NativeChoices.GetSelectedCardReward` ignores `alternatives` (`Skip`, `REROLL`) and always picks 1 card (`NativeChoices.cs:163-168`). Workbench draft telemetry must use the `NativeRewards.Collect` + `CardChoice` path (which exposes `CardRewardAlternative` options including `Skip` and `REROLL`).
  2. `RunManager.UpdatePlayerStatsInMapPointHistory()` checks `TestMode.IsOn` (`NativeMerchantEconomy.cs:30` transpiles `TestMode.IsOn -> false` to re-enable it for shop history). Rather than depending on `RunHistory`/`MapPointHistory` (which also misses shops), the Workbench collector should record draft offers/picks/skips directly from `RewardsSet.testSelector` + `CardChoice` + `CardReward.Reroll` + `SkipLocalRewardsSet()`.

### 2. Shops (Normal Merchant & Blitz Merchant)

**Native STS2 APIs (`sts2.dll` `v0.114.0`):**
- `MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory`:
  - Obtained via `RunManager.Instance.MerchantSynchronizer.GetLocalInventory()`.
  - Exposes `CharacterCardEntries` (`IReadOnlyList<MerchantCardEntry>`), `ColorlessCardEntries` (`IReadOnlyList<MerchantCardEntry>`), `RelicEntries`, `PotionEntries`, `CardRemovalEntry` (`MerchantCardRemovalEntry`), `BlitzEntries` (`IReadOnlyList<BlitzMerchantEntry>`, `IsBlitzShop`, `BlitzChoicesRemaining`), and `AllEntries`.
- `MegaCrit.Sts2.Core.Entities.Merchant.MerchantCardEntry : MerchantEntry`:
  - `CreationResult` (`CardCreationResult`), `IsOnSale` (`bool`), `IsStocked` (`bool`), `Cost` (`int`), `EnoughGold` (`bool`).
  - Events on `MerchantEntry`: `PurchaseCompleted` (`Action<PurchaseStatus, MerchantEntry>`), `PurchaseFailed` (`Action<PurchaseStatus>`), `EntryUpdated` (`Action`).
  - Protected methods: `OnTryPurchaseInternal`, `ClearAfterPurchase`, `RestockAfterPurchase(MerchantInventory)`.
- `MegaCrit.Sts2.Core.Hooks.Hook`:
  - `AfterItemPurchased(IRunState runState, Player player, MerchantEntry itemPurchased, int goldSpent)`
  - `ShouldRefillMerchantEntry(IRunState runState, MerchantEntry entry, Player player)` (e.g., `TheCourier`)
  - `ModifyMerchantCardPool`, `ModifyMerchantCardRarity`, `ModifyMerchantCardCreationOptions`, `ModifyMerchantCardCounts`, `ModifyMerchantPrice`.
- `PlayerMapPointHistoryEntry`:
  - Records `BoughtColorless` (`List<ModelId>`), `CardsGained`, `CardsRemoved`, and `BlitzMerchantChoices` (`List<BlitzMerchantHistoryEntry>` with `wasPicked` and `modelId`).
  - **Missing from native history**: `PlayerMapPointHistoryEntry` does **not** record unbought `CharacterCardEntries` or `ColorlessCardEntries` as skipped, nor does it separate bought colored shop cards from `CardsGained`.

**`NativeRun` Observation Points & Findings:**
- `NativeMerchant.Snapshot()` / `NativeMerchant.Entry()` (`tools/native-run/NativeMerchant.cs:64-65`) already serializes every entry in `Inventory.AllEntries` (`kind`, `cost`, `stock`, `content`, `model`, `upgrade`, `used`).
- `NativeMerchant.Install()` (`tools/native-run/NativeMerchant.cs:32-40`) hooks `Hook.AfterItemPurchased` and `OneOffSynchronizer.DoLocalMerchantCardRemoval`; `NativeMerchantExpansion.Install()` (`tools/native-run/NativeMerchantExpansion.cs:34-42`) additionally hooks `OnTryPurchase`, `ClearAfterPurchase`, and `RestockAfterPurchase` on relic/potion entries; `NativeThirdShop.Install()` (`tools/native-run/NativeThirdShop.cs:16-21`) hooks `MerchantRoom.Exit`.
- **Required shop draft telemetry rule**:
  1. On shop entry (`MerchantRoom.EnterInternal` postfix or immediately after `MerchantSynchronizer.GetLocalInventory()`), record every `MerchantCardEntry` in `CharacterCardEntries` and `ColorlessCardEntries` (and `BlitzEntries` if `IsBlitzShop`) as `offered` (including `Cost`, `IsOnSale`, and `player.Gold` at entry).
  2. On `PurchaseCompleted` / `Hook.AfterItemPurchased` for a `MerchantCardEntry`, record `picked`; if `Hook.ShouldRefillMerchantEntry` / `RestockAfterPurchase` generates a replacement card in that slot, emit a new `offered` record for the replacement `CreationResult.Card`.
  3. On `MerchantRoom.Exit`, mark every remaining `IsStocked == true` card entry as `skipped` (annotating whether `Cost <= player.Gold` at shop visit/exit so draft analytics can distinguish true skips from unaffordable cards).

### 3. Events & Ancient Choices

**Native STS2 APIs (`sts2.dll` `v0.114.0`):**
- `MegaCrit.Sts2.Core.Models.EventModel` & `MegaCrit.Sts2.Core.Multiplayer.Game.EventSynchronizer`:
  - `EventSynchronizer.GetLocalEvent()` -> `EventModel.CurrentOptions` (`IReadOnlyList<EventOption>`), `IsFinished`.
  - `EventOption.Chosen()` / `EventSynchronizer.ChooseLocalOption(int index)` + `AwaitPendingOptionTasks()`.
  - `AncientEventModel` extends `EventModel`; `PlayerMapPointHistoryEntry.AncientChoices` (`List<AncientChoiceHistoryEntry>` with `Title`, `WasChosen`, `TextKey`) records both picked and skipped Ancient options, while `EventChoices` (`List<EventOptionHistoryEntry>`) records only the chosen event option.
- **Event card-granting mechanisms**:
  1. Direct deck command inside `EventOption.Chosen()` (`CardPileCmd.Add(..., PileType.Deck)` / `CardCmd.Transform*` / `CardPileCmd.RemoveFromDeck`).
  2. Embedded reward screen (`RewardsCmd.OfferCustom` -> `RewardsSet.testSelector` -> `CardReward` / `SpecialCardReward`).
  3. Modal card selection (`CardSelectCmd.FromChooseACardScreen`, `FromSimpleGridForRewards`, `FromSimpleGrid`, `FromChooseABundleScreen`, `FromDeckForUpgrade`/`Transformation`/`Removal`/`Enchantment`).

**`NativeRun` Observation Points & Findings:**
- `NativeRooms.SelectRoomOption` (`tools/native-run/NativeRooms.cs:58-102`) records all `ev.CurrentOptions` (`room-candidates`) before invoking `ChooseLocalOption` / `option.Chosen()`, capturing both offered and non-chosen event options.
- `NativeChoices.Install()` (`tools/native-run/NativeChoices.cs:169-191`) patches `CardSelectCmd.From*` (`Before`/`AfterSingle`/`AfterMany`), `FromChooseACardScreen` (`ChooseACard`), and `FromChooseABundleScreen` (`BundleTranspiler`), emitting `choice-requested` (all candidate cards/bundles) and `choice-resolved` / `choice-returned` (chosen card/bundle, or empty when skipped/canceled via `Cancelable` / `canSkip`).
- `NativeRewardClosure` (`tools/native-run/NativeRewardClosure.cs:38,86-105`) and `NativeAncientAcquisition` (`tools/native-run/NativeAncientAcquisition.cs:25-30`) observe `CardPileCmd.Add(..., PileType.Deck)` for direct additions.
- **Generalization needed for Workbench**: `NativeRooms.EnterAuditedEvent()` (`tools/native-run/NativeRooms.cs:192-210`) currently hard-rejects un-audited `EventModel` subclasses with `NotSupportedException`, and `NativeChoices.Install()` (`NativeChoices.cs:175-177`) registers `Reject` (`NotSupportedException`) on any unknown `CardSelectCmd.From*` method. For arbitrary Mod events in Workbench cohorts, `EnterAuditedEvent` must remove the M1 event-type allowlist while retaining `TaskHelper.UnobservedFault` + `EventSynchronizer.AwaitPendingOptionTasks()` observation.

---

## (b) Per-Card Direct and Indirect Damage Attribution

### Native STS2 APIs (`sts2.dll` `v0.114.0`)

1. **`CombatManager.Instance.History` (`MegaCrit.Sts2.Core.Combat.History.CombatHistory`)**:
   - Event: `event Action Changed` (fires synchronously on every appended entry).
   - Lifecycle: `void Clear()` (called at combat reset/end).
   - Relevant `CombatHistoryEntry` subclasses (each inherits `Actor`, `RoundNumber` (private getter, internal/base state), `CurrentSide`):
     - `CardPlayStartedEntry`: `CardPlay` (`Card`, `Player`, `Target`, `ResultPile`, `Resources`, `IsAutoPlay`, `PlayIndex`, `PlayCount`, `IsFirstInSeries`, `IsLastInSeries`).
     - `CardPlayFinishedEntry`: `CardPlay`, `WasEthereal`.
     - `DamageReceivedEntry`: `DamageResult Result`, `Creature Receiver`, `Creature Dealer`, `CardModel CardSource`.
     - `CreatureAttackedEntry`: `IReadOnlyList<DamageResult> DamageResults` (plus `Actor`).
     - `PowerReceivedEntry`: `PowerModel Power`, `decimal Amount`, `Creature Applier`.
     - `OrbChanneledEntry`: `OrbModel Orb`.
     - `SummonedEntry`: `int Amount`.
2. **`MegaCrit.Sts2.Core.Entities.Creatures.DamageResult`**:
   - Properties: `Receiver` (`Creature`), `OriginalTarget` (`Creature`), `Props` (`ValueProp`), `IntendedHpLoss` (`int`), `BlockedDamage` (`int`), `UnblockedDamage` (`int`), `OverkillDamage` (`int`), `TotalDamage` (`int`), `WasBlockBroken` (`bool`), `WasFullyBlocked` (`bool`), `WasTargetKilled` (`bool`).
3. **`MegaCrit.Sts2.Core.Commands.CreatureCmd` & `AttackCommand`**:
   - `CreatureCmd.Damage(...)` overloads take `(PlayerChoiceContext choiceContext, Creature/IEnumerable<Creature> target(s), decimal/DamageVar amount, ValueProp props, Creature dealer, CardModel cardSource, CardPlay cardPlay, ...)`.
   - `AttackCommand.FromCard(CardModel card, CardPlay cardPlay)` and `AttackCommand.FromOsty(Creature osty, CardModel card, CardPlay cardPlay)` set `ModelSource` and `CardPlay`, firing `Hook.BeforeAttack` / `Hook.AfterAttack`.
4. **`MegaCrit.Sts2.Core.Hooks.Hook`**:
   - `AfterDamageGiven(PlayerChoiceContext, ICombatState, Creature dealer, DamageResult results, ValueProp props, Creature target, CardModel cardSource)`
   - `AfterDamageReceived(PlayerChoiceContext, IRunState, ICombatState, Creature target, DamageResult result, ValueProp props, Creature dealer, CardModel cardSource)`
   - `BeforeCardPlayed(ICombatState, CardPlay)` / `AfterCardPlayed(ICombatState, PlayerChoiceContext, CardPlay)`
   - `AfterPowerAmountChanged(ICombatState, PlayerChoiceContext, PowerModel power, decimal amount, Creature applier, CardModel cardSource)`

### `NativeRun` Observation Points & Attribution Analysis

- `NativeObservation.Install()` (`tools/native-run/NativeObservation.cs:16-21`) already hooks `CombatHistory.Clear` and subscribes to `CombatManager.Instance.History.Changed` (`HistoryChanged()`, lines 59-75), reading every new `CombatHistoryEntry` sequentially via `historyIndex` without touching RNG or game state.
- **Direct card damage (`CardSource != null`)**:
  - When a card directly executes `AttackCommand.FromCard` / `FromOsty` or `CreatureCmd.Damage(..., cardSource, ...)`, `DamageReceivedEntry.CardSource` is populated with the exact `CardModel` instance (and when inside `CardPlayStartedEntry`..`CardPlayFinishedEntry`, the active `CardPlay` provides `PlayIndex`/`PlayCount` and target context).
  - Recommended primary metric: `Result.UnblockedDamage` (net HP removed from enemy, excluding overkill), with `Result.OverkillDamage` and `Result.BlockedDamage` (enemy block broken) optionally exposed as secondary columns.
- **Indirect damage (`CardSource == null`: Powers, Poison, Orbs, Minions/Pets, Relics)**:
  - **Empirical finding from `sts2.dll` metadata and `NativeDeathObservation.cs:27`**:
    - `PoisonPower.Trigger()` (`AfterSideTurnStart`), `OrbModel` (`LightningOrb.ApplyLightningDamage`, `DarkOrb.Evoke`, `BeforeTurnEndOrbTrigger`), `ThornsPower.BeforeDamageReceived`, and autonomous minion/pet turns (`Creature.TakeTurn`) invoke `CreatureCmd.Damage` **without a `CardModel` (`CardSource == null`)**.
    - Likewise, `NativeDeathObservation.cs:27` and `NativeDeathContract.cs:53` already record `"not-recorded-by-native-damage-history"` because `DamageReceivedEntry` does not store the triggering power/orb/relic object itself!
  - **Recommended two-tier attribution design (zero combat mirror required)**:
    1. **Tier 1 — Exact Native Source Attribution (always exact)**:
       - **Direct Card**: `DamageReceivedEntry.CardSource != null` -> attribute to `CardSource.Id` (and `CardSource.CurrentUpgradeLevel`).
       - **Indirect Trigger Context**: When `CardSource == null` (and `Receiver.IsEnemy` or `Receiver` is not the player), identify the live runtime trigger frame via lightweight prefix/postfix scopes on:
         - `PowerModel` turn/damage hooks or `PoisonPower.Trigger` (`activePowerModel`),
         - `OrbModel.Passive` / `OrbModel.Evoke` (`activeOrbModel`),
         - `Creature.TakeTurn` / `Dealer.IsPet == true` (`Dealer.Monster.Id` for minions/Osty/Mod pets),
         - or enclosing `CardPlayStarted`..`CardPlayFinished` if triggered synchronously by a card play (e.g., an orb evoke triggered by `Zap`/`Dualcast`, or a Mod card triggering a minion strike).
       - This cleanly separates `direct_card_damage` from `indirect_damage_by_source` (`POWER.*`, `ORB.*`, `MINION.*`, `RELIC.*`).
    2. **Tier 2 — Optional Card-Applied Stack/Slot Provenance Ledger (derived metric)**:
       - If a Mod author wants Poison/Burn/Orb damage credited back to the cards that *applied* the stacks or *channeled* the orbs, hook `Hook.AfterPowerAmountChanged(..., PowerModel power, decimal amount, Creature applier, CardModel cardSource)` (which **does** receive `CardModel cardSource`!) and `OrbCmd.Channel` / `Hook.AfterSummon` inside the active `CardPlay` scope to track stack/slot share per `CardModel`, and apportion Tier-1 `PowerModel`/`OrbModel` damage proportionally. Label this explicitly as `derived_indirect_card_damage` so it is never conflated with exact Tier-1 direct damage.

---

## (c) Per-Card Block Gained and Incoming-Damage Absorption (Effective Block Accounting)

### Native STS2 APIs (`sts2.dll` `v0.114.0`)

- **Block gained**:
  - `MegaCrit.Sts2.Core.Combat.History.Entries.BlockGainedEntry`: `Amount` (`int`), `Receiver` (`Creature`), `Props` (`ValueProp`), `CardPlay` (`CardPlay`, non-null for card plays, `null` for Frost Orbs / Metallicize / Plating / Orichalcum / etc.), `Actor` (`Creature`), `RoundNumber`, `CurrentSide`.
  - `Hook.BeforeBlockGained` / `Hook.AfterBlockGained(ICombatState combatState, Creature creature, decimal amount, ValueProp props, CardModel cardSource)` — note `AfterBlockGained` carries `CardModel cardSource` directly (even outside `CardPlay` if triggered by a card effect like `OnTurnEndInHand`).
  - `CreatureCmd.GainBlock(Creature creature, decimal amount, ValueProp props, CardPlay cardPlay, bool fast)`.
- **Incoming-damage absorption**:
  - `DamageReceivedEntry.Result.BlockedDamage` (`int`) on `Receiver == player.Creature` (summed across all hits in the turn).
  - `Creature.DamageBlockInternal(decimal amount, ValueProp props, bool dryRun)` & `Hook.AfterBlockBroken(ICombatState, PlayerChoiceContext, Creature target, Creature breaker)`.
- **Non-damage block loss vs. turn-end block decay**:
  - Explicit block removal: `CreatureCmd.LoseBlock(PlayerChoiceContext, Creature target, decimal amount, Creature remover)` -> `Creature.LoseBlockInternal(decimal amount)`.
  - Turn-end block clear / retention: `Creature.ClearBlock()` checks `Hook.ShouldClearBlock(combatState, creature, ref preventer)`.
    - If cleared: `Hook.AfterBlockCleared(ICombatState, Creature)` fires.
    - If retained (e.g., Barricade / Blur / Calipers): `Hook.AfterPreventingBlockClear(ICombatState, AbstractModel preventer, Creature)` fires.
  - Real-time scalar delta: `Creature.Block` (`int`) and `Creature.BlockChanged` (`Action<int, int>` — `(oldBlock, newBlock)`).

### `NativeRun` Observation Points & Effective-Block Accounting Rule

- Currently, `NativeEvidence.Review` (`tools/native-run/NativeEvidence.cs:146-150,228`) reads `DamageReceivedEntry.Result.BlockedDamage` and `BlockGainedEntry.Amount` only as run-wide totals.
- **How absorption vs. decay is distinguished natively**:
  - Any `BlockedDamage > 0` in `DamageReceivedEntry` (where `Receiver == player.Creature`) is confirmed **damage-absorbed block**.
  - Any drop in `Creature.Block` observed via `Hook.AfterBlockCleared` or `Creature.BlockChanged(old, new)` *outside* `DamageReceivedEntry` and `CreatureCmd.LoseBlock` is **turn-end block decay**.
- **Does multi-card block attribution in a single turn need an explicit accounting rule?**
  - **Yes — mandatory.** `Creature.Block` in `sts2.dll` is a single scalar `int` with no per-source block layers or queue in `Creature` or `CombatHistory`. When multiple cards (e.g. `Defend` +5, `Shrug It Off` +8) and/or powers/orbs (`FrostOrb` +2) grant block in the same turn and enemies deal 10 damage (absorbing 10, decaying 5 at `AfterBlockCleared`), STS2 itself does not specify which card's 5 block was absorbed vs. decayed.
  - **Recommended Explicit Accounting Rule (`Proportional Turn-Pool Attribution`)**:
    1. Track a per-turn player block pool `P_t` composed of `(source_key -> amount)` entries from `Hook.AfterBlockGained` / `BlockGainedEntry` (distinguishing `CardModel` sources vs. `NON_CARD` sources such as Powers/Orbs/Relics, plus `CARRYOVER` retained across `ShouldClearBlock == false`).
    2. Sum `absorbed_t = sum(DamageReceivedEntry.Result.BlockedDamage)` for `Receiver == player.Creature` before the next `AfterBlockCleared` / turn-start clear boundary.
    3. For each source `s` in `P_t`, attribute `effective_block_t(s) = absorbed_t * (P_t[s] / sum(P_t))` (capped at `P_t[s]`, and excluding `CreatureCmd.LoseBlock` if any).
    4. If `AfterPreventingBlockClear` fires with remaining block `R_t > 0`, carry `CARRYOVER[s] = R_t * (P_t[s] / sum(P_t))` into turn `t+1` (or track `CARRYOVER` as its own bucket so single-turn card attribution stays bounded to `[0, block_gained]`).
    5. Report **both** `raw_block_gained(card)` and `effective_block_absorbed(card)` (plus `effective_block_ratio = effective / raw`) so Mod authors see both nominal and absorbed block without ambiguity.

---

## (d) Per-Encounter HP Loss, Turn Counts, Outcomes, and Exceptions / Softlocks (Zero RNG/State Perturbation)

### 1. Per-Encounter HP Loss, Turn Counts, and Combat Outcomes

**Native STS2 APIs (`sts2.dll` `v0.114.0`):**
- **Live Combat State & Events**:
  - Turn counts: `CombatState.RoundNumber` (`int`) and `PlayerCombatState.TurnNumber` (`int`), updated synchronously around `CombatManager.TurnStarted` / `CombatManager.TurnEnded` (`Action<CombatState>`) and `Hook.BeforeSideTurnStart` / `Hook.AfterSideTurnEnd`.
  - Per-encounter HP loss:
    - Net HP delta across combat (`startHp - endHp`, plus `Creature.CurrentHpChanged` `Action<int, int>`).
    - Damage-only HP loss: sum of `DamageReceivedEntry.Result.UnblockedDamage` where `Receiver == player.Creature` (automatically excludes healing and max-HP gains).
  - Combat outcomes:
    - Victory: `CombatManager.Instance.CombatWon` (`Action<CombatRoom>`), `CombatManager.Instance.CombatEnded` (`Action<CombatRoom>`), `Hook.AfterCombatVictory`, `Hook.AfterCombatEnd`.
    - Defeat / Death: `CombatManager.ProcessPendingLoss(CombatTurnState)` (private), `Creature.Died` (`Action<Creature>`), `Hook.BeforeDeath` / `Hook.AfterDeath`, `DamageReceivedEntry` with `Result.WasTargetKilled && Receiver == player.Creature`.
- **Native RunHistory / MapPointHistory**:
  - `MapPointRoomHistoryEntry` stores `RoomType`, `ModelId` (encounter), `MonsterIds`, and **`TurnsTaken` (`int`)**.
  - `PlayerMapPointHistoryEntry` stores **`DamageTaken` (`int`)**, `HpHealed`, `CurrentHp`, `MaxHp`, `MaxHpLost`, `MaxHpGained`.
  - `EncounterMetric` (`MegaCrit.Sts2.Core.Runs.Metrics.EncounterMetric`) stores `{ id, damage, turns }`.
  - **Caveat**: `RunManager.UpdatePlayerStatsInMapPointHistory()` checks `TestMode.IsOn` (`NativeMerchantEconomy.cs:30`). Computing per-encounter `TurnsTaken` and `DamageTaken` directly from `CombatState.RoundNumber` + `DamageReceivedEntry` + `CombatWon`/`ProcessPendingLoss` avoids transpiling `UpdatePlayerStatsInMapPointHistory` and works identically in both `Encounter cohort` and `Full-run cohort`.

### 2. Unhandled Exceptions and Softlocks Without Perturbing RNG or Game State

**Native STS2 APIs & `NativeRun` Guards:**
- **Async & Unobserved Exceptions**:
  - `MegaCrit.Sts2.Core.Helpers.TaskHelper.UnobservedFault` (`static event Action<Exception>`): subscribed by `NativeHost.Install()` (`tools/native-run/NativeHost.cs:67-68`) to capture exceptions thrown inside `TaskHelper.RunSafely(...)` fire-and-forget tasks (otherwise silently swallowed).
  - `AppDomain.CurrentDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` (observed in `NativeFoundationModLoop.cs:936-937`).
  - `EventOption.Chosen` / `EventSynchronizer.AwaitPendingOptionTasks()` wrapper (`NativeObservation.cs:20,25-30`) captures event option task faults (`task-fault`) before propagation.
  - `NativeHost.Ensure()` (`tools/native-run/NativeHost.cs:144-148`) surfaces accumulated `Faults` as `AggregateException`.
- **Softlocks & Stalls**:
  - `CardSelectCmd.ReportSoftlock` — patched by `NativeChoices.Install()` (`tools/native-run/NativeChoices.cs:173,206`) to record an `InvalidOperationException` and emit `selection-fault` whenever a native card selection prompt has 0 legal cards or reaches a softlock path.
  - **Action-loop & decision-budget watchdogs**:
    - `MainLoopContext.RunUntilCompleted(task, timeout, name)` (`Program.cs:179`) detects hanging `ActionExecutor.FinishedExecutingActions()`, `EventSynchronizer.AwaitPendingOptionTasks()`, or `EnterMapCoord` tasks.
    - `Program.Ready()` (`Program.cs:180-188`) polls for `CombatManager.IsInProgress && CurrentSide == Player && Phase == PlayerTurnPhase.Play` under a bounded deadline (catches enemy-turn or phase-transition hangs).
    - Iteration caps prevent infinite card-generation/play/reward/room loops: `1000` combat actions (`Program.cs:233`), `32` reward/room choices (`NativeRewards.cs:103`, `NativeRooms.cs:61`), `16` nested choice depth / `128` choices per root (`NativeChoices.cs:86`), and `NativeFullRun.CheckCounts` global action/wall-clock caps (`NativeFullRun.cs:28-30`).
- **Zero RNG / Game-State Perturbation Guarantee**:
  - All combat telemetry listeners (`CombatHistory.Changed`, `CombatManager.CombatWon`/`CombatEnded`/`TurnStarted`/`TurnEnded`, `Hook.AfterBlockGained`/`AfterBlockCleared`/`AfterPowerAmountChanged`/`AfterItemPurchased`, `TaskHelper.UnobservedFault`) read only already-instantiated references and scalar properties (`ModelId`, `CurrentUpgradeLevel`, `DamageResult`, `Amount`, `RoundNumber`, `CurrentHp`, `Block`). None invoke `Rng`, `CardFactory`, `ModelDb` mutable cloning, or `CardCmd`/`CreatureCmd`.
  - Per [ADR-0013](../adr/0013-mod-developer-workbench-dual-mode-architecture.md) and [Defense Boundary Policy](../architecture/DEFENSE_BOUNDARY_POLICY.md):
    - In **`Stats cohort mode`**, omit `Program.StateStamp()` / per-step `State()` JSON serialization and `trace.jsonl` writes (aggregating telemetry counters in memory across `CombatHistory.Changed` + `AfterBlockGained` + `AfterBlockCleared` + `AfterPowerAmountChanged` + `NativeRewards`/`NativeMerchant`/`NativeRooms` callbacks), while keeping `MemorySaveStore`, `SkipTelemetry`, `SkipReplay`, `SkipProgress`, and `TaskHelper.UnobservedFault`.
    - In **`Audit repro mode`**, enable full `Program.Observe` + `State()` + `trace.jsonl` + sanitized diagnostic bundle export on the exact failing/anomalous seed.
