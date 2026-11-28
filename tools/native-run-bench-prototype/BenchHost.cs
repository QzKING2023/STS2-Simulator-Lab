// PROTOTYPE (throwaway benchmark for Wayfinder #65)
// Minimal Solver-free, trace-free offline headless host with clean ResetRunScope() for pooled workers.
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Platform.Steam;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Timeline;

namespace OfflineSearchHarness;

internal static partial class Program
{
    internal static Player? CurrentPlayer { get; set; }
}

internal sealed record BootTimings(
    double BypassesMs,
    double HeadlessGodotMs,
    double TripwireMs,
    double HostPatchesMs,
    double StaticStateMs,
    double TotalBootMs);

internal sealed class BenchSoftlockException(string message) : Exception(message);

internal static class BenchHost
{
    internal static readonly List<Exception> Faults = [];
    internal static readonly List<Task> DialogueTasks = [];
    internal static readonly BenchTelemetryAccumulator Telemetry = new();
    internal static MainLoopContext Loop { get; private set; } = null!;

    internal static int BattleVictories;
    internal static int BattleLosses;
    internal static int WinReturns;
    internal static bool RunWon;
    internal static bool SoftlockDetected;
    internal static Task? ActTask;
    internal static object? LastVictoriousRoom;

    private static bool _booted;
    private static readonly StatsCardSelector CardSelector = new();

    internal static BootTimings BootOnce(string workerRoot)
    {
        if (_booted)
            throw new InvalidOperationException("BenchHost.BootOnce already called.");

        var totalSw = Stopwatch.StartNew();
        BenchResolver.VerifyGame();

        Directory.CreateDirectory(workerRoot);
        HeadlessGodot.ConfigureRunRoot(workerRoot);

        Loop = new MainLoopContext();
        SynchronizationContext.SetSynchronizationContext(Loop);

        var sw = Stopwatch.StartNew();
        GameBootstrap.ApplyGodotBypasses();
        double bypassesMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        HeadlessGodot.Install(GameBootstrap.Harmony);
        GameBootstrap.SkipGodotNodeStaticConstructors();
        double headlessGodotMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        GodotNativeTripwire.Install();
        double tripwireMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        InstallMinimalOfflinePatches();
        double hostPatchesMs = sw.Elapsed.TotalMilliseconds;

        sw.Restart();
        GameBootstrap.InitializeStaticState();
        ConfigureFreshProgress();
        CardSelectorStack.SetTestSelector(CardSelector);
        CombatManager.Instance.History.Changed += Telemetry.OnHistoryChanged;
        EnsureOfflineInvariants();
        double staticStateMs = sw.Elapsed.TotalMilliseconds;

        _booted = true;
        return new BootTimings(
            Math.Round(bypassesMs, 2),
            Math.Round(headlessGodotMs, 2),
            Math.Round(tripwireMs, 2),
            Math.Round(hostPatchesMs, 2),
            Math.Round(staticStateMs, 2),
            Math.Round(totalSw.Elapsed.TotalMilliseconds, 2));
    }

    internal static void EnsureOfflineInvariants()
    {
        if (!TestMode.IsOn || SteamInitializer.Initialized || RunManager.Instance.ShouldSave || RunManager.Instance.DailyTime != null)
            throw new InvalidOperationException("Offline host isolation invariant failed.");
        if (AccessTools.Field(typeof(SaveManager), "_saveStore").GetValue(SaveManager.Instance) is not MemorySaveStore)
            throw new InvalidOperationException("Non-memory save backend detected.");
        if (NGame.Instance != null)
            throw new InvalidOperationException("Unexpected NGame UI instance.");
        if (Faults.Count > 0)
        {
            var copy = Faults.ToArray();
            Faults.Clear();
            throw new AggregateException("Native asynchronous fault(s) captured via TaskHelper.UnobservedFault", copy);
        }
        if (SoftlockDetected)
        {
            SoftlockDetected = false;
            throw new BenchSoftlockException("CardSelectCmd.ReportSoftlock triggered.");
        }
    }

    internal static void ResetRunScope(string workerRoot)
    {
        // 1. Stop and clean RunManager ActionExecutor without tearing down ModelDb or Harmony.
        ActionExecutor? actionExecutor = null;
        try
        {
            actionExecutor = RunManager.Instance.ActionExecutor;
            actionExecutor?.Unpause();
            actionExecutor?.Cancel();
        }
        catch { }
        try { RunManager.Instance.CleanUp(graceful: false); } catch { }
        try
        {
            actionExecutor?.Unpause();
            actionExecutor?.Cancel();
        }
        catch { }
        try
        {
            var task = actionExecutor?.FinishedExecutingActions();
            if (task is { IsCompleted: false })
                task.Wait(TimeSpan.FromSeconds(2));
        }
        catch { }
        try { actionExecutor?.Cancel(); } catch { }

        // 2. Reset combat state, history, and NetCombatCardDb without breaking persistent subscriptions.
        try { CombatManager.Instance.Reset(graceful: false); } catch { }
        try { CombatManager.Instance.History.Clear(); } catch { }
        try
        {
            var cardDb = NetCombatCardDb.Instance;
            cardDb.ClearCardsForTesting();
            if (AccessTools.Field(cardDb.GetType(), "_subscriptions")?.GetValue(cardDb) is System.Collections.IList subs)
                subs.Clear();
        }
        catch { }

        // 3. Reset in-memory SaveManager / Progress so no cross-run progress leaks.
        var store = new MemorySaveStore();
        _ = new MegaCrit.Sts2.Core.Saves.Migrations.MigrationManager(store);
        var saveManager = new SaveManager(store, forceSynchronous: true);
        SaveManager.MockInstanceForTesting(saveManager);
        saveManager.InitSettingsDataForTest();
        saveManager.InitPrefsDataForTest();
        ConfigureFreshProgress();

        // 4. Reset per-run host fields & pump any leftover callbacks.
        Program.CurrentPlayer = null;
        BattleVictories = 0;
        BattleLosses = 0;
        WinReturns = 0;
        RunWon = false;
        SoftlockDetected = false;
        ActTask = null;
        LastVictoriousRoom = null;
        Faults.Clear();
        DialogueTasks.Clear();
        Telemetry.ResetRun();

        SynchronizationContext.SetSynchronizationContext(Loop);
        Loop.Pump(TimeSpan.FromMilliseconds(1));

        // 5. Clear ephemeral files inside workerRoot/user (respecting reparse points).
        CleanUserDirectory(Path.Combine(workerRoot, "user"));
    }

    private static void ConfigureFreshProgress()
    {
        foreach (string epoch in EpochModel.AllEpochIds)
            SaveManager.Instance.Progress.ObtainEpochOverride(epoch, EpochState.Revealed);
        foreach (var epoch in SaveManager.Instance.Progress.Epochs)
            epoch.ObtainDate = 0;
        AccessTools.PropertySetter(typeof(ProgressState), nameof(ProgressState.UniqueId))!
            .Invoke(SaveManager.Instance.Progress, ["SIMULATORLAB_BENCH_PROFILE_1"]);
    }

    private static void CleanUserDirectory(string userDir)
    {
        if (!Directory.Exists(userDir))
            return;
        var dirInfo = new DirectoryInfo(userDir);
        if ((dirInfo.Attributes & FileAttributes.ReparsePoint) != 0)
            return;
        foreach (var file in dirInfo.EnumerateFiles())
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            try { file.Delete(); } catch { }
        }
        foreach (var sub in dirInfo.EnumerateDirectories())
        {
            if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            if (sub.Name is "cache" or "tmp")
            {
                CleanUserDirectory(sub.FullName);
                continue;
            }
            try { sub.Delete(recursive: true); } catch { }
        }
    }

    private static void InstallMinimalOfflinePatches()
    {
        var h = GameBootstrap.Harmony;

        void Prefix(MethodBase? target, string name)
        {
            if (target is null) throw new MissingMethodException($"Target missing for {name}");
            h.Patch(target, prefix: new HarmonyMethod(typeof(BenchHost), name));
        }
        void Postfix(MethodBase? target, string name)
        {
            if (target is null) throw new MissingMethodException($"Target missing for {name}");
            h.Patch(target, postfix: new HarmonyMethod(typeof(BenchHost), name));
        }

        // Offline isolation & zero telemetry
        Prefix(AccessTools.Method(typeof(RunManager), "WriteReplay", [typeof(bool)]), nameof(SkipBool));
        Prefix(AccessTools.Method(typeof(SaveManager).Assembly.GetType("MegaCrit.Sts2.Core.Saves.Managers.ProgressSaveManager", true)!, "SaveProgress", Type.EmptyTypes), nameof(SkipBool));
        var sentry = typeof(TaskHelper).Assembly.GetType("MegaCrit.Sts2.Core.Debug.SentryService", true)!;
        foreach (var method in sentry.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                     .Where(m => m.Name.StartsWith("Capture", StringComparison.Ordinal) && m.ReturnType == typeof(void)))
            Prefix(method, nameof(SkipBool));

        // Presentation-only asset/UI bypasses
        Prefix(AccessTools.Method(typeof(PreloadManager), "LoadRoomEventAssets"), nameof(CompletedTask));
        Prefix(AccessTools.Method(typeof(PreloadManager), "LoadRoomTreasureAssets"), nameof(CompletedTask));
        Prefix(AccessTools.Method(typeof(PreloadManager), "LoadRoomMerchantAssets"), nameof(CompletedTask));
        Prefix(AccessTools.PropertyGetter(typeof(EnchantmentModel), "Icon"), nameof(NullCompressedTexture));
        Prefix(AccessTools.PropertyGetter(typeof(PowerModel), "Icon"), nameof(NullTexture2D));
        Prefix(AccessTools.Method(typeof(AssetCache), "GetTexture2D"), nameof(NullTexture2D));
        Prefix(AccessTools.Method(typeof(AssetCache), "GetCompressedTexture2D"), nameof(NullCompressedTexture));
        Prefix(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet), "Clear"), nameof(SkipBool));
        Prefix(typeof(MegaCrit.Sts2.Core.ControllerInput.MegaInput).TypeInitializer, nameof(SkipBool));
        Prefix(AccessTools.DeclaredMethod(typeof(MegaCrit.Sts2.Core.MonsterMoves.Intents.StunIntent), "GetStaticHoverTip"), nameof(HeadlessStunTip));

        // Lifecycle & combat outcome hooks (pure counters, zero serialization)
        Prefix(typeof(CombatManager).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(m => m.Name == "EndCombatInternal" && m.GetParameters().Length == 1), nameof(OnBattleVictory));
        Postfix(AccessTools.Method(typeof(CombatManager), "ProcessPendingLoss"), nameof(OnBattleLoss));
        Postfix(AccessTools.Method(typeof(RunManager), "OnEnded", [typeof(bool)]), nameof(OnRunEnded));
        Postfix(AccessTools.Method(typeof(RunManager), "WinRun"), nameof(OnWinRun));
        Postfix(AccessTools.Method(typeof(RunManager), "EnterNextAct"), nameof(OnEnterNextAct));
        Prefix(AccessTools.Method(typeof(CombatHistory), "Clear"), nameof(OnHistoryClearing));

        // Card selection & softlock
        Prefix(AccessTools.Method(typeof(CardSelectCmd), "ReportSoftlock"), nameof(OnSoftlock));
        Prefix(AccessTools.Method(typeof(CardSelectCmd), "FromChooseACardScreen"), nameof(ChooseACardPrefix));
        var bundle = typeof(CardSelectCmd).GetMethod("FromChooseABundleScreen");
        if (bundle?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType is { } bundleSm)
        {
            var move = AccessTools.Method(bundleSm, "MoveNext");
            if (move is not null)
                h.Patch(move, transpiler: new HarmonyMethod(typeof(BenchHost), nameof(BundleTranspiler)));
        }

        // Act 2/3 & Architect headless null-receiver guards
        PatchNullAudioGuard(h, typeof(Rocket), nameof(Rocket.BeforeDeath));
        PatchNullAudioGuard(h, typeof(Crusher), nameof(Crusher.BeforeDeath));
        PatchSoulNexusGuard(h);
        PatchArchitectGuard(h);

        TaskHelper.UnobservedFault += ex => Faults.Add(ex);
    }

    private static void PatchNullAudioGuard(Harmony h, Type monsterType, string methodName)
    {
        var method = AccessTools.DeclaredMethod(monsterType, methodName);
        if (method is not null)
            h.Patch(method, transpiler: new HarmonyMethod(typeof(BenchHost), nameof(AudioNullTranspiler)));
    }

    private static void PatchSoulNexusGuard(Harmony h)
    {
        var method = AccessTools.DeclaredMethod(typeof(SoulNexus), "AfterDeath");
        if (method is not null)
            h.Patch(method, transpiler: new HarmonyMethod(typeof(BenchHost), nameof(SoulNexusTranspiler)));
    }

    private static void PatchArchitectGuard(Harmony h)
    {
        var original = AccessTools.Method(typeof(TheArchitect), "PlayCurrentLine");
        if (original is not null)
        {
            h.Patch(original, postfix: new HarmonyMethod(typeof(BenchHost), nameof(ArchitectDialogueAfter)));
            if (original.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType is { } sm)
            {
                var move = AccessTools.Method(sm, "MoveNext");
                if (move is not null)
                    h.Patch(move, transpiler: new HarmonyMethod(typeof(BenchHost), nameof(ArchitectTranspiler)));
            }
        }
        var bubble = AccessTools.Method(typeof(TheArchitect), "ShowSpeechBubble");
        if (bubble is not null)
            h.Patch(bubble, prefix: new HarmonyMethod(typeof(BenchHost), nameof(SkipBool)));
    }

    private static bool SkipBool() => false;
    private static bool CompletedTask(ref Task __result) { __result = Task.CompletedTask; return false; }
    private static bool NullTexture2D(ref Godot.Texture2D __result) { __result = null!; return false; }
    private static bool NullCompressedTexture(ref Godot.CompressedTexture2D __result) { __result = null!; return false; }
    private static bool HeadlessStunTip(ref HoverTip __result)
    {
        __result = new HoverTip(new LocString("intents", "STUN.title"), new LocString("intents", "STUN.description"), (Godot.Texture2D)null!);
        return false;
    }

    private static void OnBattleVictory()
    {
        LastVictoriousRoom = Program.CurrentPlayer?.RunState.CurrentRoom;
        BattleVictories++;
    }

    private static void OnBattleLoss()
    {
        if (!CombatManager.Instance.IsInProgress)
            BattleLosses++;
    }

    private static void OnRunEnded(bool __0) => RunWon = __0;
    private static void OnWinRun(ref Task __result) => __result = TrackWin(__result);
    private static async Task TrackWin(Task task) { await task; WinReturns++; }
    private static void OnEnterNextAct(ref Task __result) => ActTask = __result;
    private static void OnHistoryClearing() => Telemetry.OnHistoryClearing();
    private static void OnSoftlock() => SoftlockDetected = true;

    private static void ArchitectDialogueAfter(ref Task __result) => DialogueTasks.Add(__result);

    private static IEnumerable<CodeInstruction> AudioNullTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.DeclaredMethod(typeof(NAudioManager), nameof(NAudioManager.PlayOneShot), [typeof(string), typeof(float)]);
        foreach (var i in instructions)
        {
            if (i.Calls(original))
            {
                i.opcode = OpCodes.Call;
                i.operand = AccessTools.DeclaredMethod(typeof(BenchHost), nameof(SafePlayOneShot));
            }
            yield return i;
        }
    }

    private static void SafePlayOneShot(NAudioManager? receiver, string path, float volume)
    {
        receiver?.PlayOneShot(path, volume);
    }

    private static IEnumerable<CodeInstruction> SoulNexusTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var target = AccessTools.DeclaredMethod(typeof(NCombatRoom), nameof(NCombatRoom.GetCreatureNode), [typeof(Creature)]);
        foreach (var i in instructions)
        {
            if (i.Calls(target))
            {
                i.opcode = OpCodes.Call;
                i.operand = AccessTools.DeclaredMethod(typeof(BenchHost), nameof(SafeGetCreatureNode));
            }
            yield return i;
        }
    }

    private static NCreature? SafeGetCreatureNode(NCombatRoom? room, Creature creature) => room?.GetCreatureNode(creature);

    private static IEnumerable<CodeInstruction> ArchitectTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var getSpeaker = AccessTools.Method(typeof(TheArchitect), "GetSpeaker");
        for (int i = 0; i + 4 < code.Count; i++)
        {
            if (code[i].Calls(getSpeaker)
                && code[i + 1].opcode == OpCodes.Stfld
                && code[i + 3].opcode == OpCodes.Ldfld
                && Equals(code[i + 1].operand, code[i + 3].operand)
                && (code[i + 4].opcode == OpCodes.Brtrue_S || code[i + 4].opcode == OpCodes.Brtrue))
            {
                code.Insert(i + 4, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BenchHost), nameof(HasSpeaker))));
                break;
            }
        }
        return code;
    }

    private static bool HasSpeaker(Creature? speaker) => speaker != null || NGame.Instance == null;

    private static bool ChooseACardPrefix(object[] __args, ref Task<CardModel?> __result)
    {
        var cards = (IReadOnlyList<CardModel>)__args[1];
        var player = (Player)__args[2];
        bool canSkip = (bool)__args[3];
        __result = ChooseACardAsync(cards, player, canSkip);
        return false;
    }

    private static async Task<CardModel?> ChooseACardAsync(IReadOnlyList<CardModel> cards, Player player, bool canSkip)
    {
        if (cards.Count == 0)
        {
            SoftlockDetected = true;
            return null;
        }
        AccessTools.Method(typeof(CardSelectCmd), "UndoEndTurnIfNecessary")?.Invoke(null, [player]);
        var selected = (await CardSelector.GetSelectedCards(cards, canSkip ? 0 : 1, 1)).FirstOrDefault();
        AccessTools.Method(typeof(CardSelectCmd), "LogChoice")?.Invoke(null, [player, new CardModel?[] { selected }]);
        return selected;
    }

    private static IEnumerable<CodeInstruction> BundleTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        for (int i = 1; i < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Callvirt
                && code[i].operand is MethodInfo m
                && m.Name == "get_Item"
                && m.DeclaringType == typeof(IReadOnlyList<IReadOnlyList<CardModel>>)
                && code[i - 1].opcode == OpCodes.Ldc_I4_0)
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(BenchHost), nameof(SelectFirstBundle));
                break;
            }
        }
        return code;
    }

    private static IReadOnlyList<CardModel> SelectFirstBundle(IReadOnlyList<IReadOnlyList<CardModel>> bundles, int _)
    {
        return bundles[0];
    }

    private sealed class StatsCardSelector : ICardSelector
    {
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options, int minSelect, int maxSelect)
        {
            var list = options.ToArray();
            int take = Math.Clamp(minSelect, 0, list.Length);
            if (take == 0 && maxSelect > 0 && list.Length > 0)
                take = 1;
            return Task.FromResult<IEnumerable<CardModel>>(list.Take(take).ToArray());
        }

        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options, IReadOnlyList<CardRewardAlternative> alternatives)
        {
            return new CardRewardSelection { card = options[0].Card };
        }
    }
}
