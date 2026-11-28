// PROTOTYPE (throwaway benchmark for Wayfinder #65)
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace OfflineSearchHarness;

internal static class BenchResolver
{
    internal static string Sts2DataDir =>
        Environment.GetEnvironmentVariable("BENCH_STS2_DATA_DIR") is { Length: > 0 } envDir
            ? Path.GetFullPath(envDir)
            : Path.GetFullPath((string)AppContext.GetData("Sts2DataDir")!);

    internal static void VerifyGame()
    {
        string sts2 = Path.Combine(Sts2DataDir, "sts2.dll");
        if (!File.Exists(sts2))
            throw new FileNotFoundException("Game assembly sts2.dll is missing.", sts2);
    }

    [ModuleInitializer]
    internal static void Install()
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string simple = name.Name ?? string.Empty;
            if (string.IsNullOrEmpty(simple))
                return null;
            string path = Path.Combine(Sts2DataDir, simple + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
    }
}
