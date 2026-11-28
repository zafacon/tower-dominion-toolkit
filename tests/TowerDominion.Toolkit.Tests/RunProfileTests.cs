using System.IO.Compression;
using System.Text;
using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class RunProfileTests
{
    [Theory]
    [InlineData(40, 40, 35, false, false)]
    [InlineData(40, 40, 35, true, true)]
    [InlineData(0, 40, 35, false, false)]
    [InlineData(34, 34, 35, false, true)]
    [InlineData(35, 35, 35, false, false)]
    [InlineData(35, 35, 35, true, true)]
    [InlineData(25, 25, 25, true, true)]
    [InlineData(24, 24, 25, false, true)]
    [InlineData(0, 0, 0, false, false)]
    public void RestoredModeMustMatchNativeRoundAndConfiguredRegularLength(int runtime, int saved, int regular, bool endless, bool expected) =>
        Assert.Equal(expected, RunProfile.RestoredModeMatches(runtime, saved, regular, endless));

    [Fact]
    public void SettingsPresentationUsesReadableDifferencesWithoutChangingRawEvidence()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        var standard = System.Text.Json.JsonSerializer.Serialize(new SmackabichmobSettings());
        var custom = System.Text.Json.JsonSerializer.Serialize(new SmackabichmobSettings { StartingHp = 300000 });
        p.Observe(50, "Smackabichmob settings", standard, "boss plan applied");
        p.Observe(51, "Smackabichmob settings", custom, "boss plan applied");
        Assert.Contains("B1 standard settings", p.FormatSection(2));
        Assert.Contains("Starting HP: 300000", p.FormatSection(2));
        Assert.DoesNotContain("{", p.FormatSection(2));
        Assert.Equal(custom, p.Entries[^1].Value);
    }

    [Theory]
    [InlineData(true, 35, 35)]
    [InlineData(false, 54, 55)]
    public void ResultWaveUsesNativeOutcomeConvention(bool win, int native, int expected) =>
        Assert.Equal(expected, RunProfileArchive.ResultWave(win, native));

    [Fact]
    public void RecordsChangesIncludingRemovalAndDeduplicatesSamples()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        Assert.True(p.Observe(1, "Bans foes", "F01", "configured"));
        Assert.False(p.Observe(2, "Bans foes", "F01", "configured"));
        Assert.True(p.Observe(3, "Bans foes", "", "configured"));
        Assert.True(p.Observe(4, "Bans foes", "F01", "configured"));
        Assert.Collection(p.Entries, e => Assert.Equal(1, e.Wave), e => Assert.Equal(3, e.Wave), e => Assert.Equal(4, e.Wave));
        Assert.Contains("W3 [configured] Bans foes: none", p.Format());
    }

    [Fact]
    public void EvidenceTypesRemainSeparate()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(1, "Ruleset", "B1", "configured");
        p.Observe(50, "Ruleset", "B1", "boss plan applied");
        Assert.Equal(2, p.Entries.Count);
    }

    [Fact]
    public void BalanceIdentityIgnoresCosmeticsButNotHp()
    {
        Assert.Equal("B1", RunProfile.BalanceId(new()));
        Assert.Equal("B1", RunProfile.BalanceId(new() { TintRed = .7 }));
        Assert.Equal("B1 (custom balance)", RunProfile.BalanceId(new() { StartingHp = 300000 }));
    }

    [Fact]
    public void RestoresExactCheckpointAndRejectsDifferentCheckpoint()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            string native = Path.Combine(dir, "Progress.gd");
            File.WriteAllBytes(native, Save("seed", 3, "old"));
            var profile = new RunProfile(native + ".tdtoolkit-profile.json", "seed", "v1", false);
            profile.Observe(1, "Bans foes", "F01", "configured");
            Assert.True(profile.Save(native));
            File.WriteAllBytes(native, Save("seed", 3, "new"));
            var restored = RunProfile.Load(native, "seed", "v2");
            Assert.False(restored.Partial);
            Assert.Equal(profile.AttemptId, restored.AttemptId);
            Assert.Equal(profile.ObservedSince, restored.ObservedSince);
            Assert.Equal("v1", restored.ToolkitVersion);
            Assert.Contains(restored.Entries, e => e.Value == "F01");
            Assert.Contains(restored.Entries, e => e.Value == "v2");
            File.WriteAllBytes(native, Save("seed", 4, "new"));
            Assert.True(RunProfile.Load(native, "seed", "v2").Partial);
            File.WriteAllBytes(native, Save("other", 3, "new"));
            Assert.False(profile.Save(native));
            Assert.True(RunProfile.Load(native, "other", "v2").Partial);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InterventionsRepeatAcrossWavesAndResolveNamesOnlyForDisplay()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(1, "Bans foes", "F01", "configured");
        Assert.True(p.ObserveIntervention(2, "Bans foes", "F01"));
        Assert.False(p.ObserveIntervention(2, "Bans foes", "F01"));
        Assert.True(p.ObserveIntervention(3, "Bans foes", "F01"));
        p.ObserveIntervention(3, "Pins foes", "F02 -> replaced F01");
        string output = p.Format((domain, id) => domain + "/" + id);
        Assert.Contains("W2 [intervention] Bans foes: foes/F01", output);
        Assert.Contains("W3 [intervention] Bans foes: foes/F01", output);
        Assert.Contains("foes/F02 -> replaced foes/F01", output);
        Assert.Equal("F01", p.Entries[1].Value);
    }

    [Fact]
    public void StartingTileDisplayConsolidatesWithoutDiscardingEvidence()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(0, "Starting tiles", "", "applied overrides");
        p.Observe(1, "Bans foes", "F01", "configured");
        p.Observe(0, "Starting tiles", "N:S", "applied overrides");
        p.Observe(0, "Starting tiles", "N:S, E:S", "applied overrides");
        string output = p.Format();
        Assert.Contains("Starting tiles: N:S, E:S", output);
        Assert.DoesNotContain("Starting tiles: none", output);
        Assert.DoesNotContain("Starting tiles: N:S\n", output);
        Assert.Equal(4, p.Entries.Count);
    }

    [Fact]
    public void StartingTileInterventionsAreSeparateFromRequestedAndRegisteredShapes()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(0, "Starting tiles", "N:S", "configured");
        p.ObserveIntervention(0, "Starting tiles", "N:S (shape pool constrained)");
        p.Observe(0, "Starting tiles", "N:S, E:S", "configured");
        p.Observe(0, "Starting tiles", "N:S (requested shape registered)", "applied overrides");
        Assert.Contains("N:S (shape pool constrained)", p.FormatSection(2));
        Assert.DoesNotContain("shape pool constrained", p.FormatSection(1));
        Assert.Contains("N:S, E:S", p.Format());
        Assert.Contains("requested shape registered", p.Format());
    }

    [Fact]
    public void IdentityAndRulesUseReadableNamesAndIgnoreEmptyCommander()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(1, "Commander", "", "native identity");
        p.Observe(2, "Commander", "F2H06", "native identity");
        p.Observe(2, "Frontiers", "FM01", "native checkpoint");
        p.Observe(1, "Gameplay rules", "rule", "configured");
        string output = p.Format((domain, id) => domain + "/" + id);
        Assert.DoesNotContain("Commander: none", output);
        Assert.Contains("commander/F2H06", output);
        Assert.Contains("frontiers/FM01", output);
        Assert.Contains("rules/rule", output);
    }

    [Fact]
    public void HeaderIdentityAndStartingTileOrderPreserveRawHistory()
    {
        var p = new RunProfile("unused", "seed", "v1", false);
        p.Observe(0, "Starting tiles", "N:S", "configured");
        p.ObserveIntervention(0, "Starting tiles", "N:S (shape pool constrained)");
        p.Observe(0, "Starting tiles", "N:S, E:S", "configured");
        p.Observe(0, "Starting tiles", "N:S, E:S", "applied overrides");
        p.Observe(2, "Commander", "F1H05", "native identity");
        p.Observe(2, "Difficulty", "5", "native identity");
        string output = p.Format();
        Assert.Contains("Commander: F1H05", output);
        Assert.DoesNotContain("W2 [native identity]", output);
        Assert.True(output.IndexOf("[configured] Starting tiles", StringComparison.Ordinal) <
            output.IndexOf("[intervention] Starting tiles", StringComparison.Ordinal));
        Assert.Contains("Difficulty: 5", p.FormatSection(0));
        Assert.Equal(6, p.Entries.Count);
    }

    private static byte[] Save(string seed, int round, string timestamp)
    {
        string json = $$"""{"EncodedSeed":"{{seed}}","HeroType":"F1H05","DifficultyLevel":4,"RoundIndex":{{round}},"LastUpdated":"{{timestamp}}","Zones":[]}""";
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionMode.Compress, true)) gzip.Write(Encoding.UTF8.GetBytes(json));
        return Encoding.UTF8.GetBytes(Convert.ToBase64String(stream.ToArray()));
    }
}
