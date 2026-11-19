using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using SimulatorLab.Core;

namespace OfflineSearchHarness;

/// <summary>
/// Headless host tripwire that replaces uninitialized GodotSharp native
/// callback entries on <c>Godot.NativeInterop.NativeFuncs</c> with managed
/// detours throwing <see cref="GodotNativeUnavailableException"/> instead of
/// dereferencing null native function pointers (<c>0xC0000005</c>).
/// </summary>
internal static class GodotNativeTripwire
{
    internal sealed record Hit(string NativeMethod, string Message, string StackSummary);

    private static readonly object Sync = new();
    private static readonly List<object> RetainedDetours = [];
    private static readonly List<Hit> RecordedHits = [];
    private static readonly MethodInfo CreateExceptionMethod =
        typeof(GodotNativeTripwire).GetMethod(nameof(CreateUnavailableException), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static bool _installed;
    private static bool _active;
    private static int _detouredCount;
    private static int _skippedCount;
    private static int _failedCount;
    private static Hit? _lastHit;

    internal static bool Installed => _installed;
    internal static bool Active => _active;
    internal static int DetouredCount => _detouredCount;
    internal static int FailedCount => _failedCount;

    internal static Hit? LastHit
    {
        get { lock (Sync) return _lastHit; }
    }

    internal static void Install()
    {
        lock (Sync)
        {
            if (_installed) return;
            _installed = true;

            var nativeFuncs = typeof(Godot.GodotObject).Assembly.GetType("Godot.NativeInterop.NativeFuncs", throwOnError: false);
            if (nativeFuncs is null) return;

            var initializedField = nativeFuncs.GetField("initialized", BindingFlags.Static | BindingFlags.NonPublic);
            if (initializedField?.GetValue(null) is true)
            {
                _active = false;
                return;
            }

            var callbacksField = nativeFuncs.GetField("_unmanagedCallbacks", BindingFlags.Static | BindingFlags.NonPublic);
            if (callbacksField is null) return;

            var harmonyAsm = typeof(HarmonyLib.Harmony).Assembly;
            var detourFactoryType = harmonyAsm.GetType("MonoMod.Core.DetourFactory", throwOnError: true)!;
            var platformTripleType = harmonyAsm.GetType("MonoMod.Core.Platforms.PlatformTriple", throwOnError: true)!;
            var detourFactory = detourFactoryType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
            var platformTriple = platformTripleType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
            var tryDisableInlining = platformTripleType.GetMethod("TryDisableInlining")!;
            var createDetour = detourFactoryType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "CreateDetour" && m.GetParameters().Length == 4);

            var fieldToken = BitConverter.GetBytes(callbacksField.MetadataToken);
            var methods = nativeFuncs.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

            int index = 0;
            foreach (var method in methods)
            {
                index++;
                var il = method.IsGenericMethodDefinition ? null : method.GetMethodBody()?.GetILAsByteArray();
                if (il is null || !ReferencesUnmanagedCallbacksField(il, fieldToken))
                {
                    _skippedCount++;
                    continue;
                }

                try
                {
                    var parameterTypes = method.GetParameters().Select(p => p.ParameterType).ToArray();
                    var stub = new DynamicMethod(
                        $"GodotNativeTripwire_{method.Name}_{index}",
                        method.ReturnType,
                        parameterTypes,
                        typeof(GodotNativeTripwire).Module,
                        skipVisibility: true);
                    var generator = stub.GetILGenerator();
                    generator.Emit(OpCodes.Ldstr, method.Name);
                    generator.Emit(OpCodes.Call, CreateExceptionMethod);
                    generator.Emit(OpCodes.Throw);

                    tryDisableInlining.Invoke(platformTriple, [method]);
                    var detour = createDetour.Invoke(null, [detourFactory, method, stub, true])!;
                    RetainedDetours.Add(detour);
                    _detouredCount++;
                }
                catch
                {
                    _failedCount++;
                }
            }

            _active = _detouredCount > 0;
        }
    }

    internal static object Snapshot()
    {
        lock (Sync)
        {
            return new
            {
                installed = _installed,
                active = _active,
                detouredCount = _detouredCount,
                skippedCount = _skippedCount,
                failedCount = _failedCount,
                hitCount = RecordedHits.Count,
                lastMethod = _lastHit?.NativeMethod,
                hits = RecordedHits.Select(h => new { h.NativeMethod, h.Message }).ToArray(),
            };
        }
    }

    internal static void ClearRecordedHits()
    {
        lock (Sync)
        {
            RecordedHits.Clear();
            _lastHit = null;
        }
    }

    private static GodotNativeUnavailableException CreateUnavailableException(string nativeMethod)
    {
        var message = $"[{RunEvidenceErrorCodes.GodotNativeUnavailable}] Headless host cannot invoke Godot native callback '{nativeMethod}' without an initialized Godot engine.";
        // Store string summaries only so collectible mod AssemblyLoadContexts are never pinned by live stack frames.
        var stackSummary = new StackTrace(skipFrames: 1, fNeedFileInfo: false).ToString();
        lock (Sync)
        {
            var hit = new Hit(nativeMethod, message, stackSummary);
            _lastHit = hit;
            if (RecordedHits.Count < 32) RecordedHits.Add(hit);
        }
        return new GodotNativeUnavailableException(nativeMethod, message);
    }

    private static bool ReferencesUnmanagedCallbacksField(byte[] il, byte[] tokenBytes)
    {
        for (int i = 0; i <= il.Length - 5; i++)
        {
            // ldsfld (0x7E) / ldsflda (0x7F) followed by 4-byte little-endian metadata token.
            if ((il[i] == 0x7E || il[i] == 0x7F)
                && il[i + 1] == tokenBytes[0]
                && il[i + 2] == tokenBytes[1]
                && il[i + 3] == tokenBytes[2]
                && il[i + 4] == tokenBytes[3])
                return true;
        }
        return false;
    }
}
