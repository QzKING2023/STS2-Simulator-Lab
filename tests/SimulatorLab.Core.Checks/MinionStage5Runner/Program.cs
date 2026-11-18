using SimulatorLab.Core.Mods;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../.."));
var path = Path.Combine(root, ".build", "evidence", "phase5c", "minionlib-foundation.json");
var evidence = MinionStage5Evidence.FromJson(File.ReadAllText(path));
var evaluated = MinionStage5Evaluator.Evaluate(evidence);
if (evaluated.ValidationErrors.Count > 0)
{
    foreach (var error in evaluated.ValidationErrors) Console.Error.WriteLine(error);
    return 1;
}
File.WriteAllText(path, evaluated.Evidence.ToJson());
Console.WriteLine($"PASS {evaluated.Evidence.Schema} status={evaluated.Evidence.Status} unsupported={evaluated.Evidence.FailureDenominator.Unsupported} unrun={evaluated.Evidence.FailureDenominator.Unrun} digest={evaluated.Evidence.EvidenceDigest}");
return 0;
