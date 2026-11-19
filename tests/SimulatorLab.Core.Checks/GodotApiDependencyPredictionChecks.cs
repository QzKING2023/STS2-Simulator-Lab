using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

public static class GodotApiDependencyPredictionChecks
{
    public static void Run(
        Action<string, bool> check,
        CanonicalInputProfileV1 activeProfile,
        string snapshotRoot,
        string snapshotManifest,
        P3MakotoStaticIntakeV1 p3StaticIntake,
        P3MakotoStaticIntakeV1 observedP3StaticIntake)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(activeProfile);
        ArgumentNullException.ThrowIfNull(p3StaticIntake);
        ArgumentNullException.ThrowIfNull(observedP3StaticIntake);

        using var syntheticPe = BuildSyntheticGodotModAssemblyStream();
        var synthetic = GodotNativeApiDependencyPredictor.AnalyzeAssembly(syntheticPe);

        check("synthetic GodotSharp PE scan marks prediction advisory-only",
            synthetic.Schema == GodotNativeApiDependencyPredictionV1.SchemaName && synthetic.AdvisoryOnly);

        check("synthetic GodotSharp PE scan extracts sorted referenced types including generic TypeSpecification",
            synthetic.ReferencedTypes.SequenceEqual([
                "Godot.AudioServer",
                "Godot.Collections.Array",
                "Godot.DirAccess",
                "Godot.DisplayServer",
                "Godot.FileAccess",
                "Godot.Node",
                "Godot.OS",
                "Godot.ResourceLoader",
                "Godot.StringName",
            ]));

        check("synthetic GodotSharp PE scan classifies adapted vs potential unadapted types",
            synthetic.AdaptedTypes.SequenceEqual([
                "Godot.DirAccess",
                "Godot.FileAccess",
                "Godot.Node",
                "Godot.OS",
                "Godot.ResourceLoader",
                "Godot.StringName",
            ])
            && synthetic.PotentialUnadaptedTypes.SequenceEqual([
                "Godot.AudioServer",
                "Godot.Collections.Array",
                "Godot.DisplayServer",
            ]));

        check("synthetic GodotSharp PE scan computes exact member set difference against HeadlessGodot",
            synthetic.AdaptedMembers.SequenceEqual([
                "Godot.DirAccess.Open",
                "Godot.FileAccess.Open",
                "Godot.Node.AddChild",
                "Godot.OS.GetUserDataDir",
                "Godot.ResourceLoader.Load",
                "Godot.StringName..ctor",
            ])
            && synthetic.PotentialUnadaptedApis.SequenceEqual([
                "Godot.AudioServer.GetMixRate",
                "Godot.Collections.Array.Add",
                "Godot.DisplayServer.GetName",
                "Godot.Node.GetTree",
            ]));

        check("static GodotSharp scan never loads target Mod assemblies into AppDomain",
            AppDomain.CurrentDomain.GetAssemblies().All(a =>
                !string.Equals(a.GetName().Name, "SyntheticGodotMod", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(a.GetName().Name, "P3MakotoMod", StringComparison.OrdinalIgnoreCase)));

        var p3Godot = p3StaticIntake.GodotApiDependencies;
        check("S4A static intake exposes advisory GodotSharp prediction with adapted and core types",
            p3Godot.AdvisoryOnly
            && p3Godot.ReferencedTypes.Contains("Godot.FileAccess", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.ResourceLoader", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.ProjectSettings", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.StringName", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.NodePath", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.Node", StringComparer.Ordinal)
            && (p3Godot.ReferencedTypes.Contains("Godot.OS", StringComparer.Ordinal)
                || p3Godot.ReferencedTypes.Contains("Godot.Engine", StringComparer.Ordinal))
            && p3Godot.ReferencedTypes.Contains("Godot.Time", StringComparer.Ordinal)
            && p3Godot.ReferencedTypes.Contains("Godot.GD", StringComparer.Ordinal));

        check("S4A static intake separates HeadlessGodot adapted members from potential unadapted APIs",
            p3Godot.AdaptedMembers.Contains("Godot.FileAccess.FileExists", StringComparer.Ordinal)
            && p3Godot.AdaptedMembers.Contains("Godot.ResourceLoader.Load", StringComparer.Ordinal)
            && p3Godot.AdaptedMembers.Contains("Godot.ProjectSettings.GlobalizePath", StringComparer.Ordinal)
            && p3Godot.AdaptedMembers.Contains("Godot.StringName..ctor", StringComparer.Ordinal)
            && p3Godot.AdaptedMembers.Contains("Godot.Node.AddChild", StringComparer.Ordinal)
            && p3Godot.AdaptedMembers.Contains("Godot.Node.QueueFree", StringComparer.Ordinal)
            && p3Godot.PotentialUnadaptedApis.Count > 0
            && p3Godot.PotentialUnadaptedApis.Contains("Godot.Node.GetTree", StringComparer.Ordinal)
            && !p3Godot.AdaptedMembers.Intersect(p3Godot.PotentialUnadaptedApis, StringComparer.Ordinal).Any());

        check("S4A potential unadapted GodotSharp APIs remain purely advisory and non-blocking",
            observedP3StaticIntake.GodotApiDependencies.PotentialUnadaptedApis.Count > 0
            && observedP3StaticIntake.Issues.Count == 0
            && observedP3StaticIntake.StaticDiscoverySucceeded);

        var ritsuSharedPath = Path.Combine(snapshotRoot, "3747602295", "shared", "STS2-RitsuLib.Shared.dll");
        var ritsuPrediction = GodotNativeApiDependencyPredictor.AnalyzeAssemblies([ritsuSharedPath]);
        check("ModWorker assembly prediction classifies RitsuLib Shared GodotSharp dependencies",
            ritsuPrediction.AdvisoryOnly
            && ritsuPrediction.AdaptedMembers.Contains("Godot.FileAccess.Open", StringComparer.Ordinal)
            && ritsuPrediction.AdaptedMembers.Contains("Godot.DirAccess.Open", StringComparer.Ordinal)
            && ritsuPrediction.AdaptedMembers.Contains("Godot.OS.GetCacheDir", StringComparer.Ordinal)
            && ritsuPrediction.AdaptedMembers.Contains("Godot.ProjectSettings.GlobalizePath", StringComparer.Ordinal)
            && ritsuPrediction.AdaptedMembers.Contains("Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly", StringComparer.Ordinal)
            && ritsuPrediction.PotentialUnadaptedApis.Contains("Godot.TranslationServer.GetLocale", StringComparer.Ordinal));

        var summary = new ModWorkerDiscoverySummary(
            "mod-worker-discovery/v1",
            activeProfile.TargetGameVersion,
            "STS2-RitsuLib",
            ["STS2-RitsuLib"],
            [],
            [],
            [],
            [],
            [],
            "digest-placeholder",
            ritsuPrediction);
        var roundTripJson = JsonSerializer.Serialize(summary, ModWorkerJson.Options);
        var roundTrip = JsonSerializer.Deserialize<ModWorkerDiscoverySummary>(roundTripJson, ModWorkerJson.Options);
        check("ModWorkerDiscoverySummary JSON round-trip preserves advisory godotApiDependencies without errors",
            roundTrip is not null
            && roundTrip.Errors.Count == 0
            && roundTrip.GodotApiDependencies is { AdvisoryOnly: true }
            && roundTrip.GodotApiDependencies.PotentialUnadaptedApis.Count > 0
            && roundTrip.GodotApiDependencies.PotentialUnadaptedApis.SequenceEqual(ritsuPrediction.PotentialUnadaptedApis));
    }

    private static MemoryStream BuildSyntheticGodotModAssemblyStream()
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(
            0,
            metadata.GetOrAddString("SyntheticGodotMod.dll"),
            metadata.GetOrAddGuid(Guid.NewGuid()),
            default,
            default);
        metadata.AddAssembly(
            metadata.GetOrAddString("SyntheticGodotMod"),
            new Version(1, 0, 0, 0),
            default,
            default,
            0,
            AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(
            default,
            default,
            metadata.GetOrAddString("<Module>"),
            default,
            MetadataTokens.FieldDefinitionHandle(1),
            MetadataTokens.MethodDefinitionHandle(1));

        var godotSharpRef = metadata.AddAssemblyReference(
            metadata.GetOrAddString("GodotSharp"),
            new Version(4, 5, 0, 0),
            default,
            default,
            default,
            default);

        var sigBlob = new BlobBuilder();
        new BlobEncoder(sigBlob).MethodSignature().Parameters(0, rt => rt.Void(), _ => { });
        var voidSig = metadata.GetOrAddBlob(sigBlob);

        void AddMember(string ns, string typeName, string memberName)
        {
            var typeRef = metadata.AddTypeReference(godotSharpRef, metadata.GetOrAddString(ns), metadata.GetOrAddString(typeName));
            metadata.AddMemberReference(typeRef, metadata.GetOrAddString(memberName), voidSig);
        }

        // Adapted types/members
        AddMember("Godot", "FileAccess", "Open");
        AddMember("Godot", "DirAccess", "Open");
        AddMember("Godot", "ResourceLoader", "Load");
        AddMember("Godot", "OS", "GetUserDataDir");
        AddMember("Godot", "StringName", ".ctor");
        AddMember("Godot", "Node", "AddChild");

        // Unadapted members (both adapted type and unadapted types)
        AddMember("Godot", "Node", "GetTree");
        AddMember("Godot", "DisplayServer", "GetName");
        AddMember("Godot", "AudioServer", "GetMixRate");

        // Generic TypeSpecification member reference: Godot.Collections.Array<string>.Add
        var arrayTypeRef = metadata.AddTypeReference(
            godotSharpRef,
            metadata.GetOrAddString("Godot.Collections"),
            metadata.GetOrAddString("Array`1"));
        var arraySpecBlob = new BlobBuilder();
        new BlobEncoder(arraySpecBlob)
            .TypeSpecificationSignature()
            .GenericInstantiation(arrayTypeRef, 1, isValueType: false)
            .AddArgument()
            .String();
        var arraySpecHandle = metadata.AddTypeSpecification(metadata.GetOrAddBlob(arraySpecBlob));
        metadata.AddMemberReference(arraySpecHandle, metadata.GetOrAddString("Add"), voidSig);

        var rootBuilder = new MetadataRootBuilder(metadata);
        var peBuilder = new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), rootBuilder, new BlobBuilder());
        var peBlob = new BlobBuilder();
        peBuilder.Serialize(peBlob);
        return new MemoryStream(peBlob.ToArray());
    }
}
