using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
namespace OfflineSearchHarness;
internal static class AssemblyResolver
{
    static string? repairedAssemblyName;
    internal static void VerifyGame()
    {
        string file = Path.Combine((string)AppContext.GetData("Sts2DataDir")!, "sts2.dll");
        if (!File.Exists(file)) throw new FileNotFoundException("Game assembly is missing.", file);
        var repairedPath = Environment.GetEnvironmentVariable("SIMULATORLAB_NATIVE_REPAIRED_COPY_PATH");
        if (!string.IsNullOrWhiteSpace(repairedPath) && File.Exists(repairedPath))
            repairedAssemblyName = AssemblyName.GetAssemblyName(repairedPath).Name;
    }
    [ModuleInitializer] internal static void Install() => AssemblyLoadContext.Default.Resolving += (context,name) =>
    {
        string simple=name.Name??"";
        var repairedPath=Environment.GetEnvironmentVariable("SIMULATORLAB_NATIVE_REPAIRED_COPY_PATH");
        if(repairedAssemblyName is not null && string.Equals(repairedAssemblyName,simple,StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(repairedPath) && File.Exists(repairedPath))
            return context.LoadFromAssemblyPath(Path.GetFullPath(repairedPath));
        if(simple is "MyMod" or "CombatSolver" or "BaseLib" || simple.StartsWith("STS2-RitsuLib") ||
            simple is "MinionLib" or "shadowversebydmod")
        {
            if (NativeFoundationModLoop.Enabled)
                return NativeFoundationModLoop.Resolve(context, name);
            if (MinionNativeModLoop.Enabled)
                return MinionNativeModLoop.Resolve(context, name);
            return NativeSolverProfile.Resolve(context,name);
        }
        string path=Path.Combine((string)AppContext.GetData("Sts2DataDir")!, simple+".dll");
        return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
    };
}
