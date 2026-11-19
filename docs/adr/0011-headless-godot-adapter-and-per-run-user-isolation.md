# ADR-0011: Centralize headless Godot adaptation with per-run `user://` isolation

## Status

Accepted on 2026-11-19 for Layer 2 of `OfflineSearchHarness`.

## Context

`GodotNativeTripwire` (Layer 1) turns uninitialized `GodotSharp` native callbacks into deterministic `GodotNativeUnavailableException` (`RUN-E-GODOT-NATIVE`) failures instead of `0xC0000005` crashes. Running `0.113.1` vanilla (`Neow -> BoomingConch -> EnergyIconHelper.GetPath -> Godot.ResourceLoader..cctor`) and `STS2-RitsuLib` / `P3MakotoMod` (`Sts2HostVersion -> OS.GetDataDir`, `ModDataStore -> FileAccess/DirAccess`, `RitsuLibDataPaths -> OS.GetCacheDir / ProjectSettings.GlobalizePath`) exposed partial, duplicated Godot bypasses scattered across `GameBootstrap.cs`, `NativeHost.cs`, and per-Mod loop files (`WatcherNativeModLoop.cs`, `KaguyaNativeModLoop.cs`, `MinionNativeModLoop.cs`, `NativeFoundationModLoop.cs`).

## Decision

1. **Single reusable boundary (`HeadlessGodot`)**: Consolidate all `GodotSharp` platform adaptations (`OS`, `ProjectSettings`, `FileAccess`, `DirAccess`, `ResourceLoader`, `Time`, `Engine`, `GD`, `StringExtensions`, `Logger`, `Timer`, `RandomNumberGenerator`, `StringName`, `NodePath`, `ScriptManagerBridge`, `Callable.CallDeferred`, `GodotObject` metadata no-ops `HasMeta`/`SetMeta`/`RemoveMeta`, and presentation resource/loader stubs `Resource`, `Font`, `FontVariation`, `FontFile`, `ResourceFormatLoader`) into `tools/native-run/HeadlessGodot.cs` as a generic compatibility interface, and version `tools/native-run/GameBootstrap.cs` inside the repository.
2. **Per-run `user://` isolation**: Redirect `user://`, `offline://` / `offline:/` (produced by `MemorySaveStore.GetFullPath`), and `Godot.OS` user/data/config/cache/temp queries under the current run output directory `.build/runs/<run>/user/` (`cache/` for `OS.GetCacheDir()`, `tmp/` for `OS.GetTempDir()`). `FileAccess` and `DirAccess` perform managed `System.IO` operations strictly inside `<run>/user/` and reject writes, mkdirs, renames, deletes, path traversals, or reparse points outside that sandbox—preserving the real `%APPDATA%`, Steam save, and Workshop directories untouched.
3. **Read-only empty `res://` presentation view and lightweight presentation stubs**: Treat `res://` as a read-only empty view (`FileAccess.FileExists("res://...") -> false`, `ResourceLoader.Exists -> false`, `ResourceLoader.Load -> null`), allowing presentation queries such as `EnergyIconHelper.GetPath` to take their built-in fallback branch without constructing native `Godot.Resource` objects. When Mod theme/embedded-loader initialization (`STS2-RitsuLib.Ui` `RitsuShellThemeValueCoerce`, `RitsuLibEmbeddedPngResourceLoader`) instantiates fallback `FontVariation`, `FontFile`, `ResourceFormatLoader`, invokes `Callable.CallDeferred`, or reads/writes `GodotObject` metadata (`HasMeta`/`SetMeta`/`RemoveMeta`), `HeadlessGodot` provides lightweight unbacked presentation stubs (`FontVariation.GetBaseFont() -> null`, `Resource.GetPath() -> ""`, `FontFile.LoadDynamicFont -> Error.FileNotFound`, `Callable.CallDeferred -> no-op`).
4. **Explicit `.cctor` allowlist cooperating with `GodotNativeTripwire`**: Skip static constructors (`.cctor`) for the explicit allowlist of `HeadlessGodot`-adapted `GodotSharp` service/wrapper/presentation-stub types and generated `MethodName`/`PropertyName`/`SignalName` nested types; skip `GodotObject` subclass `.cctor`s in game/Mod assemblies unless the subclass declares non-Godot managed reference static fields (such as `System.Threading.Lock`, dictionaries, or lazy caches) with no `GodotSharp` `GodotObject`-typed static fields (which run normally because `StringName` and `NodePath` are adapted in managed code). Unadapted `GodotSharp` classes retain their original `.cctor` so `GodotNativeTripwire` continues to catch new unmodeled native dependencies immediately with `RUN-E-GODOT-NATIVE`.

## Consequences

- Per-Mod native loops no longer duplicate `OS.*` / `ScriptManagerBridge` patches or skip `RitsuLibDataPaths` teardown by name.
- Every run receives an isolated, reproducible `.build/runs/<run>/user/` directory and never shares or pollutes persistent host userdata or caches across runs.
- Any newly reached `GodotSharp` API outside the adapted allowlist fails fast with `RUN-E-GODOT-NATIVE` rather than silently succeeding or crashing.
