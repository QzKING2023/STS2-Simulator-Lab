// PROTOTYPE (throwaway benchmark for Wayfinder #65)
// Solver-free, trace-free native drivers for Encounter cohort and Full-run cohort workloads.
using System.Diagnostics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace OfflineSearchHarness;

internal sealed record TaskOutcome(
    int Index,
    string Seed,
    string Outcome,
    string? FlowStopSubtype,
    string? Error,
    int Act,
    int Floor,
    int FinalHp,
    int CombatsCompleted,
    int TurnsTotal,
    int CardsPlayed,
    int DirectDamage,
    int IndirectDamage,
    int BlockGained,
    int UnblockedDamageTaken,
    double ExecMs,
    double ResetMs);

internal static class BenchDriver
{
    private const int MaxCombatActions = 240;
    private const int MaxCombatTurns = 60;
    private const int MaxRoomsPerAct = 28;
    private static readonly TimeSpan ActionTimeout = TimeSpan.FromSeconds(5);

    internal static EncounterModel ResolveEncounter(string? filter)
    {
        var all = ModelDb.AllEncounters.ToArray();
        if (!string.IsNullOrWhiteSpace(filter))
        {
            var match = all.FirstOrDefault(e =>
                e.Id.ToString().Contains(filter, StringComparison.OrdinalIgnoreCase)
                || e.GetType().Name.Contains(filter, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;
            throw new ArgumentException($"No EncounterModel matched '{filter}'. Sample ids: {string.Join(", ", all.Take(10).Select(e => e.Id))}");
        }

        // Deterministic default: pick a standard Act 1 normal/weak combat encounter.
        return all.FirstOrDefault(e => e.GetType().Name == "NibbitsWeak")
            ?? all.Where(e => e.RoomType == RoomType.Monster)
                  .OrderBy(e => e.Id.ToString(), StringComparer.Ordinal)
                  .First();
    }

    internal static TaskOutcome RunEncounter(int index, string seed, EncounterModel encounter, string workerRoot)
    {
        var sw = Stopwatch.StartNew();
        RunState? run = null;
        Player? player = null;
        int turns = 0;
        int combats = 0;
        string outcome = "FlowStop";
        string? subtype = null;
        string? error = null;

        var previousRewardSelector = RewardsSet.testSelector;
        try
        {
            var unlock = SaveManager.Instance.GenerateUnlockStateFromProgress();
            var character = ModelDb.Character<Ironclad>();
            player = Player.CreateForNewRun(character, unlock, 1uL);
            Program.CurrentPlayer = player;
            var acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
            run = RunState.CreateForNewRun([player], acts, [], GameMode.Standard, false, 0, seed);

            var manager = RunManager.Instance;
            RewardsSet.testSelector = CreateRewardSelector(manager, player);
            manager.SetUpNewSingleplayer(run, shouldSave: false);
            Await(manager.FinalizeStartingRelics(), "FinalizeStartingRelics");
            manager.Launch();

            Await(manager.EnterRoomDebug(encounter.RoomType, model: encounter.ToMutable(), showTransition: false), "EnterRoomDebug");
            if (run.CurrentRoom is not CombatRoom combatRoom)
                throw new InvalidOperationException($"EnterRoomDebug did not enter CombatRoom (got {run.CurrentRoom?.GetType().Name ?? "null"}).");

            var battleResult = RunCombat(run, player, out int battleTurns);
            turns = battleTurns;
            if (battleResult == "BattleVictory")
            {
                combats = 1;
                outcome = "BattleVictory";
                Await(combatRoom.Exit(run), "CombatRoom.Exit");
            }
            else if (battleResult == "Death")
            {
                outcome = "Death";
            }
            else
            {
                outcome = "FlowStop";
                subtype = battleResult;
            }
            BenchHost.EnsureOfflineInvariants();
        }
        catch (BenchSoftlockException ex)
        {
            outcome = "FlowStop";
            subtype = "Softlock";
            error = ex.Message;
        }
        catch (TimeoutException ex)
        {
            outcome = "FlowStop";
            subtype = "BudgetExhausted";
            error = ex.Message;
        }
        catch (NotSupportedException ex)
        {
            outcome = "FlowStop";
            subtype = "Unsupported";
            error = ex.Message;
        }
        catch (Exception ex)
        {
            outcome = "FlowStop";
            subtype = "Crash";
            error = $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            RewardsSet.testSelector = previousRewardSelector;
        }

        sw.Stop();
        double execMs = sw.Elapsed.TotalMilliseconds;
        var cardsPlayed = BenchHost.Telemetry.CardsPlayed;
        var directDamage = BenchHost.Telemetry.DirectDamage;
        var indirectDamage = BenchHost.Telemetry.IndirectDamage;
        var blockGained = BenchHost.Telemetry.BlockGained;
        var unblockedDamageTaken = BenchHost.Telemetry.UnblockedDamageTaken;

        var resetSw = Stopwatch.StartNew();
        BenchHost.ResetRunScope(workerRoot);
        resetSw.Stop();

        return new TaskOutcome(
            index,
            seed,
            outcome,
            subtype,
            error,
            run?.CurrentActIndex ?? 0,
            run?.TotalFloor ?? 0,
            player?.Creature.CurrentHp ?? 0,
            combats,
            turns,
            cardsPlayed,
            directDamage,
            indirectDamage,
            blockGained,
            unblockedDamageTaken,
            Math.Round(execMs, 3),
            Math.Round(resetSw.Elapsed.TotalMilliseconds, 3));
    }

    internal static TaskOutcome RunFullRun(int index, string seed, string workerRoot)
    {
        var sw = Stopwatch.StartNew();
        RunState? run = null;
        Player? player = null;
        int totalTurns = 0;
        int combatsCompleted = 0;
        string outcome = "FlowStop";
        string? subtype = null;
        string? error = null;

        var previousRewardSelector = RewardsSet.testSelector;
        try
        {
            var unlock = SaveManager.Instance.GenerateUnlockStateFromProgress();
            var character = ModelDb.Character<Ironclad>();
            player = Player.CreateForNewRun(character, unlock, 1uL);
            Program.CurrentPlayer = player;
            var acts = ActModel.GetDefaultList().Select(a => a.ToMutable()).ToList();
            run = RunState.CreateForNewRun([player], acts, [], GameMode.Standard, false, 0, seed);

            var manager = RunManager.Instance;
            RewardsSet.testSelector = CreateRewardSelector(manager, player);
            manager.SetUpNewSingleplayer(run, shouldSave: false);
            Await(manager.FinalizeStartingRelics(), "FinalizeStartingRelics");
            manager.Launch();
            Await(manager.EnterAct(0, false), "EnterAct(0)");

            // Neow opening event
            if (run.CurrentRoom is EventRoom)
                ResolveEventRoom(run, player, ref combatsCompleted, ref totalTurns, out _);

            bool dead = false;
            bool won = false;

            for (int actIdx = 0; actIdx < run.Acts.Count && !dead && !won; actIdx++)
            {
                // Act 1 & 2 start on MapRoom with CurrentMapPoint == null -> enter StartingMapPoint (Ancient)
                if (run.CurrentMapPoint is null && run.CurrentRoom is MapRoom)
                {
                    var start = run.Map.StartingMapPoint;
                    Await(manager.EnterMapCoord(start.coord), "EnterNextActStart");
                    if (run.CurrentRoom is EventRoom)
                    {
                        ResolveEventRoom(run, player, ref combatsCompleted, ref totalTurns, out dead);
                        if (dead) break;
                    }
                    else if (run.CurrentRoom is CombatRoom)
                    {
                        var r = HandleCombatAndRewards(run, player, ref combatsCompleted, ref totalTurns);
                        if (r == "Death") { dead = true; break; }
                    }
                }

                for (int step = 0; step < MaxRoomsPerAct && !dead && !won; step++)
                {
                    if (!Hook.ShouldProceedToNextMapPoint(run))
                        throw new NotSupportedException("Hook.ShouldProceedToNextMapPoint returned false.");

                    var current = run.CurrentMapPoint ?? throw new NotSupportedException("Missing CurrentMapPoint.");
                    if (current.Children.Count == 0)
                        throw new NotSupportedException("No map children before boss.");

                    var next = ChooseNextMapPoint(current, player);
                    Await(manager.EnterMapCoord(next.coord), "EnterMapCoord");

                    if (run.CurrentRoom is CombatRoom combatRoom)
                    {
                        bool isBoss = combatRoom.Encounter.RoomType == RoomType.Boss;
                        var res = HandleCombatAndRewards(run, player, ref combatsCompleted, ref totalTurns);
                        if (res == "Death") { dead = true; break; }
                        if (res != "BattleVictory")
                            throw new TimeoutException($"Combat ended with {res}");

                        if (isBoss)
                        {
                            AdvanceActOrFinish(run, player, out won);
                            break;
                        }
                    }
                    else if (run.CurrentRoom is RestSiteRoom restRoom)
                    {
                        ResolveRestRoom(restRoom, player);
                    }
                    else if (run.CurrentRoom is EventRoom)
                    {
                        ResolveEventRoom(run, player, ref combatsCompleted, ref totalTurns, out dead);
                        if (dead) break;
                    }
                    else if (run.CurrentRoom is TreasureRoom treasureRoom)
                    {
                        ResolveTreasureRoom(run, treasureRoom, player);
                    }
                    else if (run.CurrentRoom is MerchantRoom)
                    {
                        ResolveMerchantRoom(player);
                    }
                    else
                    {
                        throw new NotSupportedException($"Unsupported room type: {run.CurrentRoom?.GetType().Name}");
                    }
                }
            }

            if (won || (BenchHost.WinReturns > 0 && BenchHost.RunWon))
                outcome = "RunVictory";
            else if (dead || player.Creature.CurrentHp <= 0 || BenchHost.BattleLosses > 0)
                outcome = "Death";
            else
            {
                outcome = "FlowStop";
                subtype = "BudgetExhausted";
                error = $"Run stopped without terminal at Act {run.CurrentActIndex} Floor {run.TotalFloor}.";
            }

            BenchHost.EnsureOfflineInvariants();
        }
        catch (BenchSoftlockException ex)
        {
            outcome = "FlowStop";
            subtype = "Softlock";
            error = ex.Message;
        }
        catch (TimeoutException ex)
        {
            outcome = "FlowStop";
            subtype = "BudgetExhausted";
            error = ex.Message;
        }
        catch (NotSupportedException ex)
        {
            outcome = "FlowStop";
            subtype = "Unsupported";
            error = ex.Message;
        }
        catch (Exception ex)
        {
            outcome = "FlowStop";
            subtype = "Crash";
            error = $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            RewardsSet.testSelector = previousRewardSelector;
        }

        sw.Stop();
        double execMs = sw.Elapsed.TotalMilliseconds;
        var cardsPlayed = BenchHost.Telemetry.CardsPlayed;
        var directDamage = BenchHost.Telemetry.DirectDamage;
        var indirectDamage = BenchHost.Telemetry.IndirectDamage;
        var blockGained = BenchHost.Telemetry.BlockGained;
        var unblockedDamageTaken = BenchHost.Telemetry.UnblockedDamageTaken;

        var resetSw = Stopwatch.StartNew();
        BenchHost.ResetRunScope(workerRoot);
        resetSw.Stop();

        return new TaskOutcome(
            index,
            seed,
            outcome,
            subtype,
            error,
            run?.CurrentActIndex ?? 0,
            run?.TotalFloor ?? 0,
            player?.Creature.CurrentHp ?? 0,
            combatsCompleted,
            totalTurns,
            cardsPlayed,
            directDamage,
            indirectDamage,
            blockGained,
            unblockedDamageTaken,
            Math.Round(execMs, 3),
            Math.Round(resetSw.Elapsed.TotalMilliseconds, 3));
    }

    private static string HandleCombatAndRewards(RunState run, Player player, ref int combatsCompleted, ref int totalTurns)
    {
        var res = RunCombat(run, player, out int turns);
        totalTurns += turns;
        if (res != "BattleVictory")
            return res;
        combatsCompleted++;
        ResolveCombatRewards(run, player);
        return "BattleVictory";
    }

    private static string RunCombat(RunState run, Player player, out int turnsTaken)
    {
        turnsTaken = 0;
        var manager = RunManager.Instance;
        int victoriesBefore = BenchHost.BattleVictories;
        int lossesBefore = BenchHost.BattleLosses;

        string boundary = WaitCombatBoundary(player, victoriesBefore, lossesBefore);
        if (boundary == "Death") return "Death";
        if (boundary == "BattleVictory") return "BattleVictory";

        var combat = CombatManager.Instance.DebugOnlyGetState()!;
        int actions = 0;

        while (CombatManager.Instance.IsInProgress)
        {
            if (++actions > MaxCombatActions)
                throw new TimeoutException($"Combat action budget {MaxCombatActions} exceeded.");

            var pcs = player.PlayerCombatState!;
            turnsTaken = Math.Max(turnsTaken, pcs.TurnNumber);
            if (pcs.TurnNumber > MaxCombatTurns)
                throw new TimeoutException($"Combat turn budget {MaxCombatTurns} exceeded.");

            var choice = ChooseVisibleCombatAction(combat, player, pcs);
            if (choice is { Card: not null })
            {
                if (!choice.Value.Card.TryManualPlay(choice.Value.Target))
                    throw new InvalidOperationException($"Native rejected card play: {choice.Value.Card.Id}");
                Await(manager.ActionExecutor.FinishedExecutingActions(), "PlayCard");
            }
            else
            {
                int turn = pcs.TurnNumber;
                CombatManager.Instance.OnEndedTurnLocally();
                manager.ActionQueueSynchronizer.RequestEnqueue(new EndPlayerTurnAction(player, turn));
                Await(manager.ActionExecutor.FinishedExecutingActions(), "EndTurn");
            }

            boundary = WaitCombatBoundary(player, victoriesBefore, lossesBefore);
            if (boundary == "Death") return "Death";
            if (boundary == "BattleVictory") return "BattleVictory";
        }

        if (BenchHost.BattleLosses > lossesBefore || player.Creature.CurrentHp <= 0)
            return "Death";
        return BenchHost.BattleVictories > victoriesBefore ? "BattleVictory" : "BudgetExhausted";
    }

    private static (CardModel? Card, Creature? Target)? ChooseVisibleCombatAction(CombatState combat, Player player, PlayerCombatState pcs)
    {
        bool incomingAttack = false;
        foreach (var e in combat.Enemies)
        {
            if (e.IsAlive && e.Monster?.IntendsToAttack == true)
            {
                incomingAttack = true;
                break;
            }
        }

        bool wantBlock = incomingAttack && player.Creature.Block < 12;
        CardModel? bestCard = null;
        Creature? bestTarget = null;
        int bestScore = int.MinValue;

        foreach (var card in pcs.Hand.Cards)
        {
            // Try untargeted first
            if (card.CanPlayTargeting(null))
            {
                int score = ScoreCard(card, null, wantBlock);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCard = card;
                    bestTarget = null;
                }
            }

            foreach (var creature in combat.Creatures)
            {
                if (!card.CanPlayTargeting(creature))
                    continue;
                int score = ScoreCard(card, creature, wantBlock);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCard = card;
                    bestTarget = creature;
                }
            }
        }

        return bestCard is null ? null : (bestCard, bestTarget);
    }

    private static int ScoreCard(CardModel card, Creature? target, bool wantBlock)
    {
        int score = 0;
        if (card.Type == CardType.Power) score += 85;
        else if (card.Type == CardType.Attack)
        {
            score += wantBlock ? 60 : 90;
            if (card.Id.ToString() == "CARD.BASH") score += 20;
            if (target is not null && target.IsEnemy && target.IsAlive)
                score += Math.Max(0, 40 - Math.Min(40, target.CurrentHp / 3)); // Focus lower-HP enemy
        }
        else if (card.Type == CardType.Skill)
        {
            bool isDefendLike = card.Id.ToString().Contains("DEFEND", StringComparison.OrdinalIgnoreCase)
                || card.Id.ToString().Contains("SHRUG", StringComparison.OrdinalIgnoreCase)
                || card.Id.ToString().Contains("ARMAMENT", StringComparison.OrdinalIgnoreCase);
            score += wantBlock && isDefendLike ? 105 : 45;
        }
        else
        {
            score += 10;
        }
        return score;
    }

    private static string WaitCombatBoundary(Player player, int victoriesBefore, int lossesBefore)
    {
        var deadline = DateTime.UtcNow + ActionTimeout;
        while (true)
        {
            BenchHost.EnsureOfflineInvariants();
            if (BenchHost.BattleLosses > lossesBefore || (player.Creature.CurrentHp <= 0 && !CombatManager.Instance.IsInProgress))
                return "Death";
            if (BenchHost.BattleVictories > victoriesBefore && !CombatManager.Instance.IsInProgress)
                return "BattleVictory";

            var c = CombatManager.Instance.DebugOnlyGetState();
            if (c is not null && CombatManager.Instance.IsInProgress && c.CurrentSide == CombatSide.Player && player.PlayerCombatState?.Phase == PlayerTurnPhase.Play)
                return "Play";

            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Timed out waiting for combat boundary.");
            BenchHost.Loop.Pump(TimeSpan.FromMilliseconds(2));
        }
    }

    private static void ResolveCombatRewards(RunState run, Player player)
    {
        var manager = RunManager.Instance;
        Await(RewardsCmd.OfferForRoomEnd(player, run.CurrentRoom!), "OfferForRoomEnd");
        manager.ProceedFromTerminalRewardsScreen();
    }

    private static Func<RewardsSet, Task> CreateRewardSelector(RunManager manager, Player player)
    {
        return async set =>
        {
            int guard = 0;
            while (!manager.RewardsSetSynchronizer.IsRewardsSetCompleted(set) && ++guard <= 24)
            {
                var remaining = set.Rewards.Where(r => !r.SuccessfullySelected).ToArray();
                if (remaining.Length == 0)
                    break;

                Reward? next = remaining.FirstOrDefault(r => r is GoldReward)
                    ?? remaining.FirstOrDefault(r => r is RelicReward)
                    ?? remaining.FirstOrDefault(r => r is PotionReward && player.HasOpenPotionSlots)
                    ?? (player.Deck.Cards.Count < 22 ? remaining.FirstOrDefault(r => r is CardReward or SpecialCardReward) : null);

                if (next is null)
                {
                    if (!set.DisallowSkipping)
                    {
                        manager.RewardsSetSynchronizer.SkipLocalRewardsSet();
                        break;
                    }
                    next = remaining[0];
                }

                bool ok = await manager.RewardsSetSynchronizer.SelectLocalReward(next);
                if (!ok)
                {
                    if (!set.DisallowSkipping)
                    {
                        manager.RewardsSetSynchronizer.SkipLocalRewardsSet();
                        break;
                    }
                    break;
                }
            }
        };
    }

    private static MapPoint ChooseNextMapPoint(MapPoint current, Player player)
    {
        bool lowHp = player.Creature.CurrentHp < player.Creature.MaxHp * 0.65m;
        return current.Children
            .OrderBy(p => p.PointType switch
            {
                MapPointType.Boss => 0,
                MapPointType.RestSite => lowHp ? 1 : 3,
                MapPointType.Treasure => 2,
                MapPointType.Monster => 4,
                MapPointType.Unknown => 5,
                MapPointType.Shop => player.Gold >= 150 ? 5 : 8,
                MapPointType.Elite => lowHp ? 20 : 12,
                _ => 10
            })
            .ThenBy(p => p.coord.col)
            .First();
    }

    private static void ResolveRestRoom(RestSiteRoom rest, Player player)
    {
        bool wantHeal = player.Creature.CurrentHp < player.Creature.MaxHp * 0.7m;
        int idx = rest.Options.ToList().FindIndex(o => o.OptionId == (wantHeal ? "HEAL" : "SMITH") && o.IsEnabled);
        if (idx < 0)
            idx = rest.Options.ToList().FindIndex(o => o.IsEnabled);
        if (idx >= 0)
            Await(RunManager.Instance.RestSiteSynchronizer.ChooseLocalOption(idx), "RestSiteOption");
    }

    private static void ResolveEventRoom(RunState run, Player player, ref int combatsCompleted, ref int totalTurns, out bool dead)
    {
        dead = false;
        var manager = RunManager.Instance;
        var ev = manager.EventSynchronizer.GetLocalEvent();
        for (int n = 0; n < 12 && !ev.IsFinished; n++)
        {
            var parentRoom = run.CurrentRoom;
            int idx = -1;
            for (int i = 0; i < ev.CurrentOptions.Count; i++)
            {
                if (!ev.CurrentOptions[i].IsLocked)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
                break;

            var option = ev.CurrentOptions[idx];
            if (option.IsProceed)
                Await(option.Chosen(), "EventProceed");
            else
            {
                manager.EventSynchronizer.ChooseLocalOption(idx);
                Await(manager.EventSynchronizer.AwaitPendingOptionTasks(), "EventOption");
            }

            if (!ReferenceEquals(parentRoom, run.CurrentRoom))
            {
                if (run.CurrentRoom is CombatRoom)
                {
                    var res = HandleCombatAndRewards(run, player, ref combatsCompleted, ref totalTurns);
                    if (res == "Death") { dead = true; return; }
                    if (run.CurrentRoom is not EventRoom)
                        return;
                    ev = manager.EventSynchronizer.GetLocalEvent();
                }
                else
                {
                    return;
                }
            }
        }
    }

    private static void ResolveTreasureRoom(RunState run, TreasureRoom room, Player player)
    {
        var manager = RunManager.Instance;
        var sync = manager.TreasureRoomRelicSynchronizer;
        Await(room.DoNormalRewards(), "TreasureNormalRewards");
        Await(room.DoExtraRewardsIfNeeded(), "TreasureExtraRewards");

        var candidates = sync.CurrentRelics?.ToArray();
        if (candidates is null || candidates.Length == 0)
            return;

        Task? obtainTask = null;
        void OnAwarded(List<RelicPickingResult> results, bool _)
        {
            obtainTask = ObtainAsync(results);
        }
        async Task ObtainAsync(List<RelicPickingResult> results)
        {
            foreach (var r in results.Where(x => ReferenceEquals(x.player, player)))
                await RelicCmd.Obtain(r.relic.ToMutable(), player);
        }

        sync.RelicsAwarded += OnAwarded;
        try
        {
            sync.PickRelicLocally(0);
            Await(manager.ActionExecutor.FinishedExecutingActions(), "TreasurePick");
            if (obtainTask is not null)
                Await(obtainTask, "TreasureObtain");
        }
        finally
        {
            sync.RelicsAwarded -= OnAwarded;
        }
    }

    private static void ResolveMerchantRoom(Player player)
    {
        var inventory = RunManager.Instance.MerchantSynchronizer.GetLocalInventory();
        for (int n = 0; n < 3; n++)
        {
            MerchantEntry? candidate = inventory.RelicEntries.FirstOrDefault(e => e.IsStocked && e.Cost <= player.Gold)
                ?? (MerchantEntry?)inventory.CardEntries.FirstOrDefault(e => e.IsStocked && e.Cost <= player.Gold && e.CreationResult is not null);
            if (candidate is null)
                break;
            var task = RunManager.Instance.MerchantSynchronizer.PurchaseLocalEntry(candidate);
            Await(task, "MerchantPurchase");
            if (!task.GetAwaiter().GetResult())
                break;
        }
    }

    private static void AdvanceActOrFinish(RunState run, Player player, out bool won)
    {
        won = false;
        var manager = RunManager.Instance;
        BenchHost.ActTask = null;
        manager.ActChangeSynchronizer.SetLocalPlayerReady();
        Await(manager.ActionExecutor.FinishedExecutingActions(), "ActReadyVote");

        var deadline = DateTime.UtcNow + ActionTimeout;
        while (BenchHost.ActTask is null)
        {
            BenchHost.EnsureOfflineInvariants();
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Act transition task did not start.");
            BenchHost.Loop.Pump(TimeSpan.FromMilliseconds(2));
        }
        Await(BenchHost.ActTask, "EnterNextAct");

        if (run.CurrentRoom is EventRoom evRoom && evRoom.CanonicalEvent is TheArchitect)
        {
            var ev = evRoom.LocalMutableEvent;
            BenchHost.DialogueTasks.Clear();
            ev.OnRoomEnter();
            if (BenchHost.DialogueTasks.Count > 0)
                Await(Task.WhenAll(BenchHost.DialogueTasks), "ArchitectDialogue");

            for (int n = 0; n < 24 && BenchHost.WinReturns == 0; n++)
            {
                var opt = ev.CurrentOptions.FirstOrDefault(o => !o.IsLocked);
                if (opt is null)
                    break;
                Await(opt.Chosen(), "ArchitectOption");
            }
            won = BenchHost.WinReturns > 0 && BenchHost.RunWon;
        }
    }

    private static void Await(Task task, string name)
    {
        BenchHost.Loop.RunUntilCompleted(task, ActionTimeout, name);
    }
}
