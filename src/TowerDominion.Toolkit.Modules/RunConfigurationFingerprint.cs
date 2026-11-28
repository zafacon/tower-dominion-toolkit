using System.Security.Cryptography;
using System.Text.Json;
using System.Text;

namespace TowerDominion.Toolkit.Modules;

// C1 identifies observed configuration, not a game seed, result or proof of play.
public sealed record ConfigurationFingerprint(string Id, bool Incomplete);

public sealed record ConfigurationTransition(int Wave, ConfigurationFingerprint Fingerprint);

public static class RunConfigurationFingerprint
{
    private static readonly (string Category, string Evidence, bool Set)[] Fields =
    {
        ("Commander", "native identity", false),
        ("Difficulty", "native identity", false),
        ("Regular wave count", "native identity", false),
        ("Frontiers", "native checkpoint", true),
        ("Starting tiles", "configured", true),
        ("Gameplay rules", "configured", true),
        ("Challenges", "active snapshot", true),
        ("Bans foes", "configured", true),
        ("Bans waves", "configured", true),
        ("Bans blueprints", "configured", true),
        ("Bans doctrines", "configured", true),
        ("Pins foes", "configured", true),
        ("Pins waves", "configured", true),
        ("Blueprint Bag", "configured", false),
        ("Corrective RNG", "runtime", false)
    };

    // Replay recorded observations in insertion order, not sorted by wave:
    // several changes can occur on the same wave. First observations establish
    // the initial baseline, not a sequence of partially populated configurations.
    public static IReadOnlyList<ConfigurationTransition> History(RunProfileData profile)
    {
        var initial = Compute(profile, true);
        var entries = profile.Entries;
        var baselineIndices = new HashSet<int>();
        foreach (var field in Fields)
        {
            var candidates = Enumerable.Range(0, entries.Length).Where(i =>
                entries[i].Category == field.Category && entries[i].Evidence == field.Evidence).ToArray();
            if (field.Category == "Frontiers")
            {
                var runtime = Enumerable.Range(0, entries.Length).Where(i =>
                    entries[i].Category == "Frontiers" && entries[i].Evidence == "native runtime").ToArray();
                if (runtime.Length > 0 && (entries[runtime[0]].Wave <= 1 || candidates.Length == 0))
                    candidates = runtime;
            }
            if (candidates.Length > 0)
                baselineIndices.Add(field.Category == "Starting tiles" ? candidates[^1] : candidates[0]);
        }
        var settings = Array.FindIndex(entries, e => e.Category == "Smackabichmob settings" && e.Evidence == "configured");
        if (settings >= 0) baselineIndices.Add(settings);
        var baseline = baselineIndices.OrderBy(i => i).Select(i => entries[i]).ToList();
        var result = new List<ConfigurationTransition> { new(profile.Partial && baseline.Count > 0 ? baseline.Min(e => e.Wave) : 1, initial) };
        var replay = baseline.ToList();
        for (int i = 0; i < entries.Length; i++)
        {
            if (baselineIndices.Contains(i)) continue;
            var e = entries[i];
            if (e.Category == "Starting tiles" && e.Evidence == "configured") continue;
            if (!Fields.Any(f => f.Category == e.Category &&
                (f.Evidence == e.Evidence || f.Category == "Frontiers" && e.Evidence == "native runtime"))
                && !(e.Category == "Smackabichmob settings" && e.Evidence == "configured")) continue;
            if (e.Category == "Frontiers" && e.Evidence == "native checkpoint" &&
                replay.Any(x => x.Category == "Frontiers" && x.Evidence == "native runtime")) continue;
            replay.Add(e);
            var fingerprint = Compute(profile with { Entries = replay.ToArray() });
            // An incomplete initial fingerprint can differ from the same
            // observed current state solely due to late initial evidence.
            if (fingerprint != result[^1].Fingerprint)
                result.Add(new(e.Wave, fingerprint));
        }
        var current = Compute(profile);
        if (current != result[^1].Fingerprint)
            result.Add(new(entries.Length == 0 ? 0 : entries[^1].Wave, current));
        return result;
    }

    private static string? Normalize(RunProfileEntry? e, bool set)
    {
        if (e == null) return null;
        if (!set) return e.Value.Trim().ToLowerInvariant();
        return string.Join(",", e.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.ToLowerInvariant()).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal));
    }

    public static ConfigurationFingerprint Compute(RunProfileData profile, bool initial = false)
    {
        var fields = new SortedDictionary<string, string?>(StringComparer.Ordinal);
        foreach (var field in Fields)
        {
            var observations = profile.Entries.Where(e => e.Category == field.Category && e.Evidence == field.Evidence);
            if (field.Category == "Frontiers")
            {
                // Prefer live evidence, but retain legacy checkpoint support.
                var runtime = profile.Entries.Where(e => e.Category == "Frontiers" && e.Evidence == "native runtime");
                if (runtime.Any() && (!initial || runtime.First().Wave <= 1 || !observations.Any())) observations = runtime;
            }
            // Starting tile requests are accumulated at W0, not independent changes.
            var entry = initial && field.Category != "Starting tiles" ? observations.FirstOrDefault() : observations.LastOrDefault();
            fields[field.Category] = Normalize(entry, field.Set);
        }
        bool incomplete = profile.Partial || fields.Values.Any(v => v == null) ||
            string.IsNullOrEmpty(fields["Commander"]) || fields["Commander"] == "none" ||
            (initial && Fields.Any(f => f.Category != "Frontiers" && f.Category != "Corrective RNG" &&
                !profile.Entries.Any(e => e.Category == f.Category && e.Evidence == f.Evidence && e.Wave <= 1)));
        var rules = fields["Gameplay rules"]?.Split(',') ?? Array.Empty<string>();
        if (rules.Contains("smackabichmob", StringComparer.Ordinal))
        {
            var entries = profile.Entries.Where(e => e.Category == "Smackabichmob settings" && e.Evidence == "configured");
            var settingsEntry = initial ? entries.FirstOrDefault() : entries.LastOrDefault();
            // A legacy first observation at Endless entry cannot establish initial settings.
            if (settingsEntry == null || (initial && settingsEntry.Wave > 1)) incomplete = true;
            else
            {
                try
                {
                    var settings = JsonSerializer.Deserialize<SmackabichmobSettings>(settingsEntry.Value);
                    if (settings == null) incomplete = true;
                    else
                    {
                        settings.Validate();
                        fields["Smackabichmob balance"] = JsonSerializer.Serialize(new
                        {
                            Ruleset = "B1",
                            settings.StartWave,
                            settings.StartingHp,
                            settings.GrowthFactor,
                            settings.CostPerHp,
                            settings.TerminalWave,
                            settings.TerminalGrowthFactor,
                            settings.MaxHp
                        });
                    }
                }
                catch (JsonException) { incomplete = true; }
                catch (ArgumentException) { incomplete = true; }
            }
        }
        // Experimental modes are not covered by the C1 balance contract.
        if (rules.Contains("bounded-endless", StringComparer.Ordinal)) incomplete = true;
        string canonical = JsonSerializer.Serialize(new { Schema = "C1", Incomplete = incomplete, Fields = fields });
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
        return new("C1-" + hash[..24], incomplete);
    }
}
