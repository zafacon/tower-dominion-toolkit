using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class SmackabichmobTests
{
    [Fact]
    public void DefaultsReachTarget()
    {
        var s = new SmackabichmobSettings(); s.Validate();
        Assert.Equal(250000, s.HpAt(50));
        Assert.Equal(80000000, s.HpAt(69), 3);
        Assert.Equal(200000000, s.HpAt(70), 3);
        Assert.Equal(500000000, s.HpAt(71), 3);
        Assert.Equal(1250000000, s.HpAt(72), 3);
        Assert.Equal(3, s.ScaleAt(70));
        Assert.Equal(0, s.RemainingBudget(69, 28225302));
        Assert.Equal(.25, s.TintRed);
        Assert.Equal(.85, s.TintGreen);
        Assert.Equal(.12, s.TintBlue);
        Assert.Equal(.08, s.EmissionIntensity);
        Assert.Equal(.35, s.TintAt(50), 3);
        Assert.Equal(1, s.TintAt(70));
        Assert.Equal(0, s.RemainingBudget(70, 32176858));
        Assert.True(s.RemainingBudget(50, 2341244) > 0);
    }
    [Fact]
    public void CapsAndValidation()
    {
        var s = new SmackabichmobSettings();
        Assert.Equal(s.MaxHp, s.HpAt(10000));
        Assert.Equal(s.MaxSize, s.ScaleAt(10000));
        Assert.Equal(0, s.RemainingBudget(70, 1));
        Assert.Throws<ArgumentException>(() => (s with { GrowthFactor = double.NaN }).Validate());
        Assert.Throws<ArgumentException>(() => (s with { TintRed = -1 }).Validate());
        Assert.Throws<ArgumentException>(() => (s with { TerminalWave = 50 }).Validate());
        Assert.Throws<ArgumentException>(() => (s with { EmissionIntensity = double.NaN }).Validate());
    }
}
