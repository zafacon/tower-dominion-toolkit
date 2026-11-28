using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class RunProfileArchiveTests
{
    [Fact]
    public void VictoryAndEndlessDefeatShareAttemptAndRetryDoesNot()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var archive = new RunProfileArchive(dir);
            var p = new RunProfile("unused", "seed", "v1", false);
            var first = archive.Record(p, "victory", 35, false, "victory");
            var duplicate = archive.Record(p, "victory", 35, true, "victory");
            Assert.Equal(first.Results, duplicate.Results);
            p.Observe(36, "Endless", "yes", "runtime");
            var resumed = new RunProfile("unused", p.Seed, p.ToolkitVersion, p.Partial, p.AttemptId, p.ObservedSince);
            foreach (var e in p.Entries) resumed.Observe(e.Wave, e.Category, e.Value, e.Evidence);
            var final = archive.Record(resumed, "defeat", 55, true, "endless defeat", WaveScore.Defeat(55, 85, 100));
            Assert.Equal(2, final.Results.Length);
            Assert.Equal(first.Results[0], final.Results[0]);
            Assert.Equal("endless defeat", archive.Read(p.AttemptId)!.DisplayText);
            Assert.Equal("55.85", archive.Read(p.AttemptId)!.Results[1].Score!.Display);
            Assert.Equal("S1", archive.Read(p.AttemptId)!.Results[1].Score!.ScoringVersion);
            Assert.Equal("estimated", archive.Read(p.AttemptId)!.Results[1].Score!.Evidence);
            Assert.Null(archive.Read(p.AttemptId)!.Results[0].Score);
            var retry = new RunProfile("unused", "seed", "v1", false);
            archive.Record(retry, "defeat", 3, false, "retry");
            Assert.NotEqual(p.AttemptId, retry.AttemptId);
            Assert.Equal(2, archive.List().Count);
            Assert.Equal(2, Directory.GetFiles(dir, "*.json").Length);
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
            File.WriteAllText(Path.Combine(dir, Guid.NewGuid().ToString("N") + ".json"), "{}");
            File.WriteAllText(Path.Combine(dir, Guid.NewGuid().ToString("N") + ".json"), "{");
            Assert.Equal(2, archive.List().Count);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
