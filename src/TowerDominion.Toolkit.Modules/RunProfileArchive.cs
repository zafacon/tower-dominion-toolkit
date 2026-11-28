using System.Text.Json;

namespace TowerDominion.Toolkit.Modules;

// A result is a milestone, not necessarily the end of an attempt: victory may
// continue into Endless. One atomic file per attempt, independent of native saves.
public sealed record RunResult(string Outcome, int Wave, bool Endless, DateTimeOffset ObservedAt, WaveScore? Score = null);
public sealed record ArchivedRun(int Version, RunProfileData Profile, RunResult[] Results, string DisplayText);

public sealed class RunProfileArchive
{
    // Native victory reports the next round index, defeat the interrupted
    // zero-based round. Verified against W35 victory and W55 defeat.
    public static int ResultWave(bool won, int nativeRoundIndex) =>
        Math.Max(1, nativeRoundIndex + (won ? 0 : 1));

    private readonly string directory;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    public RunProfileArchive(string directory) => this.directory = directory;
    private string FileName(Guid id) => Path.Combine(directory, id.ToString("N") + ".json");

    public ArchivedRun? Read(Guid id)
    {
        if (id == Guid.Empty || !File.Exists(FileName(id))) return null;
        var record = JsonSerializer.Deserialize<ArchivedRun>(File.ReadAllText(FileName(id)));
        return record?.Version == 1 && record.Profile != null && record.Results != null && record.Profile.Entries != null && record.Profile.AttemptId == id ? record : null;
    }

    public ArchivedRun Record(RunProfile profile, string outcome, int wave, bool endless, string displayText, WaveScore? score = null)
    {
        if (outcome is not ("victory" or "defeat")) throw new ArgumentException("Unknown native result.");
        Directory.CreateDirectory(directory);
        var previous = Read(profile.AttemptId);
        if (previous != null && previous.Profile.Seed != profile.Seed)
            throw new InvalidOperationException("Archive attempt identity conflict.");
        var results = previous?.Results.ToList() ?? new List<RunResult>();
        if (!results.Any(r => r.Outcome == outcome && r.Wave == wave))
            results.Add(new(outcome, wave, endless, DateTimeOffset.UtcNow, score));
        var record = new ArchivedRun(1, profile.Snapshot(), results.ToArray(), displayText);
        string file = FileName(profile.AttemptId), temporary = file + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(record, Options));
            File.Move(temporary, file, true);
            return record;
        }
        finally { File.Delete(temporary); }
    }

    public IReadOnlyList<ArchivedRun> List()
    {
        if (!Directory.Exists(directory)) return Array.Empty<ArchivedRun>();
        var records = new List<ArchivedRun>();
        foreach (string file in Directory.EnumerateFiles(directory, "*.json"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id)) continue;
            try { if (Read(id) is { } record) records.Add(record); }
            catch (JsonException) { }
            catch (IOException) { }
        }
        return records.OrderByDescending(r => r.Results.LastOrDefault()?.ObservedAt).ToArray();
    }
}
