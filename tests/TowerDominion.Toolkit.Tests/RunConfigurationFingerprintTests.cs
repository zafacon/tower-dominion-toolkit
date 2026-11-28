using System.Text.Json;
using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class RunConfigurationFingerprintTests
{
    private static RunProfile Profile(string seed = "A", string version = "v1", bool partial = false, string rules = "smackabichmob, bryta")
    {
        var p = new RunProfile("unused", seed, version, partial);
        foreach (var (category, value, evidence) in new (string, string, string)[]
        {
            ("Commander", "F1H05", "native identity"),
            ("Difficulty", "4", "native identity"),
            ("Regular wave count", "35", "native identity"),
            ("Frontiers", "", "native checkpoint"),
            ("Starting tiles", "N:S, E:X", "configured"),
            ("Gameplay rules", rules, "configured"),
            ("Challenges", "", "active snapshot"),
            ("Bans foes", "", "configured"),
            ("Bans waves", "", "configured"),
            ("Bans blueprints", "", "configured"),
            ("Bans doctrines", "", "configured"),
            ("Pins foes", "", "configured"),
            ("Pins waves", "", "configured"),
            ("Blueprint Bag", "on", "configured"),
            ("Corrective RNG", "active", "runtime"),
            ("Smackabichmob settings", JsonSerializer.Serialize(new SmackabichmobSettings()), "configured")
        }) p.Observe(1, category, value, evidence);
        return p;
    }

    [Fact]
    public void StableAcrossSeedsAttemptsVersionsOrderingAndObservationalChanges()
    {
        var a = Profile();
        var b = Profile("B", "v2", rules: "BRYTA, smackabichmob");
        b.Observe(1, "Starting tiles", "e:x, n:s", "configured");
        b.Observe(2, "Foe Stats", "off", "configured");
        b.Observe(36, "Endless", "yes", "runtime");
        b.Observe(36, "Ruleset", "B1", "configured");
        b.ObserveIntervention(2, "Pins foes", "F01");
        Assert.False(a.Fingerprint().Incomplete);
        Assert.Equal(a.Fingerprint(), b.Fingerprint());
        Assert.NotEqual(a.AttemptId, b.AttemptId);
    }

    [Fact]
    public void CurrentChangesButInitialRemainsStable()
    {
        var p = Profile();
        var initial = p.Fingerprint(true);
        p.Observe(5, "Pins foes", "F01", "configured");
        Assert.NotEqual(initial.Id, p.Fingerprint().Id);
        Assert.Equal(initial, p.Fingerprint(true));
        p.Observe(6, "Pins foes", "", "configured");
        Assert.Equal(initial, p.Fingerprint());
    }

    [Fact]
    public void HistoryRetainsReversalsAndSameWaveChanges()
    {
        var p = Profile();
        var original = p.Fingerprint();
        Assert.Single(p.FingerprintLines());
        Assert.Single(p.ConfigurationHistory());
        p.Observe(10, "Bans foes", "F01", "configured");
        var changed = p.Fingerprint();
        Assert.Equal(2, p.FingerprintLines().Count());
        p.Observe(10, "Foe Stats", "off", "configured");
        p.Observe(10, "Bans foes", "", "configured");
        Assert.Equal(new[] { original, changed, original }, p.ConfigurationHistory().Select(x => x.Fingerprint));
        Assert.Collection(p.ConfigurationHistory(), x => Assert.Equal(1, x.Wave), x => Assert.Equal(10, x.Wave), x => Assert.Equal(10, x.Wave));
        Assert.Single(p.FingerprintLines());
        Assert.Contains("Configuration history:", p.Format());
    }

    [Fact]
    public void CheckpointConfirmationDoesNotCreateAChange()
    {
        var p = Profile();
        p.Observe(1, "Frontiers", "EX01", "native runtime");
        p.Observe(2, "Frontiers", "EX01", "native checkpoint");
        Assert.Equal(p.Fingerprint(true), p.Fingerprint());
        Assert.Single(p.ConfigurationHistory());
    }

    [Fact]
    public void BalanceChangesMatterButCosmeticsDoNot()
    {
        var p = Profile();
        var original = p.Fingerprint();
        p.Observe(3, "Smackabichmob settings", JsonSerializer.Serialize(new SmackabichmobSettings { TintRed = .7 }), "configured");
        Assert.Equal(original, p.Fingerprint());
        p.Observe(4, "Smackabichmob settings", JsonSerializer.Serialize(new SmackabichmobSettings { StartingHp = 300000 }), "configured");
        Assert.NotEqual(original.Id, p.Fingerprint().Id);
    }

    [Fact]
    public void MissingAndPartialEvidenceIsExplicit()
    {
        Assert.True(new RunProfile("unused", "seed", "v1", false).Fingerprint().Incomplete);
        Assert.True(Profile(partial: true).Fingerprint().Incomplete);
        Assert.True(Profile(rules: "bounded-endless").Fingerprint().Incomplete);
    }
}
