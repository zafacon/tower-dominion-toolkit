using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class WaveScoreDiagnosticsTests
{
    [Fact]
    public void ExpandsObservedMucosLineages()
    {
        var ledger = new WaveScoreDiagnostics();
        ledger.Allocate(new Dictionary<string, int> { ["FE04"] = 2, ["F12"] = 1, ["F22"] = 1, ["F01"] = 9 });
        Assert.Equal(544, ledger.Expected.Values.Sum());
        Assert.Equal(2, ledger.Expected["FE04"]);
        Assert.Equal(13, ledger.Expected["F12"]);
        Assert.Equal(40, ledger.Expected["F22"]);
        Assert.Equal(120, ledger.Expected["F05"]);
        Assert.Equal(369, ledger.Expected["F01"]);
        Assert.Null(ledger.Projected());
    }

    [Fact]
    public void ProjectsUnspawnedPopulationFromActualTypeSample()
    {
        var ledger = new WaveScoreDiagnostics();
        ledger.Allocate(new Dictionary<string, int> { ["F01"] = 10 });
        ledger.Observe("F01", 80);
        Assert.Equal(800, ledger.Projected());
        Assert.Equal(80, ledger.Realized);
        Assert.False(ledger.PopulationMatches);
        for (int i = 1; i < 10; i++) ledger.Observe("F01", 80);
        Assert.True(ledger.PopulationMatches);
        Assert.Equal(800, ledger.Realized);
    }

    [Fact]
    public void EmptyAllocationEntriesDoNotPreventProjection()
    {
        var ledger = new WaveScoreDiagnostics();
        ledger.Allocate(new Dictionary<string, int> { ["FW04"] = 0, ["F01"] = 2 });
        ledger.Observe("F01", 80);
        Assert.Equal(160, ledger.Projected());
        Assert.Equal(160, ledger.ExpectedDurability());
        Assert.False(ledger.Expected.ContainsKey("FW04"));
    }

    [Fact]
    public void UnknownAndDynamicPopulationAreExplicit()
    {
        var ledger = new WaveScoreDiagnostics();
        ledger.Allocate(new Dictionary<string, int> { ["F13"] = 1 });
        ledger.Observe("F13", 100);
        ledger.Observe("F13A", 10);
        Assert.True(ledger.DynamicPopulation);
        Assert.False(ledger.PopulationMatches);
        ledger.Reset();
        Assert.Null(ledger.Projected());
    }
}
