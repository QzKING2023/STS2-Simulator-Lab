using SimulatorLab.Core.Mods;

namespace SimulatorLab.Core.Checks;

public static class WatcherStage6Checks
{
    public static void Run(Action<string, bool> check)
    {
        check("Watcher stage 6 binds the canonical 0.113.1 game",
            WatcherStage6Constants.TargetGameVersion == "0.113.1" &&
            WatcherStage6Constants.GameCommit == "d09d48e5" &&
            WatcherStage6Constants.MainAssemblyHash == 358281912);

        var script = WatcherStage6Adapter.BuildActionScript(" WATCHER-01131 ",
            [new("select-character", "Watcher"), new("start-run"), new("play-card", "STRIKE"), new("end-turn")]);
        var repeat = WatcherStage6Adapter.BuildActionScript("WATCHER-01131",
            [new("select-character", "Watcher"), new("start-run"), new("play-card", "STRIKE"), new("end-turn")]);
        check("Watcher stage 6 action script normalizes and hashes deterministically",
            script.Seed == repeat.Seed && script.Digest == repeat.Digest && script.Actions.Count == 4);

        var invalid = WatcherStage6Adapter.BuildActionScript("WATCHER-01131", [new("start-run")]);
        check("Watcher stage 6 preserves action order for the public validator seam",
            invalid.Actions.Count == 1 && invalid.Actions[0].Kind == "start-run");
    }
}
