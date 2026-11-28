using TowerDominion.Toolkit.Modules;
namespace TowerDominion.Toolkit.Tests;


public sealed class FoeStatsMathTests
{
    [Theory]
    [InlineData("F01", "F01")]
    [InlineData("FE04", "FE04")]
    [InlineData("F17", "medacris")]
    [InlineData("FE01", "FE01")]
    [InlineData("FW02", "FW02")]
    [InlineData("smackabichmob", "smackabichmob")]
    public void GroupsOnlyKnownFamilies(string id, string family) => Assert.Equal(family, FoeStatsMath.Family(id));
    [Theory]
    [InlineData("F12", "FE04", true)]
    [InlineData("F22", "F12", true)]
    [InlineData("F05", "F22", true)]
    [InlineData("F01", "F05", true)]
    [InlineData("FE04", null, false)]
    [InlineData("F01", null, false)]
    [InlineData("F01", "F06", false)]
    [InlineData("F05", "F05", false)]
    [InlineData("F06", "FE04", false)]
    public void IdentifiesMucosSplitFromSpawnParent(string child, string? parent, bool split) =>
        Assert.Equal(split, FoeStatsMath.IsMucosSplit(child, parent));

    [Theory]
    [InlineData(true, true, 8, 0, true)]
    [InlineData(false, true, 8, 7, false)]
    [InlineData(false, true, 8, 8, true)]
    [InlineData(false, true, 0, 0, true)]
    [InlineData(false, false, 0, 0, false)]
    public void AllocationBoundsUnclassifiedMucosSpawns(bool split, bool known, int allocated, int seen, bool expected) =>
        Assert.Equal(expected, FoeStatsMath.IsMucosDescendant(split, known, allocated, seen));

    [Theory]
    [InlineData("F01", false, null, "F01")]
    [InlineData("F12", true, "FE04", "FE04")]
    [InlineData("F01", true, "FE04", "FE04")]
    [InlineData("F01", true, "F05", "F05")]
    [InlineData("F01", true, null, "mucos-unattributed")]
    public void PreservesOriginalLineage(string id, bool descendant, string? root, string expected) =>
        Assert.Equal(expected, FoeStatsMath.MucosRoot(id, descendant, root));

    [Fact]
    public void DepletionIsBounded()
    {
        Assert.Equal(75, FoeStatsMath.DepletedPercent(100, 25));
        Assert.Equal(0, FoeStatsMath.DepletedPercent(0, 0));
        Assert.Equal(0, FoeStatsMath.DepletedPercent(100, 150));
        Assert.Equal(100, FoeStatsMath.DepletedPercent(100, 0));
    }
    [Fact]
    public void TierOrderAndEffectiveDamage()
    {
        Assert.Equal(1, FoeStatsMath.MucosTier("F01"));
        Assert.Equal(2, FoeStatsMath.MucosTier("F05"));
        Assert.Equal(3, FoeStatsMath.MucosTier("F22"));
        Assert.Equal(4, FoeStatsMath.MucosTier("F12"));
        Assert.Equal(5, FoeStatsMath.MucosTier("FE04"));
        Assert.Equal(0, FoeStatsMath.ActualDamage(2000000000, 2000000000));
        Assert.Equal(128, FoeStatsMath.ActualDamage(2000000000, 1999999872));
        Assert.Equal(50, FoeStatsMath.ActualDamage(50, -100));
        Assert.Equal(0, FoeStatsMath.ActualDamage(50, 100));
    }
}
