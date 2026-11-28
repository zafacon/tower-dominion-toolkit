using System.Security.Cryptography;
using System.Text.Json;
using TowerDominion.Toolkit.Model;

namespace TowerDominion.Toolkit.Modules;

/// <summary>QoL metadata only; never writes native progress or inventory.</summary>
public sealed class BlueprintBagPersistence
{
    private sealed record Snapshot(int Version, string SaveHash, string[] Ids, NativeSaveAssociation? Association = null);
    private readonly string configPath;
    private readonly string nativePath;
    public string SidecarPath => nativePath + ".tdtoolkit-qol.json";
    private long savedLength = -1;
    private DateTime savedWriteTime;
    public bool NativeChanged => File.Exists(nativePath) && (new FileInfo(nativePath).Length != savedLength || File.GetLastWriteTimeUtc(nativePath) != savedWriteTime);
    public bool Enabled { get; private set; }

    public BlueprintBagPersistence(string configPath, string nativePath)
    {
        this.configPath = configPath;
        this.nativePath = nativePath;
        Enabled = File.Exists(configPath) && JsonSerializer.Deserialize<bool>(File.ReadAllText(configPath));
    }

    public void SetEnabled(bool enabled)
    {
        AtomicWrite(configPath, JsonSerializer.Serialize(enabled));
        Enabled = enabled;
    }

    public string[] Load()
    {
        if (!Enabled || !File.Exists(SidecarPath) || !File.Exists(nativePath)) return Array.Empty<string>();
        var snapshot = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(SidecarPath));
        byte[] native = File.ReadAllBytes(nativePath);
        var current = NativeSaveAssociation.Read(native);
        var previous = snapshot?.Association;
        bool advanced = previous != null && current != null &&
            previous.Seed == current.Seed && previous.Hero == current.Hero &&
            previous.Difficulty == current.Difficulty && previous.Round < current.Round;
        if (snapshot == null || snapshot.Version != 1 || snapshot.Ids == null ||
            (snapshot.SaveHash != Hash(native) && previous?.SameCheckpoint(current) != true && !advanced))
            return Array.Empty<string>();
        return snapshot.Ids.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public void Save(IEnumerable<string> ids)
    {
        if (!File.Exists(nativePath)) return;
        var info = new FileInfo(nativePath);
        long length = info.Length;
        DateTime written = info.LastWriteTimeUtc;
        byte[] native = File.ReadAllBytes(nativePath);
        AtomicWrite(SidecarPath, JsonSerializer.Serialize(new Snapshot(1, Hash(native),
            ids.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToArray(),
            NativeSaveAssociation.Read(native))));
        savedLength = length; savedWriteTime = written;
    }

    public void Clear()
    {
        if (File.Exists(SidecarPath)) File.Delete(SidecarPath);
    }

    private static string Hash(byte[] native) => Convert.ToHexString(SHA256.HashData(native));

    private static void AtomicWrite(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
