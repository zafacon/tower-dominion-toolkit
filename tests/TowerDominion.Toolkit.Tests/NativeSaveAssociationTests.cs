using System.IO.Compression;
using System.Text;
using TowerDominion.Toolkit.Model;
using TowerDominion.Toolkit.Rng;
using TowerDominion.Toolkit.Modules;

namespace TowerDominion.Toolkit.Tests;

public sealed class NativeSaveAssociationTests
{
    private static readonly string[] Ids = { "a" };
    private static byte[] Save(int round = 7, string seed = "game", string timestamp = "old", int hp = 100, int x = 0)
    {
        string json = $$"""{"EncodedSeed":"{{seed}}","HeroType":"F1H05","DifficultyLevel":4,"RoundIndex":{{round}},"LastUpdated":"{{timestamp}}","HqHp":{{hp}},"Zones":[{"ZoneId":"HQ01","RotationAngle":0,"NormalizedZonePos":{"x":{{x}},"y":0} }]}""";
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.Optimal, true)) gzip.Write(Encoding.UTF8.GetBytes(json));
        return Encoding.UTF8.GetBytes(Convert.ToBase64String(stream.ToArray()));
    }

    [Fact]
    public void TimestampRewriteRetainsAssociation()
    {
        Assert.Equal(NativeSaveAssociation.Read(Save()), NativeSaveAssociation.Read(Save(timestamp: "new")));
        Assert.NotNull(NativeSaveAssociation.Read(Save()));
    }

    [Fact]
    public void QolMatchesMapAndRoundButRngRequiresLogicalState()
    {
        var a = NativeSaveAssociation.Read(Save())!;
        Assert.True(a.SameCheckpoint(NativeSaveAssociation.Read(Save(hp: 99))));
        Assert.NotEqual(a, NativeSaveAssociation.Read(Save(hp: 99)));
        Assert.False(a.SameCheckpoint(NativeSaveAssociation.Read(Save(round: 8))));
        Assert.False(a.SameCheckpoint(NativeSaveAssociation.Read(Save(seed: "different"))));
        Assert.False(a.SameCheckpoint(NativeSaveAssociation.Read(Save(x: 1))));
    }

    [Fact]
    public void RngRestoresAfterTimestampRewrite()
    {
        var manager = new RngManager(42, new Fnv1aKeyDeriver(), new Xoshiro256StarStarFactory());
        var sidecar = CorrectiveRngSidecarCodec.Create("game", 42, Save(), manager.CaptureSnapshot());
        Assert.Equal(CorrectiveRngSidecarValidation.Valid, CorrectiveRngSidecarCodec.Validate(sidecar, "game", 42, Save(timestamp: "new")));
        Assert.Equal(CorrectiveRngSidecarValidation.NativeSaveMismatch, CorrectiveRngSidecarCodec.Validate(sidecar, "game", 42, Save(hp: 99)));
    }

    [Fact]
    public void BagRestoresAfterNativeRewriteButNotDifferentMap()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(dir);
        try
        {
            string native = Path.Combine(dir, "Progress.gd");
            File.WriteAllBytes(native, Save());
            var bag = new BlueprintBagPersistence(Path.Combine(dir, "config.json"), native);
            bag.SetEnabled(true);
            bag.Save(Ids);
            File.WriteAllBytes(native, Save(timestamp: "new", hp: 99));
            Assert.Equal(Ids, bag.Load());
            File.WriteAllBytes(native, Save(x: 1));
            Assert.Empty(bag.Load());
            File.WriteAllBytes(native, Save(round: 8, x: 1));
            Assert.Equal(Ids, bag.Load());
            File.WriteAllBytes(native, Save(round: 6));
            Assert.Empty(bag.Load());
            File.WriteAllBytes(native, Save(round: 8, seed: "other"));
            Assert.Empty(bag.Load());
        }
        finally { Directory.Delete(dir, true); }
    }
}
