using SimulatorLab.Core.Checks;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
var errors = BaseLibStage5Checks.Run(root);
if (errors.Count > 0)
{
    foreach (var error in errors) Console.Error.WriteLine($"FAIL {error}");
    return 1;
}

var evidence = BaseLibStage5Checks.BuildRetainedEvidence(root);
var outputPath = Path.Combine(root, ".build", "evidence", "phase5a", "baselib-stage5-evidence.json");
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
File.WriteAllText(outputPath, evidence.ToJson());
Console.WriteLine($"PASS {evidence.Schema} status={evidence.Status} digest={evidence.EvidenceDigest}");
return 0;
