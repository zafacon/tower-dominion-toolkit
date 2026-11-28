using System.Text.Json;

namespace TowerDominion.Toolkit.Modules;

public sealed class FoeStatsSettings
{
    private readonly string path;
    private sealed record State(bool Enabled, bool Collapsed);
    public bool Enabled { get; private set; }
    public bool Collapsed { get; private set; }
    public FoeStatsSettings(string path)
    {
        this.path = path;
        if (!File.Exists(path)) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (doc.RootElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            Enabled = doc.RootElement.GetBoolean();
        else
        {
            var state = doc.RootElement.Deserialize<State>() ?? throw new InvalidDataException("Empty foe stats settings.");
            Enabled = state.Enabled; Collapsed = state.Collapsed;
        }
    }
    public void SetEnabled(bool enabled) => Save(enabled, Collapsed);
    public void SetCollapsed(bool collapsed) => Save(Enabled, collapsed);
    private void Save(bool enabled, bool collapsed)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new State(enabled, collapsed)));
            File.Move(temporary, path, true);
            Enabled = enabled; Collapsed = collapsed;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
