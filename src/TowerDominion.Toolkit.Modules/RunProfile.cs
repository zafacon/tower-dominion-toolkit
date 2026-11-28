using System.Text.Json;
using TowerDominion.Toolkit.Model;

namespace TowerDominion.Toolkit.Modules;

// Observations, not enforcement. A configuration snapshot is not proof of an effect.
public sealed record RunProfileEntry(int Wave, string Category, string Value, string Evidence);
public sealed record RunProfileData(int Version, string Seed, string ToolkitVersion,
    bool Partial, NativeSaveAssociation? Association, RunProfileEntry[] Entries, Guid AttemptId = default, DateTimeOffset? ObservedSince = null);

public sealed class RunProfile
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string path;
    private readonly List<RunProfileEntry> entries = new();
    private readonly Dictionary<string, string> latest = new(StringComparer.Ordinal);
    public Guid AttemptId { get; }
    public DateTimeOffset ObservedSince { get; }
    public string Seed { get; }
    public string ToolkitVersion { get; }
    public bool Partial { get; }
    public IReadOnlyList<RunProfileEntry> Entries => entries.AsReadOnly();
    public RunProfile(string path, string seed, string version, bool partial, Guid attemptId = default, DateTimeOffset? observedSince = null)
    {
        this.path = path; Seed = seed; ToolkitVersion = version; Partial = partial;
        AttemptId = attemptId == Guid.Empty ? Guid.NewGuid() : attemptId;
        ObservedSince = observedSince ?? DateTimeOffset.UtcNow;
    }

    public bool Observe(int wave, string category, string value, string evidence)
    {
        string key = category + "\n" + evidence;
        if (latest.TryGetValue(key, out var old) && old == value) return false;
        latest[key] = value;
        entries.Add(new(Math.Max(0, wave), category, value, evidence));
        return true;
    }

    // Intervention evidence is an event, not a configuration snapshot. Keep
    // repeated interventions on different waves, but collapse identical events per wave.
    public bool ObserveIntervention(int wave, string category, string value)
    {
        var entry = new RunProfileEntry(Math.Max(0, wave), category, value, "intervention");
        if (entries.Contains(entry)) return false;
        entries.Add(entry);
        return true;
    }

    public static string Ids(IEnumerable<string> ids) =>
        string.Join(", ", ids.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

    public ConfigurationFingerprint Fingerprint(bool initial = false) => RunConfigurationFingerprint.Compute(Snapshot(), initial);

    public IReadOnlyList<ConfigurationTransition> ConfigurationHistory() => RunConfigurationFingerprint.History(Snapshot());

    public IEnumerable<string> FingerprintLines()
    {
        var initial = Fingerprint(true);
        var current = Fingerprint();
        string Label(ConfigurationFingerprint f) => f.Id + (f.Incomplete ? " (incomplete)" : "");
        if (initial == current)
            yield return $"Configuration: {Label(current)}";
        else
        {
            yield return $"Initial configuration: {Label(initial)}";
            yield return $"Current configuration: {Label(current)}";
        }
    }

    public IEnumerable<string> ConfigurationHistoryLines()
    {
        var history = ConfigurationHistory();
        if (history.Count <= 1) yield break;
        foreach (var entry in history)
            yield return $"W{entry.Wave}  {entry.Fingerprint.Id}" +
                (entry.Fingerprint.Incomplete ? " (incomplete)" : "");
    }

    public static bool RestoredModeMatches(int runtimeRound, int savedRound, int regularWaveCount, bool endless) =>
        regularWaveCount > 0 && runtimeRound == savedRound && endless == (savedRound >= regularWaveCount);

    public static string BalanceId(SmackabichmobSettings settings)
    {
        // Visual-only fields do not change the balance implementation identity.
        var standard = new SmackabichmobSettings();
        return settings.StartWave == standard.StartWave && settings.StartingHp == standard.StartingHp &&
            settings.GrowthFactor == standard.GrowthFactor && settings.CostPerHp == standard.CostPerHp &&
            settings.TerminalWave == standard.TerminalWave && settings.TerminalGrowthFactor == standard.TerminalGrowthFactor &&
            settings.MaxHp == standard.MaxHp ? "B1" : "B1 (custom balance)";
    }

    public static RunProfile Load(string nativePath, string seed, string version)
    {
        string path = nativePath + ".tdtoolkit-profile.json";
        var fallback = new RunProfile(path, seed, version, true);
        if (!File.Exists(nativePath) || !File.Exists(path)) return fallback;
        var current = NativeSaveAssociation.Read(File.ReadAllBytes(nativePath));
        var saved = JsonSerializer.Deserialize<RunProfileData>(File.ReadAllText(path));
        if (current == null || saved == null || saved.Version is not (1 or 2) || saved.Seed != seed || current.Seed != seed ||
            saved.Association != current || saved.Entries == null) return fallback;
        var result = new RunProfile(path, seed, saved.ToolkitVersion, saved.Partial, saved.AttemptId, saved.ObservedSince);
        foreach (var e in saved.Entries)
            if (e.Evidence == "intervention") result.ObserveIntervention(e.Wave, e.Category, e.Value);
            else result.Observe(e.Wave, e.Category, e.Value, e.Evidence);
        result.Observe(current.Round + 1, "Toolkit version", version, "runtime");
        return result;
    }

    public RunProfileData Snapshot(NativeSaveAssociation? association = null) =>
        new(2, Seed, ToolkitVersion, Partial, association, entries.ToArray(), AttemptId, ObservedSince);

    public bool Save(string nativePath)
    {
        if (!File.Exists(nativePath)) return false;
        return SaveCheckpoint(nativePath, File.ReadAllBytes(nativePath));
    }

    public bool SaveCheckpoint(string nativePath, byte[] checkpoint)
    {
        var association = NativeSaveAssociation.Read(checkpoint);
        if (association?.Seed != Seed) return false;
        string temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(Snapshot(association), Options));
            // Avoid associating observations with a file that changed while serializing.
            if (!File.Exists(nativePath) || !checkpoint.AsSpan().SequenceEqual(File.ReadAllBytes(nativePath))) return false;
            File.Move(temp, path, true);
            return true;
        }
        finally { File.Delete(temp); }
    }

    public static string DisplayValue(RunProfileEntry e, Func<string, string, string>? resolveName = null)
    {
        string value = e.Value;
        if (e.Category == "Smackabichmob settings")
        {
            try
            {
                var settings = JsonSerializer.Deserialize<SmackabichmobSettings>(value);
                if (settings == null) return "Settings unavailable";
                var standard = new SmackabichmobSettings();
                if (settings == standard) return "B1 standard settings";
                var lines = new List<string> { BalanceId(settings) };
                // Show only differences from the standard; preserve full precision
                // and the original serialized configuration in the raw profile.
                void Changed(string label, double actual, double baseline)
                {
                    if (actual != baseline)
                        lines.Add(label + ": " + actual.ToString("G17", System.Globalization.CultureInfo.InvariantCulture));
                }
                Changed("Start wave", settings.StartWave, standard.StartWave);
                Changed("Starting HP", settings.StartingHp, standard.StartingHp);
                Changed("Growth multiplier", settings.GrowthFactor, standard.GrowthFactor);
                Changed("Cost per HP", settings.CostPerHp, standard.CostPerHp);
                Changed("HP ceiling", settings.MaxHp, standard.MaxHp);
                Changed("Terminal wave", settings.TerminalWave, standard.TerminalWave);
                Changed("Terminal multiplier", settings.TerminalGrowthFactor, standard.TerminalGrowthFactor);
                Changed("Size growth", settings.SizeGrowth, standard.SizeGrowth);
                Changed("Maximum size", settings.MaxSize, standard.MaxSize);
                Changed("Tint red", settings.TintRed, standard.TintRed);
                Changed("Tint green", settings.TintGreen, standard.TintGreen);
                Changed("Tint blue", settings.TintBlue, standard.TintBlue);
                Changed("Initial tint strength", settings.InitialTintStrength, standard.InitialTintStrength);
                Changed("Tint growth", settings.TintGrowth, standard.TintGrowth);
                Changed("Emission intensity", settings.EmissionIntensity, standard.EmissionIntensity);
                return string.Join("\n", lines);
            }
            catch (JsonException) { return "Settings unavailable (invalid recorded data)"; }
        }
        string domain = e.Category.Split(' ').Last().ToLowerInvariant();
        if (resolveName != null && domain is "foes" or "waves" or "blueprints" or "doctrines" or "frontiers" or "commander" or "rules")
        {
            value = string.Join(", ", value.Split(", ", StringSplitOptions.RemoveEmptyEntries)
                .Select(item => string.Join(" -> ", item.Split(" -> ", StringSplitOptions.None)
                    .Select(id => id.StartsWith("replaced ", StringComparison.Ordinal)
                        ? "replaced " + resolveName(domain, id.Substring(9)) : resolveName(domain, id)))));
        }
        return value.Length == 0 ? "none" : value;
    }

    private static bool IsNativeIdentity(RunProfileEntry e) =>
        e.Evidence == "native identity" && e.Category is "Commander" or "Difficulty";

    private static bool IsValidIdentity(RunProfileEntry e) =>
        !string.IsNullOrWhiteSpace(e.Value) && !e.Value.Equals("none", StringComparison.OrdinalIgnoreCase);

    private IEnumerable<RunProfileEntry> PresentationEntries()
    {
        var tiles = entries.Where(e => e.Category == "Starting tiles" && e.Evidence != "intervention")
            .GroupBy(e => e.Evidence).Select(g => g.Last()).ToHashSet();
        return entries.Where(e => (!IsNativeIdentity(e) || IsValidIdentity(e)) &&
            (e.Category != "Starting tiles" || e.Evidence == "intervention" || tiles.Contains(e)))
            .OrderBy(e => e.Wave)
            .ThenBy(e => e.Wave == 0 && e.Category == "Starting tiles" ? e.Evidence switch
            { "configured" => 1, "intervention" => 2, _ => 3 } : 0);
    }

    private static readonly string[] IdentityCategories = { "Commander", "Difficulty" };

    private IEnumerable<string> IdentityLines(Func<string, string, string>? resolveName)
    {
        foreach (string category in IdentityCategories)
        {
            var entry = entries.LastOrDefault(e => e.Category == category && IsNativeIdentity(e) && IsValidIdentity(e));
            if (entry != null) yield return $"{category}: {DisplayValue(entry, resolveName)}";
        }
    }

    public string FormatSection(int section, Func<string, string, string>? resolveName = null)
    {
        var ordered = PresentationEntries().Where(e => !IsNativeIdentity(e)).ToArray();
        var snapshots = ordered.Where(e => e.Evidence != "intervention" && e.Evidence != "boss plan applied").ToArray();
        var groups = snapshots.GroupBy(e => (e.Category, e.Evidence)).ToArray();
        bool Identity(RunProfileEntry e) => e.Category is "Frontiers" or "Toolkit version" or "Ruleset" or "Endless";
        string Line(RunProfileEntry e) => $"W{e.Wave}  {e.Category}: {DisplayValue(e, resolveName)}";
        IEnumerable<string> lines = section switch
        {
            0 => new[] { $"GAME ID: {Seed}", $"Attempt ID: {AttemptId:N}", $"Initial Toolkit: {ToolkitVersion}", Partial ? "Coverage: partial" : "Coverage: observed from run start" }
                .Concat(IdentityLines(resolveName)).Concat(FingerprintLines()).Concat(groups.Select(g => g.Last()).Where(Identity).Select(Line)),
            1 => groups.Select(g => g.First()).Where(e => !Identity(e)).Select(Line),
            2 => ordered.Where(e => e.Evidence is "intervention" or "boss plan applied").Select(Line),
            _ => groups.SelectMany(g => g.Skip(1)).OrderBy(e => e.Wave).Select(Line)
        };
        string result = string.Join("\n\n", lines);
        return result.Length == 0 ? "No observations recorded." : result;
    }

    public string Format(Func<string, string, string>? resolveName = null)
    {
        var lines = new List<string> { $"Toolkit Run Profile — {Seed}", $"Attempt ID: {AttemptId:N}", $"Initial Toolkit: {ToolkitVersion}",
            Partial ? "Coverage: partial (history before attachment unavailable)" : "Coverage: observed from run start" };
        lines.AddRange(IdentityLines(resolveName));
        lines.AddRange(FingerprintLines());
        foreach (var e in PresentationEntries().Where(e => !IsNativeIdentity(e)))
            lines.Add($"W{e.Wave} [{e.Evidence}] {e.Category}: {DisplayValue(e, resolveName)}");
        var configurationHistory = ConfigurationHistoryLines().ToArray();
        if (configurationHistory.Length > 0)
        {
            lines.Add("Configuration history:");
            lines.AddRange(configurationHistory);
        }
        return string.Join("\n", lines);
    }
}
