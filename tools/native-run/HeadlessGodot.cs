using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;

namespace OfflineSearchHarness;

/// <summary>
/// Generic headless Godot platform adapter for <c>OfflineSearchHarness</c>.
/// Consolidates managed replacements for <c>GodotSharp</c> platform services
/// and enforces strict per-run <c>user://</c> isolation under
/// <c>.build/runs/&lt;run&gt;/user/</c>. Unadapted <c>GodotSharp</c> types remain
/// guarded by <see cref="GodotNativeTripwire"/>.
/// </summary>
internal static class HeadlessGodot
{
    private sealed class FileState
    {
        internal FileStream? Stream;
        internal string OriginalPath = string.Empty;
        internal string ResolvedPath = string.Empty;
        internal Godot.Error Error = Godot.Error.Ok;
    }

    private sealed class DirState
    {
        internal string CurrentDir = string.Empty;
        internal List<(string Name, bool IsDir)>? Entries;
        internal int Index;
        internal bool CurrentIsDir;
        internal bool IncludeNavigational;
        internal bool IncludeHidden;
    }

    private sealed class ManagedTimerState
    {
        internal double WaitTime = 1.0;
        internal bool OneShot;
        internal bool Autostart;
        internal bool Paused;
        internal bool IgnoreTimeScale;
        internal bool Stopped = true;
        internal Godot.Timer.TimerProcessCallback ProcessCallback = Godot.Timer.TimerProcessCallback.Idle;
        internal Action? Timeout;
    }

    private sealed class ManagedRngState
    {
        internal ulong Seed = 1;
        internal ulong State = 1;
        internal Random Random = new(1);
    }

    private static readonly object Sync = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly ConcurrentDictionary<string, Godot.Variant> ProjectSettingsStore = new(StringComparer.Ordinal);
    private static readonly ConditionalWeakTable<Godot.StringName, string> StringNames = new();
    private static readonly ConditionalWeakTable<Godot.NodePath, string> NodePaths = new();
    private static readonly ConditionalWeakTable<Godot.FileAccess, FileState> FileStates = new();
    private static readonly ConditionalWeakTable<Godot.DirAccess, DirState> DirStates = new();
    private static readonly ConditionalWeakTable<Godot.Timer, ManagedTimerState> TimerStates = new();
    private static readonly ConditionalWeakTable<Godot.RandomNumberGenerator, ManagedRngState> RngStates = new();

    [ThreadStatic]
    private static Godot.Error _lastFileOpenError;

    [ThreadStatic]
    private static Godot.Error _lastDirOpenError;

    private static bool _installed;
    private static bool _runRootConfigured;
    private static string _labRoot = string.Empty;
    private static string _runsRoot = string.Empty;
    private static string _runRoot = string.Empty;
    private static string _userRoot = string.Empty;
    private static string _cacheRoot = string.Empty;
    private static string _tempRoot = string.Empty;
    private static string _resVirtualRoot = string.Empty;
    private static string _executablePath = string.Empty;

    internal static string UserRoot { get { EnsureRunRootConfigured(); return _userRoot; } }
    internal static string CacheRoot { get { EnsureRunRootConfigured(); return _cacheRoot; } }
    internal static string TempRoot { get { EnsureRunRootConfigured(); return _tempRoot; } }
    internal static string ResVirtualRoot { get { EnsureRunRootConfigured(); return _resVirtualRoot; } }

    /// <summary>
    /// Binds all <c>user://</c> and <c>Godot.OS</c> directories for the active run
    /// strictly inside <c>.build/runs/&lt;run&gt;/user/</c>.
    /// </summary>
    internal static void ConfigureRunRoot(string? runOutputRoot, string? executablePath = null)
    {
        lock (Sync)
        {
            _labRoot = (string?)AppContext.GetData("LabRoot")
                ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
            _runsRoot = Path.GetFullPath(Path.Combine(_labRoot, ".build", "runs"));
            var runsPrefix = _runsRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var targetRunRoot = string.IsNullOrWhiteSpace(runOutputRoot)
                ? Path.Combine(_runsRoot, "_headless-godot-check")
                : Path.GetFullPath(runOutputRoot);

            if (!targetRunRoot.StartsWith(runsPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"HeadlessGodot run root must remain inside .build/runs: {targetRunRoot}");
            if (HasReparsePointWithin(targetRunRoot, _runsRoot))
                throw new InvalidOperationException($"HeadlessGodot refuses reparse point run root: {targetRunRoot}");

            _runRoot = targetRunRoot;
            _userRoot = Path.Combine(_runRoot, "user");
            _cacheRoot = Path.Combine(_userRoot, "cache");
            _tempRoot = Path.Combine(_userRoot, "tmp");
            _resVirtualRoot = Path.Combine(_runRoot, "res");
            _executablePath = string.IsNullOrWhiteSpace(executablePath)
                ? Path.Combine(_userRoot, "headless-host.exe")
                : Path.GetFullPath(executablePath);

            EnsureSafeDirectory(_userRoot);
            EnsureSafeDirectory(_cacheRoot);
            EnsureSafeDirectory(_tempRoot);
            _runRootConfigured = true;
        }
    }

    /// <summary>Overrides the reported <c>OS.GetExecutablePath()</c> without changing the active run sandbox.</summary>
    internal static void SetExecutablePath(string executablePath)
    {
        EnsureRunRootConfigured();
        if (!string.IsNullOrWhiteSpace(executablePath))
            _executablePath = Path.GetFullPath(executablePath);
    }

    /// <summary>Clears host-retained managed settings caches at teardown so collectible Mod contexts can unload cleanly.</summary>
    internal static void ReleaseForTeardown()
    {
        ProjectSettingsStore.Clear();
    }

    /// <summary>Installs all generic headless <c>GodotSharp</c> adaptations onto the shared host Harmony instance.</summary>
    internal static void Install(Harmony harmony)
    {
        ArgumentNullException.ThrowIfNull(harmony);
        lock (Sync)
        {
            if (_installed) return;
            EnsureRunRootConfigured();

            // Explicit allowlist: only adapted GodotSharp service/wrapper types skip .cctor.
            // Unadapted GodotSharp classes retain their .cctor so GodotNativeTripwire catches them.
            foreach (var adaptedType in new[]
            {
                typeof(Godot.GodotObject),
                typeof(Godot.RefCounted),
                typeof(Godot.OS),
                typeof(Godot.FileAccess),
                typeof(Godot.DirAccess),
                typeof(Godot.ResourceLoader),
                typeof(Godot.ProjectSettings),
                typeof(Godot.Time),
                typeof(Godot.Engine),
                typeof(Godot.Logger),
                typeof(Godot.Timer),
                typeof(Godot.Node),
                typeof(Godot.RandomNumberGenerator),
                typeof(Godot.Resource),
                typeof(Godot.Font),
                typeof(Godot.FontVariation),
                typeof(Godot.FontFile),
                typeof(Godot.ResourceFormatLoader),
            })
            {
                PatchStaticConstructorSkip(harmony, adaptedType);
            }

            // GodotObject disposal & metadata (avoids native GCHandle/RefCounted/meta callbacks on unbacked objects)
            PatchPrefix(harmony, typeof(Godot.GodotObject), "Dispose", nameof(GodotObjectDisposePrefix), [typeof(bool)]);
            PatchPrefix(harmony, typeof(Godot.GodotObject), nameof(Godot.GodotObject.HasMeta), nameof(ReturnFalsePrefix), [typeof(Godot.StringName)]);
            PatchPrefix(harmony, typeof(Godot.GodotObject), nameof(Godot.GodotObject.SetMeta), nameof(SkipVoidPrefix), [typeof(Godot.StringName), typeof(Godot.Variant)]);
            PatchPrefix(harmony, typeof(Godot.GodotObject), nameof(Godot.GodotObject.RemoveMeta), nameof(SkipVoidPrefix), [typeof(Godot.StringName)]);

            // Managed StringName & NodePath
            PatchStringName(harmony);
            PatchNodePath(harmony);

            // Godot.OS
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetUserDataDir), nameof(GetUserDataDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetDataDir), nameof(GetUserDataDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetConfigDir), nameof(GetUserDataDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetCacheDir), nameof(GetCacheDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetTempDir), nameof(GetTempDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetExecutablePath), nameof(GetExecutablePathPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.IsDebugBuild), nameof(ReturnFalsePrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetCmdlineArgs), nameof(EmptyStringArrayPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetCmdlineUserArgs), nameof(EmptyStringArrayPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetName), nameof(GetOsNamePrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.HasFeature), nameof(ReturnFalsePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.AddLogger), nameof(SkipVoidPrefix), [typeof(Godot.Logger)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.RemoveLogger), nameof(SkipVoidPrefix), [typeof(Godot.Logger)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetKeycodeString), nameof(GetKeycodeStringPrefix), [typeof(Godot.Key)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.FindKeycodeFromString), nameof(FindKeycodeFromStringPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetProcessId), nameof(GetProcessIdPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.IsProcessRunning), nameof(IsProcessRunningPrefix), [typeof(int)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetMainThreadId), nameof(GetManagedThreadIdPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.GetThreadCallerId), nameof(GetManagedThreadIdPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.ShellOpen), nameof(ReturnUnavailableErrorPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.OS), nameof(Godot.OS.ShellShowInFileManager), nameof(ReturnUnavailableErrorPrefix), [typeof(string), typeof(bool)]);

            // Godot.ProjectSettings
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.GlobalizePath), nameof(GlobalizePathPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.LocalizePath), nameof(LocalizePathPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.HasSetting), nameof(HasSettingPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.GetSetting), nameof(GetSettingPrefix), [typeof(string), typeof(Godot.Variant)]);
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.SetSetting), nameof(SetSettingPrefix), [typeof(string), typeof(Godot.Variant)]);
            PatchPrefix(harmony, typeof(Godot.ProjectSettings), nameof(Godot.ProjectSettings.LoadResourcePack), nameof(ReturnFalsePrefix), [typeof(string), typeof(bool), typeof(int)]);

            // Godot.FileAccess
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Open), nameof(FileOpenPrefix), [typeof(string), typeof(Godot.FileAccess.ModeFlags)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetOpenError), nameof(FileGetOpenErrorPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.FileExists), nameof(FileExistsPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetFileAsString), nameof(GetFileAsStringPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetFileAsBytes), nameof(GetFileAsBytesPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetAsText), nameof(FileGetAsTextPrefix), [typeof(bool)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetLine), nameof(FileGetLinePrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetBuffer), nameof(FileGetBufferPrefix), [typeof(long)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetLength), nameof(FileGetLengthPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetPosition), nameof(FileGetPositionPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Seek), nameof(FileSeekPrefix), [typeof(ulong)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.SeekEnd), nameof(FileSeekEndPrefix), [typeof(long)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.EofReached), nameof(FileEofReachedPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.IsOpen), nameof(FileIsOpenPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetPath), nameof(FileGetPathPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetPathAbsolute), nameof(FileGetPathAbsolutePrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.GetError), nameof(FileGetErrorPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.StoreString), nameof(FileStoreStringPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.StoreLine), nameof(FileStoreLinePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.StoreBuffer), nameof(FileStoreBufferPrefix), [typeof(byte[])]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Store8), nameof(FileStore8Prefix), [typeof(byte)]);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Get8), nameof(FileGet8Prefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Flush), nameof(FileFlushPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.FileAccess), nameof(Godot.FileAccess.Close), nameof(FileClosePrefix), Type.EmptyTypes);

            // Godot.DirAccess
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.Open), nameof(DirOpenPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetOpenError), nameof(DirGetOpenErrorPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.DirExistsAbsolute), nameof(DirExistsAbsolutePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.MakeDirAbsolute), nameof(MakeDirAbsolutePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.MakeDirRecursiveAbsolute), nameof(MakeDirRecursiveAbsolutePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetFilesAt), nameof(DirGetFilesAtPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetDirectoriesAt), nameof(DirGetDirectoriesAtPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.RenameAbsolute), nameof(DirRenameAbsolutePrefix), [typeof(string), typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.RemoveAbsolute), nameof(DirRemoveAbsolutePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.ListDirBegin), nameof(DirListDirBeginPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetNext), nameof(DirGetNextPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.CurrentIsDir), nameof(DirCurrentIsDirPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.ListDirEnd), nameof(DirListDirEndPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetFiles), nameof(DirGetFilesPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetDirectories), nameof(DirGetDirectoriesPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetCurrentDir), nameof(DirGetCurrentDirPrefix), [typeof(bool)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.ChangeDir), nameof(DirChangeDirPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.MakeDir), nameof(DirMakeDirPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.MakeDirRecursive), nameof(DirMakeDirRecursivePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.FileExists), nameof(DirInstanceFileExistsPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.DirExists), nameof(DirInstanceDirExistsPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.Rename), nameof(DirRenamePrefix), [typeof(string), typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.Remove), nameof(DirRemovePrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetIncludeNavigational), nameof(DirGetIncludeNavigationalPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.SetIncludeNavigational), nameof(DirSetIncludeNavigationalPrefix), [typeof(bool)]);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.GetIncludeHidden), nameof(DirGetIncludeHiddenPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.DirAccess), nameof(Godot.DirAccess.SetIncludeHidden), nameof(DirSetIncludeHiddenPrefix), [typeof(bool)]);

            // Godot.ResourceLoader (non-generic Load serves both ResourceLoader.Load and ResourceLoader.Load<T>)
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.Exists), nameof(ReturnFalsePrefix), [typeof(string), typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.Load), nameof(NullResourcePrefix), [typeof(string), typeof(string), typeof(Godot.ResourceLoader.CacheMode)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.ListDirectory), nameof(EmptyStringArrayPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.AddResourceFormatLoader), nameof(SkipVoidPrefix), [typeof(Godot.ResourceFormatLoader), typeof(bool)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.RemoveResourceFormatLoader), nameof(SkipVoidPrefix), [typeof(Godot.ResourceFormatLoader)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.LoadThreadedRequest), nameof(ReturnOkErrorPrefix), [typeof(string), typeof(string), typeof(bool), typeof(Godot.ResourceLoader.CacheMode)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.LoadThreadedGetStatus), nameof(ResourceThreadStatusLoadedPrefix), [typeof(string), typeof(Godot.Collections.Array)]);
            PatchPrefix(harmony, typeof(Godot.ResourceLoader), nameof(Godot.ResourceLoader.LoadThreadedGet), nameof(NullResourcePrefix), [typeof(string)]);

            // Godot.Time
            PatchPrefix(harmony, typeof(Godot.Time), nameof(Godot.Time.GetTicksMsec), nameof(TicksMsecPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.Time), nameof(Godot.Time.GetTicksUsec), nameof(TicksUsecPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.Time), nameof(Godot.Time.GetUnixTimeFromSystem), nameof(UnixTimePrefix), Type.EmptyTypes);

            // Godot.Engine
            PatchPrefix(harmony, typeof(Godot.Engine), nameof(Godot.Engine.GetMainLoop), nameof(NullMainLoopPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.Engine), nameof(Godot.Engine.GetProcessFrames), nameof(ReturnZeroUlongPrefix), Type.EmptyTypes);
            PatchPrefix(harmony, typeof(Godot.Engine), nameof(Godot.Engine.HasSingleton), nameof(ReturnFalsePrefix), [typeof(Godot.StringName)]);
            PatchPrefix(harmony, typeof(Godot.Engine), nameof(Godot.Engine.GetSingleton), nameof(NullGodotObjectPrefix), [typeof(Godot.StringName)]);

            // Godot.GD
            PatchPrefix(harmony, typeof(Godot.GD), nameof(Godot.GD.Load), nameof(NullResourcePrefix), [typeof(string)]);
            foreach (var name in new[] { nameof(Godot.GD.Print), nameof(Godot.GD.PrintRich), nameof(Godot.GD.PrintRaw), nameof(Godot.GD.PrintErr), nameof(Godot.GD.PushError), nameof(Godot.GD.PushWarning) })
            {
                PatchPrefix(harmony, typeof(Godot.GD), name, nameof(SkipVoidPrefix), [typeof(string)]);
                PatchPrefix(harmony, typeof(Godot.GD), name, nameof(SkipVoidPrefix), [typeof(object[])]);
            }
            PatchPrefix(harmony, typeof(Godot.GD), nameof(Godot.GD.PrintS), nameof(SkipVoidPrefix), [typeof(object[])]);
            PatchPrefix(harmony, typeof(Godot.GD), nameof(Godot.GD.PrintT), nameof(SkipVoidPrefix), [typeof(object[])]);
            PatchPrefix(harmony, typeof(Godot.GD), nameof(Godot.GD.RandRange), nameof(GdRandRangeDoublePrefix), [typeof(double), typeof(double)]);
            PatchPrefix(harmony, typeof(Godot.GD), nameof(Godot.GD.RandRange), nameof(GdRandRangeIntPrefix), [typeof(int), typeof(int)]);

            // Godot.StringExtensions
            PatchPrefix(harmony, typeof(Godot.StringExtensions), nameof(Godot.StringExtensions.SimplifyPath), nameof(SimplifyPathPrefix), [typeof(string)]);
            PatchPrefix(harmony, typeof(Godot.StringExtensions), nameof(Godot.StringExtensions.GetFile), nameof(GetFilePrefix), [typeof(string)]);

            // Godot.Bridge.ScriptManagerBridge
            var scriptBridge = typeof(Godot.GodotObject).Assembly.GetType("Godot.Bridge.ScriptManagerBridge", throwOnError: false);
            if (scriptBridge is not null)
                PatchPrefix(harmony, scriptBridge, "LookupScriptsInAssembly", nameof(SkipVoidPrefix), [typeof(Assembly)]);

            // Godot.Logger, Godot.RandomNumberGenerator, Godot.Timer, Godot.Node, Callable.CallDeferred, ResourceFormatLoader & Font presentation stubs
            PatchHeadlessGodotObjectConstructor(harmony, typeof(Godot.Logger));
            PatchPrefix(harmony, typeof(Godot.Callable), nameof(Godot.Callable.CallDeferred), nameof(SkipVoidPrefix), [typeof(Godot.Variant[])]);
            PatchHeadlessGodotObjectConstructor(harmony, typeof(Godot.ResourceFormatLoader));
            PatchRandomNumberGenerator(harmony);
            PatchTimer(harmony);
            PatchNode(harmony);
            PatchPresentationResourceStubs(harmony);

            _installed = true;
        }
    }

    /// <summary>
    /// Skips static constructors on <see cref="Godot.GodotObject"/> subclasses and their source-generated
    /// <c>MethodName</c>/<c>PropertyName</c>/<c>SignalName</c> nested types in a loaded game or Mod assembly.
    /// </summary>
    internal static int SkipAssemblyGodotStaticConstructors(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var harmony = GameBootstrap.Harmony;
        int patched = 0;
        var godotObject = typeof(Godot.GodotObject);
        foreach (var type in SafeGetTypes(assembly))
        {
            try
            {
                if (type.ContainsGenericParameters) continue;
                bool isNodeType = godotObject.IsAssignableFrom(type);
                bool isGeneratedNameTable = type.DeclaringType is { } declaring
                    && godotObject.IsAssignableFrom(declaring)
                    && type.Name is "MethodName" or "PropertyName" or "SignalName";
                if (!isNodeType && !isGeneratedNameTable) continue;
                if (isNodeType && !isGeneratedNameTable)
                {
                    var staticFields = type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    bool hasGodotSharpObjectField = staticFields.Any(f =>
                        !f.IsLiteral && f.FieldType.Assembly == godotObject.Assembly && godotObject.IsAssignableFrom(f.FieldType));
                    bool hasManagedReferenceField = staticFields.Any(f =>
                        !f.IsLiteral && !f.FieldType.IsValueType && f.FieldType != typeof(string)
                        && f.FieldType != type && f.FieldType.Assembly != godotObject.Assembly);
                    if (hasManagedReferenceField && !hasGodotSharpObjectField)
                        continue;
                }
                if (PatchStaticConstructorSkip(harmony, type))
                    patched++;
            }
            catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
            {
                continue;
            }
        }
        return patched;
    }

    private static bool TryStripUserScheme(string normalized, out string relative)
    {
        foreach (var prefix in new[] { "user://", "user:/", "offline://", "offline:/" })
        {
            if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                relative = normalized[prefix.Length..].TrimStart('/');
                return true;
            }
        }
        relative = string.Empty;
        return false;
    }

    /// <summary>
    /// Resolves <c>user://</c>, <c>offline://</c>/<c>offline:/</c>, <c>res://</c>, or filesystem paths against the active per-run sandbox.
    /// Rejects writes to <c>res://</c>, path escapes, reparse points, and any path outside <see cref="UserRoot"/>.
    /// </summary>
    internal static bool TryResolvePath(string? rawPath, bool allowWrite, string? baseDir, out string resolvedPath, out bool isResPath)
    {
        EnsureRunRootConfigured();
        resolvedPath = string.Empty;
        isResPath = false;
        if (string.IsNullOrWhiteSpace(rawPath))
            return false;

        var normalized = rawPath.Trim().Replace('\\', '/');
        if (TryStripUserScheme(normalized, out var userRelative))
        {
            var candidate = string.IsNullOrEmpty(userRelative)
                ? _userRoot
                : Path.GetFullPath(Path.Combine(_userRoot, userRelative.Replace('/', Path.DirectorySeparatorChar)));
            if (!IsWithin(candidate, _userRoot) || HasReparsePointWithin(candidate, _userRoot))
                return false;
            resolvedPath = candidate;
            return true;
        }

        if (normalized.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
        {
            if (allowWrite)
                return false;
            var relative = normalized["res://".Length..].TrimStart('/');
            var candidate = string.IsNullOrEmpty(relative)
                ? _resVirtualRoot
                : Path.GetFullPath(Path.Combine(_resVirtualRoot, relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!IsWithin(candidate, _resVirtualRoot))
                return false;
            resolvedPath = candidate;
            isResPath = true;
            return true;
        }

        var anchor = !string.IsNullOrWhiteSpace(baseDir) ? baseDir : _userRoot;
        var fsCandidate = Path.IsPathRooted(rawPath)
            ? Path.GetFullPath(rawPath)
            : Path.GetFullPath(Path.Combine(anchor, rawPath));

        if (IsWithin(fsCandidate, _userRoot) && !HasReparsePointWithin(fsCandidate, _userRoot))
        {
            resolvedPath = fsCandidate;
            return true;
        }

        if (!allowWrite && IsWithin(fsCandidate, _resVirtualRoot))
        {
            resolvedPath = fsCandidate;
            isResPath = true;
            return true;
        }

        return false;
    }

    private static void EnsureRunRootConfigured()
    {
        if (!_runRootConfigured)
            ConfigureRunRoot(null);
    }

    private static void EnsureSafeDirectory(string path)
    {
        if (HasReparsePointWithin(path, _runsRoot))
            throw new InvalidOperationException($"Refusing reparse point inside HeadlessGodot sandbox: {path}");
        Directory.CreateDirectory(path);
    }

    private static bool IsWithin(string candidate, string root)
    {
        var fullCandidate = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(fullCandidate, fullRoot, StringComparison.OrdinalIgnoreCase))
            return true;
        return fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasReparsePointWithin(string candidate, string stopAtRoot)
    {
        var fullStop = Path.GetFullPath(stopAtRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var current = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(current) || Directory.Exists(current))
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    return true;
            }
            if (string.Equals(current, fullStop, StringComparison.OrdinalIgnoreCase))
                break;
            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }
        return false;
    }

    private static bool PatchStaticConstructorSkip(Harmony harmony, Type type)
    {
        var cctor = type.TypeInitializer;
        if (cctor is null) return false;
        if (Harmony.GetPatchInfo(cctor) is { Owners.Count: > 0 }) return false;
        harmony.Patch(cctor, transpiler: new HarmonyMethod(typeof(HeadlessGodot), nameof(EmptyBodyTranspiler)));
        return true;
    }

    private static IEnumerable<CodeInstruction> EmptyBodyTranspiler(IEnumerable<CodeInstruction> _)
    {
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ret);
    }

    private static void PatchPrefix(Harmony harmony, Type type, string methodName, string prefixName, Type[] args, int? priority = null)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var target = type.GetMethod(methodName, 0, flags | BindingFlags.DeclaredOnly, binder: null, types: args, modifiers: null)
            ?? type.GetMethod(methodName, 0, flags, binder: null, types: args, modifiers: null)
            ?? AccessTools.DeclaredMethod(type, methodName, args)
            ?? AccessTools.Method(type, methodName, args)
            ?? throw new MissingMethodException(type.FullName, methodName);
        var hm = new HarmonyMethod(typeof(HeadlessGodot), prefixName);
        if (priority.HasValue) hm.priority = priority.Value;
        harmony.Patch(target, prefix: hm);
    }

    private static void PatchConstructorPrefix(Harmony harmony, Type type, string prefixName, Type[] args)
    {
        var ctor = AccessTools.DeclaredConstructor(type, args)
            ?? throw new MissingMethodException(type.FullName, ".ctor");
        harmony.Patch(ctor, prefix: new HarmonyMethod(typeof(HeadlessGodot), prefixName));
    }

    private static void PatchHeadlessGodotObjectConstructor(Harmony harmony, Type type)
    {
        var ctor = AccessTools.DeclaredConstructor(type, Type.EmptyTypes)
            ?? throw new MissingMethodException(type.FullName, ".ctor");
        harmony.Patch(ctor, transpiler: new HarmonyMethod(typeof(HeadlessGodot), nameof(ReplaceGodotObjectCtorTranspiler)));
    }

    private static IEnumerable<CodeInstruction> ReplaceGodotObjectCtorTranspiler(IEnumerable<CodeInstruction> _, MethodBase original)
    {
        var declaring = original.DeclaringType!;
        var baseBoolCtor = declaring.BaseType?.GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: [typeof(bool)],
                modifiers: null)
            ?? typeof(Godot.GodotObject).GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: [typeof(bool)],
                modifiers: null)
            ?? throw new MissingMethodException(declaring.BaseType?.FullName ?? nameof(Godot.GodotObject), ".ctor(bool)");

        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldc_I4_0);
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, baseBoolCtor);
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,
            AccessTools.Method(typeof(GC), nameof(GC.SuppressFinalize), [typeof(object)])!);
        if (declaring == typeof(Godot.RandomNumberGenerator))
        {
            yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
            yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call,
                AccessTools.Method(typeof(HeadlessGodot), nameof(InitializeHeadlessRng))!);
        }
        yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ret);
    }

    private static void PatchStringName(Harmony harmony)
    {
        var t = typeof(Godot.StringName);
        PatchConstructorPrefix(harmony, t, nameof(StringNameCtorPrefix), [typeof(string)]);
        PatchPrefix(harmony, t, nameof(Godot.StringName.ToString), nameof(StringNameToStringPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, "get_IsEmpty", nameof(StringNameIsEmptyPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.StringName.Equals), nameof(StringNameEqualsPrefix), [typeof(Godot.StringName)]);
        PatchPrefix(harmony, t, "op_Equality", nameof(StringNameOpEqualityPrefix), [typeof(Godot.StringName), typeof(Godot.StringName)]);
        PatchPrefix(harmony, t, "op_Inequality", nameof(StringNameOpInequalityPrefix), [typeof(Godot.StringName), typeof(Godot.StringName)]);
        PatchPrefix(harmony, t, nameof(Godot.StringName.GetHashCode), nameof(StringNameGetHashCodePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, "Dispose", nameof(StringNameDisposePrefix), [typeof(bool)]);
    }

    private static void PatchNodePath(Harmony harmony)
    {
        var t = typeof(Godot.NodePath);
        PatchConstructorPrefix(harmony, t, nameof(NodePathCtorPrefix), [typeof(string)]);
        PatchPrefix(harmony, t, nameof(Godot.NodePath.ToString), nameof(NodePathToStringPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, "get_IsEmpty", nameof(NodePathIsEmptyPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.NodePath.Equals), nameof(NodePathEqualsPrefix), [typeof(Godot.NodePath)]);
        PatchPrefix(harmony, t, "op_Equality", nameof(NodePathOpEqualityPrefix), [typeof(Godot.NodePath), typeof(Godot.NodePath)]);
        PatchPrefix(harmony, t, "op_Inequality", nameof(NodePathOpInequalityPrefix), [typeof(Godot.NodePath), typeof(Godot.NodePath)]);
        PatchPrefix(harmony, t, nameof(Godot.NodePath.GetHashCode), nameof(NodePathGetHashCodePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, "Dispose", nameof(NodePathDisposePrefix), [typeof(bool)]);
    }

    private static void PatchRandomNumberGenerator(Harmony harmony)
    {
        var t = typeof(Godot.RandomNumberGenerator);
        PatchHeadlessGodotObjectConstructor(harmony, t);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.Randomize), nameof(RngRandomizePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.SetSeed), nameof(RngSetSeedPrefix), [typeof(ulong)]);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.GetSeed), nameof(RngGetSeedPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.SetState), nameof(RngSetStatePrefix), [typeof(ulong)]);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.GetState), nameof(RngGetStatePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.Randi), nameof(RngRandiPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.Randf), nameof(RngRandfPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.RandiRange), nameof(RngRandiRangePrefix), [typeof(int), typeof(int)]);
        PatchPrefix(harmony, t, nameof(Godot.RandomNumberGenerator.RandfRange), nameof(RngRandfRangePrefix), [typeof(float), typeof(float)]);
    }

    private static void PatchTimer(Harmony harmony)
    {
        var t = typeof(Godot.Timer);
        PatchHeadlessGodotObjectConstructor(harmony, t);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetWaitTime), nameof(TimerSetWaitTimePrefix), [typeof(double)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.GetWaitTime), nameof(TimerGetWaitTimePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetOneShot), nameof(TimerSetOneShotPrefix), [typeof(bool)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.IsOneShot), nameof(TimerIsOneShotPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetAutostart), nameof(TimerSetAutostartPrefix), [typeof(bool)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.HasAutostart), nameof(TimerHasAutostartPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetPaused), nameof(TimerSetPausedPrefix), [typeof(bool)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.IsPaused), nameof(TimerIsPausedPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetIgnoreTimeScale), nameof(TimerSetIgnoreTimeScalePrefix), [typeof(bool)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.IsIgnoringTimeScale), nameof(TimerIsIgnoringTimeScalePrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.IsStopped), nameof(TimerIsStoppedPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.GetTimeLeft), nameof(TimerGetTimeLeftPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.SetTimerProcessCallback), nameof(TimerSetProcessCallbackPrefix), [typeof(Godot.Timer.TimerProcessCallback)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.GetTimerProcessCallback), nameof(TimerGetProcessCallbackPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, nameof(Godot.Timer.Start), nameof(TimerStartPrefix), [typeof(double)]);
        PatchPrefix(harmony, t, nameof(Godot.Timer.Stop), nameof(TimerStopPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, t, "add_Timeout", nameof(TimerAddTimeoutPrefix), [typeof(Action)]);
        PatchPrefix(harmony, t, "remove_Timeout", nameof(TimerRemoveTimeoutPrefix), [typeof(Action)]);
    }

    private static void PatchNode(Harmony harmony)
    {
        var t = typeof(Godot.Node);
        PatchPrefix(harmony, t, nameof(Godot.Node.AddChild), nameof(NodeAddChildPrefix),
            [typeof(Godot.Node), typeof(bool), typeof(Godot.Node.InternalMode)], Priority.Last);
        PatchPrefix(harmony, t, nameof(Godot.Node.QueueFree), nameof(NodeQueueFreePrefix), Type.EmptyTypes, Priority.Last);
    }

    private static void PatchPresentationResourceStubs(Harmony harmony)
    {
        var resource = typeof(Godot.Resource);
        PatchHeadlessGodotObjectConstructor(harmony, resource);
        PatchPrefix(harmony, resource, nameof(Godot.Resource.GetPath), nameof(EmptyStringPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, resource, nameof(Godot.Resource.SetPath), nameof(SkipVoidPrefix), [typeof(string)]);
        PatchPrefix(harmony, resource, nameof(Godot.Resource.SetPathCache), nameof(SkipVoidPrefix), [typeof(string)]);
        PatchPrefix(harmony, resource, nameof(Godot.Resource.TakeOverPath), nameof(SkipVoidPrefix), [typeof(string)]);

        var font = typeof(Godot.Font);
        PatchHeadlessGodotObjectConstructor(harmony, font);
        PatchPrefix(harmony, font, nameof(Godot.Font.SetFallbacks), nameof(SkipVoidPrefix), [typeof(Godot.Collections.Array<Godot.Font>)]);

        var fontVariation = typeof(Godot.FontVariation);
        PatchHeadlessGodotObjectConstructor(harmony, fontVariation);
        PatchPrefix(harmony, fontVariation, nameof(Godot.FontVariation.GetBaseFont), nameof(NullFontPrefix), Type.EmptyTypes);
        PatchPrefix(harmony, fontVariation, nameof(Godot.FontVariation.SetBaseFont), nameof(SkipVoidPrefix), [typeof(Godot.Font)]);

        var fontFile = typeof(Godot.FontFile);
        PatchHeadlessGodotObjectConstructor(harmony, fontFile);
        PatchPrefix(harmony, fontFile, nameof(Godot.FontFile.LoadDynamicFont), nameof(ReturnFileNotFoundErrorPrefix), [typeof(string)]);
        PatchPrefix(harmony, fontFile, nameof(Godot.FontFile.SetAllowSystemFallback), nameof(SkipVoidPrefix), [typeof(bool)]);
        PatchPrefix(harmony, fontFile, nameof(Godot.FontFile.IsAllowSystemFallback), nameof(ReturnFalsePrefix), Type.EmptyTypes);
    }

    private static Type[] SafeGetTypes(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t is not null).Cast<Type>().ToArray(); }
    }

    private static T CreateUninitializedGodotObject<T>() where T : Godot.GodotObject
    {
        var instance = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(instance);
        return instance;
    }

    // --- Shared simple prefixes ---
    private static bool SkipVoidPrefix() => false;
    private static bool ReturnFalsePrefix(ref bool __result) { __result = false; return false; }
    private static bool ReturnZeroUlongPrefix(ref ulong __result) { __result = 0UL; return false; }
    private static bool ReturnOkErrorPrefix(ref Godot.Error __result) { __result = Godot.Error.Ok; return false; }
    private static bool ReturnUnavailableErrorPrefix(ref Godot.Error __result) { __result = Godot.Error.Unavailable; return false; }
    private static bool ReturnFileNotFoundErrorPrefix(ref Godot.Error __result) { __result = Godot.Error.FileNotFound; return false; }
    private static bool EmptyStringPrefix(ref string __result) { __result = string.Empty; return false; }
    private static bool EmptyStringArrayPrefix(ref string[] __result) { __result = []; return false; }
    private static bool NullResourcePrefix(ref Godot.Resource? __result) { __result = null; return false; }
    private static bool NullFontPrefix(ref Godot.Font? __result) { __result = null; return false; }
    private static bool NullMainLoopPrefix(ref Godot.MainLoop? __result) { __result = null; return false; }
    private static bool NullGodotObjectPrefix(ref Godot.GodotObject? __result) { __result = null; return false; }

    // --- GodotObject.Dispose ---
    private static bool GodotObjectDisposePrefix(Godot.GodotObject __instance)
    {
        if (__instance is Godot.FileAccess fa && FileStates.TryGetValue(fa, out var fileState))
            CloseFileState(fileState);
        else if (__instance is Godot.DirAccess da && DirStates.TryGetValue(da, out var dirState))
            dirState.Entries = null;
        return __instance.NativeInstance != IntPtr.Zero;
    }

    // --- StringName ---
    private static string GetStringNameValue(Godot.StringName? value) =>
        value is not null && StringNames.TryGetValue(value, out var text) ? text : string.Empty;

    private static bool StringNameCtorPrefix(Godot.StringName __instance, string __0)
    {
        if (!string.IsNullOrEmpty(__0))
            StringNames.AddOrUpdate(__instance, __0);
        GC.SuppressFinalize(__instance);
        return false;
    }

    private static bool StringNameToStringPrefix(Godot.StringName __instance, ref string __result)
    {
        __result = GetStringNameValue(__instance);
        return false;
    }

    private static bool StringNameIsEmptyPrefix(Godot.StringName __instance, ref bool __result)
    {
        __result = GetStringNameValue(__instance).Length == 0;
        return false;
    }

    private static bool StringNameEqualsPrefix(Godot.StringName __instance, Godot.StringName? __0, ref bool __result)
    {
        __result = __0 is not null && string.Equals(GetStringNameValue(__instance), GetStringNameValue(__0), StringComparison.Ordinal);
        return false;
    }

    private static bool StringNameOpEqualityPrefix(Godot.StringName? __0, Godot.StringName? __1, ref bool __result)
    {
        __result = __0 is null
            ? __1 is null
            : __1 is not null && string.Equals(GetStringNameValue(__0), GetStringNameValue(__1), StringComparison.Ordinal);
        return false;
    }

    private static bool StringNameOpInequalityPrefix(Godot.StringName? __0, Godot.StringName? __1, ref bool __result)
    {
        bool equal = __0 is null
            ? __1 is null
            : __1 is not null && string.Equals(GetStringNameValue(__0), GetStringNameValue(__1), StringComparison.Ordinal);
        __result = !equal;
        return false;
    }

    private static bool StringNameGetHashCodePrefix(Godot.StringName __instance, ref int __result)
    {
        __result = StringComparer.Ordinal.GetHashCode(GetStringNameValue(__instance));
        return false;
    }

    private static bool StringNameDisposePrefix(Godot.StringName __instance, bool __0)
    {
        if (__0) StringNames.Remove(__instance);
        return false;
    }

    // --- NodePath ---
    private static string GetNodePathValue(Godot.NodePath? value) =>
        value is not null && NodePaths.TryGetValue(value, out var text) ? text : string.Empty;

    private static bool NodePathCtorPrefix(Godot.NodePath __instance, string __0)
    {
        if (!string.IsNullOrEmpty(__0))
            NodePaths.AddOrUpdate(__instance, __0);
        GC.SuppressFinalize(__instance);
        return false;
    }

    private static bool NodePathToStringPrefix(Godot.NodePath __instance, ref string __result)
    {
        __result = GetNodePathValue(__instance);
        return false;
    }

    private static bool NodePathIsEmptyPrefix(Godot.NodePath __instance, ref bool __result)
    {
        __result = GetNodePathValue(__instance).Length == 0;
        return false;
    }

    private static bool NodePathEqualsPrefix(Godot.NodePath __instance, Godot.NodePath? __0, ref bool __result)
    {
        __result = __0 is not null && string.Equals(GetNodePathValue(__instance), GetNodePathValue(__0), StringComparison.Ordinal);
        return false;
    }

    private static bool NodePathOpEqualityPrefix(Godot.NodePath? __0, Godot.NodePath? __1, ref bool __result)
    {
        __result = __0 is null
            ? __1 is null
            : __1 is not null && string.Equals(GetNodePathValue(__0), GetNodePathValue(__1), StringComparison.Ordinal);
        return false;
    }

    private static bool NodePathOpInequalityPrefix(Godot.NodePath? __0, Godot.NodePath? __1, ref bool __result)
    {
        bool equal = __0 is null
            ? __1 is null
            : __1 is not null && string.Equals(GetNodePathValue(__0), GetNodePathValue(__1), StringComparison.Ordinal);
        __result = !equal;
        return false;
    }

    private static bool NodePathGetHashCodePrefix(Godot.NodePath __instance, ref int __result)
    {
        __result = StringComparer.Ordinal.GetHashCode(GetNodePathValue(__instance));
        return false;
    }

    private static bool NodePathDisposePrefix(Godot.NodePath __instance, bool __0)
    {
        if (__0) NodePaths.Remove(__instance);
        return false;
    }

    // --- Godot.OS ---
    private static bool GetUserDataDirPrefix(ref string __result)
    {
        EnsureRunRootConfigured();
        EnsureSafeDirectory(_userRoot);
        __result = _userRoot;
        return false;
    }

    private static bool GetCacheDirPrefix(ref string __result)
    {
        EnsureRunRootConfigured();
        EnsureSafeDirectory(_cacheRoot);
        __result = _cacheRoot;
        return false;
    }

    private static bool GetTempDirPrefix(ref string __result)
    {
        EnsureRunRootConfigured();
        EnsureSafeDirectory(_tempRoot);
        __result = _tempRoot;
        return false;
    }

    private static bool GetExecutablePathPrefix(ref string __result)
    {
        EnsureRunRootConfigured();
        __result = _executablePath;
        return false;
    }

    private static bool GetOsNamePrefix(ref string __result)
    {
        __result = "Windows";
        return false;
    }

    private static bool GetKeycodeStringPrefix(Godot.Key __0, ref string __result)
    {
        __result = __0.ToString();
        return false;
    }

    private static bool FindKeycodeFromStringPrefix(string __0, ref Godot.Key __result)
    {
        __result = Enum.TryParse<Godot.Key>(__0, ignoreCase: true, out var parsed) ? parsed : Godot.Key.None;
        return false;
    }

    private static bool GetProcessIdPrefix(ref int __result)
    {
        __result = Environment.ProcessId;
        return false;
    }

    private static bool IsProcessRunningPrefix(int __0, ref bool __result)
    {
        if (__0 <= 0)
        {
            __result = false;
            return false;
        }
        try
        {
            using var proc = Process.GetProcessById(__0);
            __result = !proc.HasExited;
        }
        catch
        {
            __result = false;
        }
        return false;
    }

    private static bool GetManagedThreadIdPrefix(ref ulong __result)
    {
        __result = (ulong)Environment.CurrentManagedThreadId;
        return false;
    }

    // --- Godot.ProjectSettings ---
    private static bool GlobalizePathPrefix(string __0, ref string __result)
    {
        __result = TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out _)
            ? resolved
            : (__0 ?? string.Empty);
        return false;
    }

    private static bool LocalizePathPrefix(string __0, ref string __result)
    {
        EnsureRunRootConfigured();
        if (string.IsNullOrWhiteSpace(__0))
        {
            __result = string.Empty;
            return false;
        }
        var trimmed = __0.Trim().Replace('\\', '/');
        if (TryStripUserScheme(trimmed, out var userRelative))
        {
            __result = string.IsNullOrEmpty(userRelative) ? "user://" : "user://" + userRelative;
            return false;
        }
        if (trimmed.StartsWith("res://", StringComparison.OrdinalIgnoreCase))
        {
            __result = trimmed;
            return false;
        }
        try
        {
            var full = Path.GetFullPath(__0);
            if (IsWithin(full, _userRoot))
            {
                var rel = Path.GetRelativePath(_userRoot, full).Replace('\\', '/');
                __result = rel == "." ? "user://" : "user://" + rel.TrimStart('/');
                return false;
            }
            if (IsWithin(full, _resVirtualRoot))
            {
                var rel = Path.GetRelativePath(_resVirtualRoot, full).Replace('\\', '/');
                __result = rel == "." ? "res://" : "res://" + rel.TrimStart('/');
                return false;
            }
        }
        catch { }
        __result = __0;
        return false;
    }

    private static bool HasSettingPrefix(string __0, ref bool __result)
    {
        __result = __0 is not null && ProjectSettingsStore.ContainsKey(__0);
        return false;
    }

    private static bool GetSettingPrefix(string __0, Godot.Variant __1, ref Godot.Variant __result)
    {
        __result = __0 is not null && ProjectSettingsStore.TryGetValue(__0, out var value) ? value : __1;
        return false;
    }

    private static bool SetSettingPrefix(string __0, Godot.Variant __1)
    {
        if (__0 is not null) ProjectSettingsStore[__0] = __1;
        return false;
    }

    // --- Godot.FileAccess ---
    private static FileState? GetOpenFileState(Godot.FileAccess instance) =>
        FileStates.TryGetValue(instance, out var state) ? state : null;

    private static void CloseFileState(FileState state)
    {
        var stream = state.Stream;
        state.Stream = null;
        if (stream is null) return;
        try { stream.Flush(); } catch { }
        try { stream.Dispose(); } catch { }
    }

    private static bool FileOpenPrefix(string __0, Godot.FileAccess.ModeFlags __1, ref Godot.FileAccess? __result)
    {
        bool allowWrite = __1 != Godot.FileAccess.ModeFlags.Read;
        if (!TryResolvePath(__0, allowWrite, baseDir: null, out var resolved, out var isRes))
        {
            _lastFileOpenError = allowWrite ? Godot.Error.Unauthorized : Godot.Error.FileNotFound;
            __result = null;
            return false;
        }
        if (isRes)
        {
            _lastFileOpenError = Godot.Error.FileNotFound;
            __result = null;
            return false;
        }

        try
        {
            FileStream stream;
            switch (__1)
            {
                case Godot.FileAccess.ModeFlags.Read:
                    if (!File.Exists(resolved))
                    {
                        _lastFileOpenError = Godot.Error.FileNotFound;
                        __result = null;
                        return false;
                    }
                    stream = new FileStream(resolved, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite);
                    break;
                case Godot.FileAccess.ModeFlags.ReadWrite:
                    if (!File.Exists(resolved))
                    {
                        _lastFileOpenError = Godot.Error.FileNotFound;
                        __result = null;
                        return false;
                    }
                    stream = new FileStream(resolved, FileMode.Open, System.IO.FileAccess.ReadWrite, FileShare.Read);
                    break;
                case Godot.FileAccess.ModeFlags.Write:
                {
                    var parent = Path.GetDirectoryName(resolved);
                    if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
                    {
                        _lastFileOpenError = Godot.Error.CantCreate;
                        __result = null;
                        return false;
                    }
                    stream = new FileStream(resolved, FileMode.Create, System.IO.FileAccess.Write, FileShare.Read);
                    break;
                }
                case Godot.FileAccess.ModeFlags.WriteRead:
                {
                    var parent = Path.GetDirectoryName(resolved);
                    if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
                    {
                        _lastFileOpenError = Godot.Error.CantCreate;
                        __result = null;
                        return false;
                    }
                    stream = new FileStream(resolved, FileMode.Create, System.IO.FileAccess.ReadWrite, FileShare.Read);
                    break;
                }
                default:
                    _lastFileOpenError = Godot.Error.InvalidParameter;
                    __result = null;
                    return false;
            }

            var fa = CreateUninitializedGodotObject<Godot.FileAccess>();
            FileStates.AddOrUpdate(fa, new FileState
            {
                Stream = stream,
                OriginalPath = __0 ?? string.Empty,
                ResolvedPath = resolved,
                Error = Godot.Error.Ok,
            });
            _lastFileOpenError = Godot.Error.Ok;
            __result = fa;
        }
        catch (UnauthorizedAccessException)
        {
            _lastFileOpenError = Godot.Error.FileNoPermission;
            __result = null;
        }
        catch (IOException)
        {
            _lastFileOpenError = allowWrite ? Godot.Error.CantCreate : Godot.Error.CantOpen;
            __result = null;
        }
        return false;
    }

    private static bool FileGetOpenErrorPrefix(ref Godot.Error __result)
    {
        __result = _lastFileOpenError;
        return false;
    }

    private static bool FileExistsPrefix(string __0, ref bool __result)
    {
        __result = TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes)
            && !isRes
            && File.Exists(resolved);
        return false;
    }

    private static bool GetFileAsStringPrefix(string __0, ref string __result)
    {
        if (TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes)
            && !isRes
            && File.Exists(resolved))
        {
            _lastFileOpenError = Godot.Error.Ok;
            __result = File.ReadAllText(resolved, Encoding.UTF8);
        }
        else
        {
            _lastFileOpenError = Godot.Error.FileNotFound;
            __result = string.Empty;
        }
        return false;
    }

    private static bool GetFileAsBytesPrefix(string __0, ref byte[] __result)
    {
        if (TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes)
            && !isRes
            && File.Exists(resolved))
        {
            _lastFileOpenError = Godot.Error.Ok;
            __result = File.ReadAllBytes(resolved);
        }
        else
        {
            _lastFileOpenError = Godot.Error.FileNotFound;
            __result = [];
        }
        return false;
    }

    private static bool FileGetAsTextPrefix(Godot.FileAccess __instance, bool __0, ref string __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanRead: true } stream)
        {
            __result = string.Empty;
            return false;
        }
        long savedPos = stream.Position;
        try
        {
            stream.Position = 0;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096, leaveOpen: true);
            var text = reader.ReadToEnd();
            __result = __0 ? text.Replace("\r", string.Empty, StringComparison.Ordinal) : text;
        }
        finally
        {
            stream.Position = savedPos;
        }
        return false;
    }

    private static bool FileGetLinePrefix(Godot.FileAccess __instance, ref string __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanRead: true } stream)
        {
            __result = string.Empty;
            return false;
        }
        var bytes = new List<byte>();
        int next;
        while ((next = stream.ReadByte()) != -1)
        {
            if (next == '\n') break;
            bytes.Add((byte)next);
        }
        if (bytes.Count > 0 && bytes[^1] == '\r')
            bytes.RemoveAt(bytes.Count - 1);
        __result = bytes.Count == 0 ? string.Empty : Encoding.UTF8.GetString(bytes.ToArray());
        return false;
    }

    private static bool FileGetBufferPrefix(Godot.FileAccess __instance, long __0, ref byte[] __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanRead: true } stream || __0 <= 0)
        {
            __result = [];
            return false;
        }
        int requested = (int)Math.Min(__0, int.MaxValue);
        var buffer = new byte[requested];
        int totalRead = 0;
        while (totalRead < requested)
        {
            int read = stream.Read(buffer, totalRead, requested - totalRead);
            if (read == 0) break;
            totalRead += read;
        }
        if (totalRead != requested)
            Array.Resize(ref buffer, totalRead);
        __result = buffer;
        return false;
    }

    private static bool FileGetLengthPrefix(Godot.FileAccess __instance, ref ulong __result)
    {
        var state = GetOpenFileState(__instance);
        __result = state?.Stream is { } stream ? (ulong)stream.Length : 0UL;
        return false;
    }

    private static bool FileGetPositionPrefix(Godot.FileAccess __instance, ref ulong __result)
    {
        var state = GetOpenFileState(__instance);
        __result = state?.Stream is { } stream ? (ulong)stream.Position : 0UL;
        return false;
    }

    private static bool FileSeekPrefix(Godot.FileAccess __instance, ulong __0)
    {
        if (GetOpenFileState(__instance)?.Stream is { CanSeek: true } stream)
            stream.Seek((long)Math.Min(__0, long.MaxValue), SeekOrigin.Begin);
        return false;
    }

    private static bool FileSeekEndPrefix(Godot.FileAccess __instance, long __0)
    {
        if (GetOpenFileState(__instance)?.Stream is { CanSeek: true } stream)
            stream.Seek(__0, SeekOrigin.End);
        return false;
    }

    private static bool FileEofReachedPrefix(Godot.FileAccess __instance, ref bool __result)
    {
        var state = GetOpenFileState(__instance);
        __result = state?.Stream is not { } stream || stream.Position >= stream.Length;
        return false;
    }

    private static bool FileIsOpenPrefix(Godot.FileAccess __instance, ref bool __result)
    {
        __result = GetOpenFileState(__instance)?.Stream is not null;
        return false;
    }

    private static bool FileGetPathPrefix(Godot.FileAccess __instance, ref string __result)
    {
        __result = GetOpenFileState(__instance)?.OriginalPath ?? string.Empty;
        return false;
    }

    private static bool FileGetPathAbsolutePrefix(Godot.FileAccess __instance, ref string __result)
    {
        __result = GetOpenFileState(__instance)?.ResolvedPath ?? string.Empty;
        return false;
    }

    private static bool FileGetErrorPrefix(Godot.FileAccess __instance, ref Godot.Error __result)
    {
        __result = GetOpenFileState(__instance)?.Error ?? Godot.Error.Unconfigured;
        return false;
    }

    private static bool FileStoreStringPrefix(Godot.FileAccess __instance, string __0, ref bool __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanWrite: true } stream)
        {
            __result = false;
            return false;
        }
        var bytes = Encoding.UTF8.GetBytes(__0 ?? string.Empty);
        stream.Write(bytes, 0, bytes.Length);
        __result = true;
        return false;
    }

    private static bool FileStoreLinePrefix(Godot.FileAccess __instance, string __0, ref bool __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanWrite: true } stream)
        {
            __result = false;
            return false;
        }
        var bytes = Encoding.UTF8.GetBytes((__0 ?? string.Empty) + "\n");
        stream.Write(bytes, 0, bytes.Length);
        __result = true;
        return false;
    }

    private static bool FileStoreBufferPrefix(Godot.FileAccess __instance, byte[]? __0, ref bool __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanWrite: true } stream)
        {
            __result = false;
            return false;
        }
        if (__0 is { Length: > 0 })
            stream.Write(__0, 0, __0.Length);
        __result = true;
        return false;
    }

    private static bool FileStore8Prefix(Godot.FileAccess __instance, byte __0, ref bool __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanWrite: true } stream)
        {
            __result = false;
            return false;
        }
        stream.WriteByte(__0);
        __result = true;
        return false;
    }

    private static bool FileGet8Prefix(Godot.FileAccess __instance, ref byte __result)
    {
        var state = GetOpenFileState(__instance);
        if (state?.Stream is not { CanRead: true } stream)
        {
            __result = 0;
            return false;
        }
        int value = stream.ReadByte();
        __result = value < 0 ? (byte)0 : (byte)value;
        return false;
    }

    private static bool FileFlushPrefix(Godot.FileAccess __instance)
    {
        GetOpenFileState(__instance)?.Stream?.Flush();
        return false;
    }

    private static bool FileClosePrefix(Godot.FileAccess __instance)
    {
        if (GetOpenFileState(__instance) is { } state)
            CloseFileState(state);
        return false;
    }

    // --- Godot.DirAccess ---
    private static DirState? GetDirState(Godot.DirAccess instance) =>
        DirStates.TryGetValue(instance, out var state) ? state : null;

    private static bool DirOpenPrefix(string __0, ref Godot.DirAccess? __result)
    {
        if (!TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes)
            || isRes
            || !Directory.Exists(resolved))
        {
            _lastDirOpenError = Godot.Error.FileNotFound;
            __result = null;
            return false;
        }
        var da = CreateUninitializedGodotObject<Godot.DirAccess>();
        DirStates.AddOrUpdate(da, new DirState { CurrentDir = resolved });
        _lastDirOpenError = Godot.Error.Ok;
        __result = da;
        return false;
    }

    private static bool DirGetOpenErrorPrefix(ref Godot.Error __result)
    {
        __result = _lastDirOpenError;
        return false;
    }

    private static bool DirExistsAbsolutePrefix(string __0, ref bool __result)
    {
        __result = TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes)
            && !isRes
            && Directory.Exists(resolved);
        return false;
    }

    private static bool MakeDirAbsolutePrefix(string __0, ref Godot.Error __result)
    {
        __result = MakeDirCore(__0, baseDir: null, recursive: false);
        return false;
    }

    private static bool MakeDirRecursiveAbsolutePrefix(string __0, ref Godot.Error __result)
    {
        __result = MakeDirCore(__0, baseDir: null, recursive: true);
        return false;
    }

    private static Godot.Error MakeDirCore(string? path, string? baseDir, bool recursive)
    {
        if (!TryResolvePath(path, allowWrite: true, baseDir, out var resolved, out _))
            return Godot.Error.Unauthorized;
        try
        {
            if (Directory.Exists(resolved))
                return Godot.Error.Ok;
            if (!recursive)
            {
                var parent = Path.GetDirectoryName(resolved);
                if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
                    return Godot.Error.CantCreate;
            }
            Directory.CreateDirectory(resolved);
            return Godot.Error.Ok;
        }
        catch (UnauthorizedAccessException)
        {
            return Godot.Error.Unauthorized;
        }
        catch (IOException)
        {
            return Godot.Error.CantCreate;
        }
    }

    private static string[] EnumerateDirectoryNames(string resolvedDir, bool directories, bool includeHidden)
    {
        if (!Directory.Exists(resolvedDir)) return [];
        var dirInfo = new DirectoryInfo(resolvedDir);
        FileSystemInfo[] items = directories ? dirInfo.GetDirectories() : dirInfo.GetFiles();
        return items
            .Where(item => (item.Attributes & FileAttributes.ReparsePoint) == 0)
            .Where(item => includeHidden || ((item.Attributes & FileAttributes.Hidden) == 0 && !item.Name.StartsWith('.')))
            .Select(item => item.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    private static bool DirGetFilesAtPrefix(string __0, ref string[] __result)
    {
        __result = TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes) && !isRes
            ? EnumerateDirectoryNames(resolved, directories: false, includeHidden: false)
            : [];
        return false;
    }

    private static bool DirGetDirectoriesAtPrefix(string __0, ref string[] __result)
    {
        __result = TryResolvePath(__0, allowWrite: false, baseDir: null, out var resolved, out var isRes) && !isRes
            ? EnumerateDirectoryNames(resolved, directories: true, includeHidden: false)
            : [];
        return false;
    }

    private static Godot.Error RenameCore(string? from, string? to, string? baseDir)
    {
        if (!TryResolvePath(from, allowWrite: true, baseDir, out var resolvedFrom, out _)
            || !TryResolvePath(to, allowWrite: true, baseDir, out var resolvedTo, out _))
            return Godot.Error.Unauthorized;

        try
        {
            if (File.Exists(resolvedFrom))
            {
                File.Move(resolvedFrom, resolvedTo, overwrite: true);
                return Godot.Error.Ok;
            }
            if (Directory.Exists(resolvedFrom))
            {
                Directory.Move(resolvedFrom, resolvedTo);
                return Godot.Error.Ok;
            }
            return Godot.Error.FileNotFound;
        }
        catch (UnauthorizedAccessException)
        {
            return Godot.Error.Unauthorized;
        }
        catch (IOException)
        {
            return Godot.Error.Failed;
        }
    }

    private static Godot.Error RemoveCore(string? path, string? baseDir)
    {
        if (!TryResolvePath(path, allowWrite: true, baseDir, out var resolved, out _))
            return Godot.Error.Unauthorized;

        try
        {
            if (File.Exists(resolved))
            {
                File.Delete(resolved);
                return Godot.Error.Ok;
            }
            if (Directory.Exists(resolved))
            {
                Directory.Delete(resolved, recursive: false);
                return Godot.Error.Ok;
            }
            return Godot.Error.FileNotFound;
        }
        catch (UnauthorizedAccessException)
        {
            return Godot.Error.Unauthorized;
        }
        catch (IOException)
        {
            return Godot.Error.Failed;
        }
    }

    private static bool DirRenameAbsolutePrefix(string __0, string __1, ref Godot.Error __result)
    {
        __result = RenameCore(__0, __1, baseDir: null);
        return false;
    }

    private static bool DirRemoveAbsolutePrefix(string __0, ref Godot.Error __result)
    {
        __result = RemoveCore(__0, baseDir: null);
        return false;
    }

    private static bool DirListDirBeginPrefix(Godot.DirAccess __instance, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        if (state is null || !Directory.Exists(state.CurrentDir))
        {
            __result = Godot.Error.Unconfigured;
            return false;
        }
        var entries = new List<(string Name, bool IsDir)>();
        if (state.IncludeNavigational)
        {
            entries.Add((".", true));
            entries.Add(("..", true));
        }
        foreach (var dir in EnumerateDirectoryNames(state.CurrentDir, directories: true, state.IncludeHidden))
            entries.Add((dir, true));
        foreach (var file in EnumerateDirectoryNames(state.CurrentDir, directories: false, state.IncludeHidden))
            entries.Add((file, false));
        state.Entries = entries;
        state.Index = 0;
        state.CurrentIsDir = false;
        __result = Godot.Error.Ok;
        return false;
    }

    private static bool DirGetNextPrefix(Godot.DirAccess __instance, ref string __result)
    {
        var state = GetDirState(__instance);
        if (state?.Entries is null || state.Index >= state.Entries.Count)
        {
            if (state is not null) state.CurrentIsDir = false;
            __result = string.Empty;
            return false;
        }
        var entry = state.Entries[state.Index++];
        state.CurrentIsDir = entry.IsDir;
        __result = entry.Name;
        return false;
    }

    private static bool DirCurrentIsDirPrefix(Godot.DirAccess __instance, ref bool __result)
    {
        __result = GetDirState(__instance)?.CurrentIsDir ?? false;
        return false;
    }

    private static bool DirListDirEndPrefix(Godot.DirAccess __instance)
    {
        if (GetDirState(__instance) is { } state)
        {
            state.Entries = null;
            state.Index = 0;
            state.CurrentIsDir = false;
        }
        return false;
    }

    private static bool DirGetFilesPrefix(Godot.DirAccess __instance, ref string[] __result)
    {
        var state = GetDirState(__instance);
        __result = state is null
            ? []
            : EnumerateDirectoryNames(state.CurrentDir, directories: false, state.IncludeHidden);
        return false;
    }

    private static bool DirGetDirectoriesPrefix(Godot.DirAccess __instance, ref string[] __result)
    {
        var state = GetDirState(__instance);
        __result = state is null
            ? []
            : EnumerateDirectoryNames(state.CurrentDir, directories: true, state.IncludeHidden);
        return false;
    }

    private static bool DirGetCurrentDirPrefix(Godot.DirAccess __instance, bool __0, ref string __result)
    {
        __result = GetDirState(__instance)?.CurrentDir ?? string.Empty;
        return false;
    }

    private static bool DirChangeDirPrefix(Godot.DirAccess __instance, string __0, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        if (state is null)
        {
            __result = Godot.Error.Unconfigured;
            return false;
        }
        if (!TryResolvePath(__0, allowWrite: false, state.CurrentDir, out var resolved, out var isRes)
            || isRes
            || !Directory.Exists(resolved))
        {
            __result = Godot.Error.FileNotFound;
            return false;
        }
        state.CurrentDir = resolved;
        state.Entries = null;
        state.Index = 0;
        __result = Godot.Error.Ok;
        return false;
    }

    private static bool DirMakeDirPrefix(Godot.DirAccess __instance, string __0, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        __result = state is null ? Godot.Error.Unconfigured : MakeDirCore(__0, state.CurrentDir, recursive: false);
        return false;
    }

    private static bool DirMakeDirRecursivePrefix(Godot.DirAccess __instance, string __0, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        __result = state is null ? Godot.Error.Unconfigured : MakeDirCore(__0, state.CurrentDir, recursive: true);
        return false;
    }

    private static bool DirInstanceFileExistsPrefix(Godot.DirAccess __instance, string __0, ref bool __result)
    {
        var state = GetDirState(__instance);
        __result = state is not null
            && TryResolvePath(__0, allowWrite: false, state.CurrentDir, out var resolved, out var isRes)
            && !isRes
            && File.Exists(resolved);
        return false;
    }

    private static bool DirInstanceDirExistsPrefix(Godot.DirAccess __instance, string __0, ref bool __result)
    {
        var state = GetDirState(__instance);
        __result = state is not null
            && TryResolvePath(__0, allowWrite: false, state.CurrentDir, out var resolved, out var isRes)
            && !isRes
            && Directory.Exists(resolved);
        return false;
    }

    private static bool DirRenamePrefix(Godot.DirAccess __instance, string __0, string __1, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        __result = state is null ? Godot.Error.Unconfigured : RenameCore(__0, __1, state.CurrentDir);
        return false;
    }

    private static bool DirRemovePrefix(Godot.DirAccess __instance, string __0, ref Godot.Error __result)
    {
        var state = GetDirState(__instance);
        __result = state is null ? Godot.Error.Unconfigured : RemoveCore(__0, state.CurrentDir);
        return false;
    }

    private static bool DirGetIncludeNavigationalPrefix(Godot.DirAccess __instance, ref bool __result)
    {
        __result = GetDirState(__instance)?.IncludeNavigational ?? false;
        return false;
    }

    private static bool DirSetIncludeNavigationalPrefix(Godot.DirAccess __instance, bool __0)
    {
        if (GetDirState(__instance) is { } state) state.IncludeNavigational = __0;
        return false;
    }

    private static bool DirGetIncludeHiddenPrefix(Godot.DirAccess __instance, ref bool __result)
    {
        __result = GetDirState(__instance)?.IncludeHidden ?? false;
        return false;
    }

    private static bool DirSetIncludeHiddenPrefix(Godot.DirAccess __instance, bool __0)
    {
        if (GetDirState(__instance) is { } state) state.IncludeHidden = __0;
        return false;
    }

    // --- Godot.ResourceLoader ---
    private static bool ResourceThreadStatusLoadedPrefix(ref Godot.ResourceLoader.ThreadLoadStatus __result)
    {
        __result = Godot.ResourceLoader.ThreadLoadStatus.Loaded;
        return false;
    }

    // --- Godot.Time ---
    private static bool TicksMsecPrefix(ref ulong __result)
    {
        __result = (ulong)Clock.ElapsedMilliseconds;
        return false;
    }

    private static bool TicksUsecPrefix(ref ulong __result)
    {
        __result = (ulong)(Clock.ElapsedTicks * 1_000_000L / Stopwatch.Frequency);
        return false;
    }

    private static bool UnixTimePrefix(ref double __result)
    {
        __result = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
        return false;
    }

    // --- Godot.GD ---
    private static bool GdRandRangeDoublePrefix(double __0, double __1, ref double __result)
    {
        var rng = Program.CurrentPlayer?.RunState.Rng.Niche;
        __result = rng is not null ? rng.NextDouble(__0, __1) : __0;
        return false;
    }

    private static bool GdRandRangeIntPrefix(int __0, int __1, ref int __result)
    {
        var rng = Program.CurrentPlayer?.RunState.Rng.Niche;
        __result = rng is not null && __1 >= __0 ? rng.NextInt(__0, __1 + 1) : __0;
        return false;
    }

    // --- Godot.StringExtensions ---
    private static bool SimplifyPathPrefix(string __0, ref string __result)
    {
        __result = (__0 ?? string.Empty).Replace('\\', '/');
        return false;
    }

    private static bool GetFilePrefix(string __0, ref string __result)
    {
        __result = Path.GetFileName(__0 ?? string.Empty);
        return false;
    }

    // --- Godot.RandomNumberGenerator ---
    private static ManagedRngState GetRngState(Godot.RandomNumberGenerator rng) => RngStates.GetOrCreateValue(rng);

    private static void InitializeHeadlessRng(Godot.RandomNumberGenerator instance) => _ = GetRngState(instance);

    private static bool RngRandomizePrefix(Godot.RandomNumberGenerator __instance)
    {
        var state = GetRngState(__instance);
        state.Seed = unchecked((ulong)Clock.ElapsedTicks);
        state.State = state.Seed;
        state.Random = new Random(unchecked((int)state.Seed));
        return false;
    }

    private static bool RngSetSeedPrefix(Godot.RandomNumberGenerator __instance, ulong __0)
    {
        var state = GetRngState(__instance);
        state.Seed = __0;
        state.State = __0;
        state.Random = new Random(unchecked((int)__0));
        return false;
    }

    private static bool RngGetSeedPrefix(Godot.RandomNumberGenerator __instance, ref ulong __result)
    {
        __result = GetRngState(__instance).Seed;
        return false;
    }

    private static bool RngSetStatePrefix(Godot.RandomNumberGenerator __instance, ulong __0)
    {
        GetRngState(__instance).State = __0;
        return false;
    }

    private static bool RngGetStatePrefix(Godot.RandomNumberGenerator __instance, ref ulong __result)
    {
        __result = GetRngState(__instance).State;
        return false;
    }

    private static bool RngRandiPrefix(Godot.RandomNumberGenerator __instance, ref uint __result)
    {
        __result = unchecked((uint)GetRngState(__instance).Random.NextInt64(0, (long)uint.MaxValue + 1));
        return false;
    }

    private static bool RngRandfPrefix(Godot.RandomNumberGenerator __instance, ref float __result)
    {
        __result = GetRngState(__instance).Random.NextSingle();
        return false;
    }

    private static bool RngRandiRangePrefix(Godot.RandomNumberGenerator __instance, int __0, int __1, ref int __result)
    {
        __result = __1 <= __0 ? __0 : GetRngState(__instance).Random.Next(__0, __1 == int.MaxValue ? int.MaxValue : __1 + 1);
        return false;
    }

    private static bool RngRandfRangePrefix(Godot.RandomNumberGenerator __instance, float __0, float __1, ref float __result)
    {
        __result = __0 + (__1 - __0) * GetRngState(__instance).Random.NextSingle();
        return false;
    }

    // --- Godot.Timer ---
    private static ManagedTimerState GetTimerState(Godot.Timer timer) => TimerStates.GetOrCreateValue(timer);

    private static bool TimerSetWaitTimePrefix(Godot.Timer __instance, double __0) { GetTimerState(__instance).WaitTime = __0; return false; }
    private static bool TimerGetWaitTimePrefix(Godot.Timer __instance, ref double __result) { __result = GetTimerState(__instance).WaitTime; return false; }
    private static bool TimerSetOneShotPrefix(Godot.Timer __instance, bool __0) { GetTimerState(__instance).OneShot = __0; return false; }
    private static bool TimerIsOneShotPrefix(Godot.Timer __instance, ref bool __result) { __result = GetTimerState(__instance).OneShot; return false; }
    private static bool TimerSetAutostartPrefix(Godot.Timer __instance, bool __0) { GetTimerState(__instance).Autostart = __0; return false; }
    private static bool TimerHasAutostartPrefix(Godot.Timer __instance, ref bool __result) { __result = GetTimerState(__instance).Autostart; return false; }
    private static bool TimerSetPausedPrefix(Godot.Timer __instance, bool __0) { GetTimerState(__instance).Paused = __0; return false; }
    private static bool TimerIsPausedPrefix(Godot.Timer __instance, ref bool __result) { __result = GetTimerState(__instance).Paused; return false; }
    private static bool TimerSetIgnoreTimeScalePrefix(Godot.Timer __instance, bool __0) { GetTimerState(__instance).IgnoreTimeScale = __0; return false; }
    private static bool TimerIsIgnoringTimeScalePrefix(Godot.Timer __instance, ref bool __result) { __result = GetTimerState(__instance).IgnoreTimeScale; return false; }
    private static bool TimerIsStoppedPrefix(Godot.Timer __instance, ref bool __result) { __result = GetTimerState(__instance).Stopped; return false; }
    private static bool TimerGetTimeLeftPrefix(Godot.Timer __instance, ref double __result) { var s = GetTimerState(__instance); __result = s.Stopped ? 0.0 : s.WaitTime; return false; }
    private static bool TimerSetProcessCallbackPrefix(Godot.Timer __instance, Godot.Timer.TimerProcessCallback __0) { GetTimerState(__instance).ProcessCallback = __0; return false; }
    private static bool TimerGetProcessCallbackPrefix(Godot.Timer __instance, ref Godot.Timer.TimerProcessCallback __result) { __result = GetTimerState(__instance).ProcessCallback; return false; }
    private static bool TimerStartPrefix(Godot.Timer __instance, double __0) { var s = GetTimerState(__instance); if (__0 > 0) s.WaitTime = __0; s.Stopped = false; return false; }
    private static bool TimerStopPrefix(Godot.Timer __instance) { GetTimerState(__instance).Stopped = true; return false; }
    private static bool TimerAddTimeoutPrefix(Godot.Timer __instance, Action __0) { GetTimerState(__instance).Timeout += __0; return false; }
    private static bool TimerRemoveTimeoutPrefix(Godot.Timer __instance, Action __0) { GetTimerState(__instance).Timeout -= __0; return false; }

    // --- Godot.Node (fallback for unbacked headless nodes after mod-specific observers) ---
    private static bool NodeAddChildPrefix(Godot.Node? __instance, Godot.Node? __0)
    {
        if (__instance is null || __instance.NativeInstance == IntPtr.Zero || __0 is null || __0.NativeInstance == IntPtr.Zero)
            return false;
        return true;
    }

    private static bool NodeQueueFreePrefix(Godot.Node __instance)
    {
        if (__instance is Godot.Timer timer)
        {
            var state = GetTimerState(timer);
            state.Timeout = null;
            state.Stopped = true;
            return false;
        }
        return __instance.NativeInstance != IntPtr.Zero;
    }
}
