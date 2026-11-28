using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class PublicRuleCatalogTests
{
    [Fact]
    public void ExperimentalBoundedEndlessIsUnavailable()
    {
        Assert.DoesNotContain(GameplayRules.Catalog, rule => rule.Id == "bounded-endless");
        Assert.Throws<ArgumentException>(() => GameplayRules.Validate(["bounded-endless"]));
        Assert.Contains(GameplayRules.Catalog, rule => rule.Id == "smackabichmob");
    }
}
