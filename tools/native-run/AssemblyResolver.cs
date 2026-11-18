using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using SimulatorLab.Core;
namespace OfflineSearchHarness;
internal static class AssemblyResolver
{
    static string? repairedAssemblyName;
    static CanonicalInputProfileV1 ReadProfile(string path)
    {
        try
        {
            var profile = CanonicalInputProfileV1.FromJson(File.ReadAllText(path));
            var errors = profile.Validate();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("; ", errors));
            return profile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { throw new InvalidOperationException("Canonical profile failed typed validation", ex); }
    }
    static string Required(JsonElement row,string name)
        => row.TryGetProperty(name,out var value) && value.ValueKind==JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()! : throw new InvalidOperationException($"Profile-bound manifest field is missing: {name}");
    static JsonDocument ReadEnvironmentJson(string variable,string label)
    {
        var path=Environment.GetEnvironmentVariable(variable);
        if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))throw new InvalidOperationException($"Profile-bound {label} is missing");
        try{return JsonDocument.Parse(File.ReadAllText(path));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
        {throw new InvalidOperationException($"Profile-bound {label} is unreadable",ex);}
    }
    static void VerifyProfileLineage(JsonDocument buildManifest)
    {
        var profilePath=Environment.GetEnvironmentVariable("SIMULATORLAB_NATIVE_PROFILE_PATH");
        if(string.IsNullOrWhiteSpace(profilePath))return;
        var profile=ReadProfile(profilePath);
        var expectedProfileId=profile.ProfileId;
        var expectedProfileDigest=profile.ProfileDigest;
        var manifestRoot=buildManifest.RootElement.GetProperty("manifest");
        if(!manifestRoot.TryGetProperty("canonicalProfile",out var buildProfile))throw new InvalidOperationException("Native build is missing canonical profile lineage");
        if(!string.Equals(Required(buildProfile,"profileId"),expectedProfileId,StringComparison.Ordinal) ||
           !string.Equals(Required(buildProfile,"profileDigest"),expectedProfileDigest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Native build profile lineage does not match canonical profile");

        using var preflight=ReadEnvironmentJson("SIMULATORLAB_NATIVE_PREFLIGHT_PATH","preflight manifest");
        var preflightRoot=preflight.RootElement;
        if(!string.Equals(Required(preflightRoot,"profileId"),expectedProfileId,StringComparison.Ordinal) ||
           !string.Equals(Required(preflightRoot,"profileDigest"),expectedProfileDigest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Native preflight lineage does not match canonical profile");
        var outcome=Required(preflightRoot,"outcome");
        if(outcome is not ("Ready" or "Repaired") || !preflightRoot.TryGetProperty("originalBytesPreserved",out var preserved) || preserved.ValueKind!=JsonValueKind.True)
            throw new InvalidOperationException($"Native preflight is not loadable: {outcome}");
        var repairedPath=Environment.GetEnvironmentVariable("SIMULATORLAB_NATIVE_REPAIRED_COPY_PATH");
        if(outcome=="Repaired")
        {
            if(string.IsNullOrWhiteSpace(repairedPath)||!File.Exists(repairedPath))throw new InvalidOperationException("Native repaired preflight requires a repaired copy");
            var repairedDigest=preflightRoot.TryGetProperty("repairedAssemblySha256",out var digest) ? digest.GetString() : null;
            var actualDigest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(repairedPath)));
            if(string.IsNullOrWhiteSpace(repairedDigest)||!string.Equals(actualDigest,repairedDigest,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Native repaired copy digest does not match preflight");
            repairedAssemblyName=AssemblyName.GetAssemblyName(repairedPath).Name;
        }
        else if(!string.IsNullOrWhiteSpace(repairedPath))throw new InvalidOperationException("Native repaired copy supplied for a Ready preflight");

        using var resolution=ReadEnvironmentJson("SIMULATORLAB_NATIVE_RESOLUTION_PATH","dependency-resolution manifest");
        var resolutionRoot=resolution.RootElement;
        if(!string.Equals(Required(resolutionRoot,"profileId"),expectedProfileId,StringComparison.Ordinal) ||
           !string.Equals(Required(resolutionRoot,"profileDigest"),expectedProfileDigest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Native dependency-resolution lineage does not match canonical profile");
        if(!resolutionRoot.TryGetProperty("isSuccess",out var success) || success.ValueKind!=JsonValueKind.True)
            throw new InvalidOperationException("Native dependency resolution is not successful");
        var target=profile.TargetGameVersion;
        if(!string.Equals(Required(resolutionRoot,"targetGameVersion"),target,StringComparison.Ordinal))throw new InvalidOperationException("Native dependency-resolution target is not exact");
        if(resolutionRoot.TryGetProperty("diagnostics",out var diagnostics) && diagnostics.ValueKind==JsonValueKind.Array && diagnostics.GetArrayLength()!=0)
            throw new InvalidOperationException("Native dependency resolution contains diagnostics");
        if(resolutionRoot.TryGetProperty("selectedVariants",out var variants) && variants.ValueKind==JsonValueKind.Array)
            foreach(var variant in variants.EnumerateArray())
            {
                if(!string.Equals(Required(variant,"targetGameVersion"),target,StringComparison.Ordinal))throw new InvalidOperationException("Native resolver selected a non-exact compatibility variant");
                if(variant.TryGetProperty("modId",out var modId) && modId.GetString()=="STS2-RitsuLib" && Required(variant,"targetGameVersion")=="0.113.0")throw new InvalidOperationException("STS2-RitsuLib 0.113.0 cannot be promoted to 0.113.1");
            }
    }
    internal static void VerifyGame()
    {
        string file=Path.Combine((string)AppContext.GetData("Sts2DataDir")!,"sts2.dll");
        var manifestPath=Path.Combine(AppContext.BaseDirectory,"build-manifest.json");
        if(!File.Exists(manifestPath))manifestPath=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../build-manifest.json"));
        if(!File.Exists(manifestPath))throw new InvalidOperationException("Profile-bound build manifest is missing");
        using var manifest=JsonDocument.Parse(File.ReadAllText(manifestPath));
        VerifyProfileLineage(manifest);
        var game=manifest.RootElement.GetProperty("manifest").GetProperty("game");
        var expected=game.TryGetProperty("sts2Sha256",out var hash) ? hash.GetString() : "0861BFA1DF347538D932F22D580E75420F08082792EB914E53B4882764ACDBE9";
        var actual=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        if(string.IsNullOrWhiteSpace(expected)||!string.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Game hash changed");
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
