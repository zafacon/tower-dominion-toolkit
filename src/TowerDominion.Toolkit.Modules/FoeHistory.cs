using System.Text.Json;
using TowerDominion.Toolkit.Model;

namespace TowerDominion.Toolkit.Modules;

public sealed record FoeFamilyRecord(string Id, string IconId, int Spawned, double Hp, double Shield, double Damage, int Descendants = 0);
public sealed record FoeWaveRecord(int Wave, bool Partial, FoeFamilyRecord[] Families);

public sealed class FoeHistory
{
    private sealed record Envelope(int Version, NativeSaveAssociation Association, FoeWaveRecord[] Waves);
    private readonly string nativePath;
    private string PathName => nativePath + ".tdtoolkit-foes.json";
    public SortedDictionary<int, FoeWaveRecord> Waves { get; } = new();
    public FoeHistory(string nativePath) => this.nativePath = nativePath;
    public void Begin(bool loaded)
    {
        Waves.Clear();
        if (!loaded) { File.Delete(PathName); return; }
        if (!File.Exists(PathName) || !File.Exists(nativePath)) return;
        var current = NativeSaveAssociation.Read(File.ReadAllBytes(nativePath));
        var saved = JsonSerializer.Deserialize<Envelope>(File.ReadAllText(PathName));
        if (current == null || saved?.Version != 1 || saved.Association.Seed != current.Seed ||
            saved.Association.Hero != current.Hero || saved.Association.Difficulty != current.Difficulty) return;
        foreach (var wave in saved.Waves.Where(w => w.Wave <= current.Round)) Waves[wave.Wave] = wave;
    }
    public void Save()
    {
        if (!File.Exists(nativePath)) return;
        var association = NativeSaveAssociation.Read(File.ReadAllBytes(nativePath));
        if (association == null) return;
        string temporary = PathName + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new Envelope(1, association, Waves.Values.ToArray())));
            File.Move(temporary, PathName, true);
        }
        finally { File.Delete(temporary); }
    }
    public FoeFamilyRecord[] Totals() => Waves.Values.SelectMany(w => w.Families).GroupBy(f => f.Id)
        .Select(g => new FoeFamilyRecord(g.Key, g.OrderByDescending(f => FoeStatsMath.MucosTier(f.IconId)).First().IconId,
            g.Sum(f => f.Spawned), g.Sum(f => f.Hp), g.Sum(f => f.Shield), g.Sum(f => f.Damage), g.Sum(f => f.Descendants))).ToArray();
}
