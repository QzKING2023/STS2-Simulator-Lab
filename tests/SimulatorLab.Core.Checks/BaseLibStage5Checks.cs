using System.Text.Json;
using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

public static class BaseLibStage5Checks
{
    public static BaseLibStage5EvidenceV1 BuildRetainedEvidence(string root)
    {
        var profilePath = Path.Combine(root, "docs", "reports", "phase0-canonical-input-profile-01131-current.json");
        var workerPath = Path.Combine(root, ".build", "runs", "mod-worker-20261117-022135-391-f719390cba85413296c4637f01e9dd36", "run-manifest.json");
        var nativeManifestPath = Path.Combine(root, ".build", "runs", "phase4-current-baselib-primary-r4", "run-manifest.json");
        var processPath = Path.Combine(root, ".build", "runs", "phase4-current-baselib-primary-r4", "process.json");
        var stderrPath = Path.Combine(root, ".build", "runs", "phase4-current-baselib-primary-r4", "stderr.log");
        var configPath = Path.Combine(root, ".build", "phase4-current-baselib-config.json");
        var profile = CanonicalInputProfileV1.FromJson(File.ReadAllText(profilePath));
        using var worker = JsonDocument.Parse(File.ReadAllText(workerPath));
        using var nativeManifest = JsonDocument.Parse(File.ReadAllText(nativeManifestPath));
        using var process = JsonDocument.Parse(File.ReadAllText(processPath));
        using var config = JsonDocument.Parse(File.ReadAllText(configPath));
        var stderr = File.ReadAllText(stderrPath);
        var workerRoot = worker.RootElement;
        var discovery = workerRoot.GetProperty("discovery");
        var assemblies = discovery.GetProperty("assemblies").EnumerateArray().Select(x =>
            new BaseLibAssemblyEvidenceV1(
                x.GetProperty("modId").GetString()!,
                x.GetProperty("relativePath").GetString()!,
                x.GetProperty("assemblyName").GetString()!,
                x.GetProperty("assemblyVersion").GetString()!,
                discovery.GetProperty("files").EnumerateArray().Single(f => f.GetProperty("relativePath").GetString() == x.GetProperty("relativePath").GetString()).GetProperty("sha256").GetString()!)).ToArray();
        var registrationIdentity = config.RootElement.GetProperty("registrationIdentity").GetString()!;
        var nativeProcess = process.RootElement;
        var evidence = new BaseLibStage5EvidenceV1
        {
            ProfileId = profile.ProfileId,
            ProfileDigest = profile.ProfileDigest,
            TargetGameVersion = profile.TargetGameVersion,
            GameCommit = profile.GameCommit,
            MainAssemblyHash = profile.MainAssemblyHash,
            SnapshotId = profile.SnapshotId,
            SnapshotContentSha256 = profile.SnapshotContentSha256,
            SnapshotManifestSha256 = profile.SnapshotManifestSha256,
            InputDigest = nativeManifest.RootElement.GetProperty("inputDigest").GetString()!,
            BuildId = nativeProcess.GetProperty("buildId").GetString()!,
            RegistrationIdentity = registrationIdentity,
            DependencyClosure = ["BaseLib", "BaseLibCompatibilityHelper"],
            ObservedLoadOrder = workerRoot.GetProperty("dependencyClosure").EnumerateArray().Select(x => x.GetString()!).ToArray(),
            Registration = new BaseLibRegistrationEvidenceV1(
                ManifestRegistrationObserved: true,
                NativeRegistrationObserved: stderr.Contains("associated with mod BaseLib after AssemblyInfo", StringComparison.Ordinal) &&
                    stderr.Contains("associated with mod BaseLibCompatibilityHelper after AssemblyInfo", StringComparison.Ordinal),
                DependencyDeclared: true,
                HelperManifestObserved: true,
                AssemblyCandidatesSelected: discovery.GetProperty("assemblyCandidates").GetArrayLength() == 2,
                RegistrationIdentity: registrationIdentity,
                Assemblies: assemblies),
            Lifecycle = new BaseLibLifecycleEvidenceV1(
                BaseLibLifecycleStatus.Pass,
                BaseLibLifecycleStatus.Partial,
                BaseLibLifecycleStatus.RuntimeFailure,
                BaseLibLifecycleStatus.Unobserved,
                BaseLibLifecycleStatus.Pass),
            InitializationEntered = stderr.Contains("BaseLib.BaseLibMain.Initialize", StringComparison.Ordinal),
            InitializationCompleted = false,
            MinimalActionObserved = false,
            CleanupObserved = false,
            FailureObserved = nativeProcess.GetProperty("stop").GetString() == "ProcessCrashed",
            FalseTerminalEmitted = false,
            RawExitCode = nativeProcess.GetProperty("rawExit").GetInt32(),
            NativeStop = nativeProcess.GetProperty("stop").GetString()!,
            StableErrorCode = nativeManifest.RootElement.GetProperty("errorCode").GetString()!,
            FailureReason = "Godot StringName native interop access violation during BaseLib.BaseLibMain.Initialize; result.json was absent.",
            WorkerEvidencePath = Path.GetRelativePath(root, workerPath),
            NativeRunEvidencePath = Path.GetRelativePath(root, nativeManifestPath),
            ProcessEvidencePath = Path.GetRelativePath(root, processPath),
            FailureEvidencePath = Path.GetRelativePath(root, stderrPath),
            Reproduction = "tools/native-run/run-native-slice.ps1 -BuildManifest .build/native-build/phase4-current-probe-r4/build-manifest.json -OutputDirectory .build/runs/<new-run> -RunKind primary -Scenario foundation-fixture -Seed PHASE4-CURRENT-BASELIB",
            FollowUpScope = "Reproduce the Godot native initialization crash, then observe one BaseLib minimum action and complete cleanup in a fresh process.",
            Status = BaseLibStage5Status.RuntimeFailure,
        };
        return evidence.WithComputedDigest();
    }

    public static IReadOnlyList<string> Run(string root)
    {
        var profile = CanonicalInputProfileV1.FromJson(File.ReadAllText(Path.Combine(root, "docs", "reports", "phase0-canonical-input-profile-01131-current.json")));
        var evidence = BuildRetainedEvidence(root);
        var errors = evidence.Validate(profile).ToList();
        if (evidence.Lifecycle.Registration != BaseLibLifecycleStatus.Pass) errors.Add("registration lifecycle is not PASS");
        if (!evidence.InitializationEntered || evidence.InitializationCompleted) errors.Add("initialization boundary is not retained");
        if (evidence.MinimalActionObserved || evidence.CleanupObserved) errors.Add("unobserved action or cleanup was promoted");
        if (evidence.Status != BaseLibStage5Status.RuntimeFailure || evidence.StableErrorCode != "RUN-E-PROCESS") errors.Add("runtime failure classification is unstable");
        return errors;
    }
}
