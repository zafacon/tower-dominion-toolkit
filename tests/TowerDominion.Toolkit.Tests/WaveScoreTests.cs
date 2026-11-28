using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class WaveScoreTests
{
    [Fact]
    public void IncludesSummonsAndEstimatesOnlyMissingPopulation()
    {
        var ledger = new WaveScoreDiagnostics();
        ledger.Allocate(new Dictionary<string, int> { ["F02"] = 2, ["F11"] = 1 });
        ledger.Observe("F11", 100);
        Assert.Null(ledger.ExpectedDurability());
        ledger.Observe("F02", 10);
        Assert.Equal(120, ledger.ExpectedDurability());
        ledger.Observe("F02", 10);
        ledger.Observe("F02", 12);
        ledger.Observe("F13A", 5);
        Assert.Equal(137, ledger.ExpectedDurability());
    }

    [Fact]
    public void ScoreNeverRoundsIntoNextWave()
    {
        Assert.Equal("64.94", WaveScore.Defeat(64, 25069279, 26551802).Display);
        Assert.Equal("64.99", WaveScore.Defeat(64, 101, 100).Display);
        Assert.Equal("65.00", WaveScore.Victory(64).Display);
        Assert.Equal("64.00", WaveScore.Unavailable(64).Display);
        Assert.Null(WaveScore.Unavailable(64).Percent);
        Assert.Equal("unavailable", WaveScore.Unavailable(64).Evidence);
        Assert.Equal(0, WaveScore.Defeat(64, 0, null).Percent);
        Assert.Equal("64.00", WaveScore.Defeat(64, 1, null).Display);
        Assert.Equal("64.00", WaveScore.Defeat(64, 0, null).Display);
        Assert.Equal("64.00", WaveScore.Defeat(64, 0, 100).Display);
    }
}
