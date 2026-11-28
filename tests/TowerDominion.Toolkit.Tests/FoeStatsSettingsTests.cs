using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class FoeStatsSettingsTests
{
    [Fact]
    public void DefaultsOffAndPersistsBothValues()
    {
        var directory = Path.Combine(Path.GetTempPath(), "td-foe-stats-" + Guid.NewGuid());
        try
        {
            var path = Path.Combine(directory, "qol-foe-stats.json");
            var settings = new FoeStatsSettings(path);
            Assert.False(settings.Enabled);
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, "true");
            settings = new FoeStatsSettings(path);
            Assert.True(settings.Enabled);
            Assert.False(settings.Collapsed);
            settings.SetCollapsed(true);
            Assert.True(new FoeStatsSettings(path).Collapsed);
            settings.SetEnabled(true);
            Assert.True(new FoeStatsSettings(path).Enabled);
            settings.SetEnabled(false);
            Assert.False(new FoeStatsSettings(path).Enabled);
            Assert.True(new FoeStatsSettings(path).Collapsed);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
}
