using System.IO.Compression;
using System.Text.Json;
using Il2CppNvizzio.Game.Services;
using MelonLoader;
using TowerDominion.Toolkit.Model;
using TowerDominion.Toolkit.Modules;
using UnityEngine;

namespace TowerDominion.Toolkit.Game;

internal static class RunProfileTracker
{
    private static RunProfile? current;
    private static RunProfileArchive? archive;
    private static (Guid Attempt, string Outcome, int Wave, bool Endless, int Entries)? archivedResult;
    internal static RunProfile? Current => current;
    internal static string DisplayName(string domain, string id) => ResolveName(domain, id);
    internal static WaveScore? LastScore { get; private set; }
    internal static string CopyText => ((current?.Format(ResolveName) ?? "No run profile available.") +
        (LastScore is { } score ? $"\nScore ({score.ScoringVersion}): {score.Display}" : "")).Replace("\0", "").TrimEnd() + "\n";
    private static bool active;
    private static bool rngStateObserved;
    private static bool restoringMode;
    private static float nextSample;
    private static string? stagedSeed;
    private static string? stagedRequested, stagedApplied;
    private static string? seedOrigin;
    private static readonly SortedDictionary<string, string> startingTiles = new();
    private static readonly SortedDictionary<string, string> requestedTiles = new();
    private static readonly List<string> stagedTileInterventions = new();

    internal static void StartingTileRequested(StartingTile tile)
    {
        Guard(() =>
        {
            requestedTiles[tile.Position.ToString()] = StartingTilePresets.Format(tile);
            if (active && current != null)
                current.Observe(0, "Starting tiles", string.Join(", ", requestedTiles.Values), "configured");
        });
    }

    internal static void StartingTileIntervention(StartingTile tile, string evidence)
    {
        Guard(() =>
        {
            string value = StartingTilePresets.Format(tile) + " (" + evidence + ")";
            if (active && current != null) current.ObserveIntervention(0, "Starting tiles", value);
            else if (!stagedTileInterventions.Contains(value)) stagedTileInterventions.Add(value);
        });
    }
    private static string? nativePath;
    private static string? persistedHash;
    private static string? initialNativeHash;
    private static string? rejectedCheckpoint;
    private static bool saveRequested;
    private static string? observedHash;

    internal static void SeedGenerated(string seed, bool overridden, string? requested = null, string? applied = null)
    {
        stagedSeed = seed;
        stagedRequested = requested; stagedApplied = applied;
        seedOrigin = overridden ? "Toolkit override applied" : requested != null ? "override not confirmed" : "native generation";
    }

    internal static void StartingTile(StartingTile tile, string evidence)
    {
        startingTiles[tile.Position.ToString()] = StartingTilePresets.Format(tile) + " (" + evidence + ")";
        if (active && current != null)
            current.Observe(0, "Starting tiles", string.Join(", ", startingTiles.Values), "applied overrides");
    }

    internal static void Begin(bool loaded)
    {
        Guard(() =>
        {
            string? seed = NativeRunIdentity.GameId;
            if (string.IsNullOrWhiteSpace(seed)) return;
            nativePath = CorrectiveRngGamePersistencePaths.Resolve().NativeSavePath;
            archive = new RunProfileArchive(Path.Combine(Path.GetDirectoryName(nativePath)!, "ToolkitRunArchive"));
            archivedResult = null;
            LastScore = null;
            initialNativeHash = !loaded && File.Exists(nativePath) ? TowerDominion.Toolkit.Rng.CorrectiveRngSidecarCodec.ComputeSha256(File.ReadAllBytes(nativePath)) : null;
            if (!loaded)
            {
                current = new RunProfile(nativePath + ".tdtoolkit-profile.json", seed, ToolkitBuildInfo.Version, false);
                // A new run, including Retry with the same seed, cannot inherit old history.
                File.Delete(nativePath + ".tdtoolkit-profile.json");
                current.Observe(0, "Seed origin", stagedSeed == seed ? seedOrigin ?? "unknown" : "unknown", "generation");
                current.Observe(0, "Requested seed override", stagedSeed == seed ? stagedRequested ?? "" : "", "configured");
                if (stagedSeed == seed && stagedApplied != null)
                    current.Observe(0, "Prepared seed override", stagedApplied, "generation");
                current.Observe(0, "Finalized seed", seed, "native identity");
                current.Observe(0, "Starting tiles", string.Join(", ", startingTiles.Values), "applied overrides");
                current.Observe(0, "Starting tiles", string.Join(", ", requestedTiles.Values), "configured");
                foreach (var value in stagedTileInterventions) current.ObserveIntervention(0, "Starting tiles", value);
            }
            else
            {
                current = RunProfile.Load(nativePath, seed, ToolkitBuildInfo.Version);
            }
            active = true; restoringMode = loaded; rngStateObserved = false; persistedHash = null; nextSample = 0;
            observedHash = null; rejectedCheckpoint = null; saveRequested = loaded;
            stagedSeed = null; stagedRequested = null; stagedApplied = null; seedOrigin = null; startingTiles.Clear(); requestedTiles.Clear(); stagedTileInterventions.Clear();
            Sample();
            MelonLogger.Msg($"[Run Profile] begin seed={seed} loaded={loaded} partial={current.Partial}");
        });
    }

    private static int Wave => Math.Max(0, (Services.GameRoundService?.RoundIndex ?? -1) + 1);

    private static void Add(string category, string value, string evidence = "configured")
    {
        if (active && current != null) current.Observe(Wave, category, value, evidence);
    }

    internal static void Sample()
    {
        Guard(() =>
        {
            if (!active || current == null) return;
            var rules = ToolkitMod.SavedGameplayRules;
            var progress = Services.ProgressDataService?.ProgressSaveData;
            Add("Toolkit version", ToolkitBuildInfo.Version, "runtime");
            Add("Gameplay rules", RunProfile.Ids(rules?.Enabled ?? Array.Empty<string>()));
            Add("Challenges", RunProfile.Ids(ToolkitMod.SavedChallenges?.Active ?? Array.Empty<string>()), "active snapshot");
            foreach (var category in BanSelections.Categories)
                Add("Bans " + category, RunProfile.Ids(ToolkitMod.SavedBans?.List(category) ?? Array.Empty<string>()));
            foreach (var category in PinSelections.Categories)
                Add("Pins " + category, RunProfile.Ids(ToolkitMod.SavedPins?.List(category) ?? Array.Empty<string>()));
            Add("Blueprint Bag", BlueprintBagPrototype.ProfileEnabled ? "on" : "off");
            Add("Foe Stats", FoeStatsOverlay.Enabled ? "on" : "off");
            var round = Services.GameRoundService;
            if (round == null) return;
            bool endless = round.IsEndlessMode;
            var runData = Il2CppNvizzio.Game.GamePlay.DataStructure.Settings.GlobalSettingsData.Instance?.RunData;
            if (runData != null && runData.RegularWaveCount > 0)
                Add("Regular wave count", runData.RegularWaveCount.ToString(System.Globalization.CultureInfo.InvariantCulture), "native identity");
            if (restoringMode)
            {
                // MainLoopContext restores the native flag only after loading
                // the hand, skills and currencies. Its own comparison uses
                // the saved round index and the configured regular-wave count.
                if (progress == null || runData == null ||
                    !RunProfile.RestoredModeMatches(round.RoundIndex, progress.RoundIndex, runData.RegularWaveCount, endless))
                    return;
                restoringMode = false;
                MelonLogger.Msg($"[Run Profile] native mode restored wave={Wave} endless={endless}");
            }
            // Read the finalized runtime identity, not the delayed disk checkpoint.
            if (!string.IsNullOrWhiteSpace(round.CurrentHeroType) &&
                !round.CurrentHeroType.Equals("none", StringComparison.OrdinalIgnoreCase))
                Add("Commander", round.CurrentHeroType, "native identity");
            if (round.RunData is { } activeRun)
                Add("Difficulty", activeRun.DifficultyValue.ToString(System.Globalization.CultureInfo.InvariantCulture), "native identity");
            if (Services.SkillService?.OwnedExpertSkillDatas is { } ownedFrontiers)
            {
                var ids = new List<string>();
                foreach (var skill in ownedFrontiers)
                    if (skill != null && !string.IsNullOrWhiteSpace(skill.UniqueID)) ids.Add(skill.UniqueID);
                Add("Frontiers", RunProfile.Ids(ids), "native runtime");
            }
            var rng = ToolkitMod.CorrectiveRng;
            // A fresh root is not an inactive feature toggle. Record the first
            // established state, or the initial state at the next wave if no
            // corrective opportunity has occurred yet.
            if (rng?.ActivationBlocked == true || rng?.CorrectiveRequested == true || Wave > 1 || rngStateObserved)
            {
                Add("Corrective RNG", rng?.ActivationBlocked == true ? "blocked" :
                    rng?.CorrectiveRequested == true ? "active" : "not activated", "runtime");
                rngStateObserved = true;
            }
            Add("Endless", endless ? "yes" : "no", "runtime");
            if (rules?.IsEnabled("smackabichmob") == true)
            {
                var settings = SmackabichmobPatch.ReadSettings(createIfMissing: false);
                Add("Ruleset", endless ? RunProfile.BalanceId(settings) : "native balance");
                Add("Smackabichmob settings", JsonSerializer.Serialize(settings));
            }
            else Add("Ruleset", "native balance");
        });
    }

    internal static void Intervention(string category, string value)
    {
        Guard(() =>
        {
            if (active && current != null)
                current.ObserveIntervention(Wave, category, value);
        });
    }

    private static string ResolveName(string domain, string id)
    {
        try
        {
            if (domain == "rules") return GameplayRules.Catalog.FirstOrDefault(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name ?? id;
            if (ToolkitMod.ChallengeCatalog?.TryResolve(domain, id, out var entity) == true) return entity?.Name ?? id;
            if (domain == "frontiers")
                return Il2CppNvizzio.Game.GamePlay.DataStructure.Doctrines.SkillData.ResourceLoad(id)?.TitleLocString?.GetLocalizedString() ?? id;
            if (domain == "commander")
                return Il2CppNvizzio.Game.GamePlay.DataStructure.Heroes.HeroData.ResourceLoad(id)?.HeroNameLocString?.GetLocalizedString() ?? id;
            return id;
        }
        catch { return id; }
    }

    internal static void BossApplied(SmackabichmobSettings settings)
    {
        Guard(() =>
        {
            Add("Ruleset", RunProfile.BalanceId(settings), "boss plan applied");
            Add("Smackabichmob settings", JsonSerializer.Serialize(settings), "boss plan applied");
        });
    }

    // SaveToStorage can return before the native file has been replaced.
    // Defer I/O to Update; retry until a readable, stable checkpoint appears.
    internal static void Persist() => saveRequested = true;

    private static void CheckNativeSave()
    {
        if (!active || current == null || nativePath == null || !File.Exists(nativePath)) return;
        byte[] bytes = File.ReadAllBytes(nativePath);
        string hash = TowerDominion.Toolkit.Rng.CorrectiveRngSidecarCodec.ComputeSha256(bytes);
        if (hash == initialNativeHash || (hash == persistedHash && !saveRequested)) return;
        if (hash != observedHash)
        {
            observedHash = hash;
            return; // Require two consecutive observations of the same bytes.
        }
        if (hash == persistedHash) { saveRequested = false; return; }
        var association = NativeSaveAssociation.Read(bytes);
        if (association == null || association.Seed != current.Seed)
        {
            if (rejectedCheckpoint != hash)
            {
                rejectedCheckpoint = hash;
                MelonLogger.Warning($"[Run Profile] checkpoint not ready: expected={current.Seed} actual={association?.Seed ?? "unreadable"}");
            }
            return;
        }

        using var input = new MemoryStream(Convert.FromBase64String(System.Text.Encoding.UTF8.GetString(bytes)));
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gzip);
        if (doc.RootElement.TryGetProperty("OwnedExpertSkills", out var frontiers) && frontiers.ValueKind == JsonValueKind.Array)
            current.Observe(association.Round + 1, "Frontiers",
                RunProfile.Ids(frontiers.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0)), "native checkpoint");
        // Use the same bytes for the association and the extracted native values.
        if (!current.SaveCheckpoint(nativePath, bytes)) return;
        persistedHash = hash; initialNativeHash = null;
        saveRequested = false; rejectedCheckpoint = null;
        MelonLogger.Msg($"[Run Profile] persisted seed={current.Seed} round={association.Round} entries={current.Entries.Count}");
    }

    internal static void Update()
    {
        if (!active || Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + .5f;
        Sample();
        Guard(CheckNativeSave);
    }

    internal static void Stop() { active = false; restoringMode = false; startingTiles.Clear(); requestedTiles.Clear(); stagedTileInterventions.Clear(); stagedSeed = null; stagedRequested = null; stagedApplied = null; seedOrigin = null; }

    internal static void ObserveResult(bool won, int wave, bool endless)
    {
        Guard(() =>
        {
            if (current == null || archive == null || wave < 1) return;
            string outcome = won ? "victory" : "defeat";
            var key = (current.AttemptId, outcome, wave, endless, current.Entries.Count);
            if (archivedResult == key) return;
            // Freeze the score at first observation of this milestone.
            var prior = archive.Read(current.AttemptId)?.Results.FirstOrDefault(r => r.Outcome == outcome && r.Wave == wave);
            LastScore = prior != null ? prior.Score : FoeWaveLedger.ResultScore(won, wave);
            var record = archive.Record(current, outcome, wave, endless, CopyText, LastScore);
            MelonLogger.Msg($"[Wave Score] result wave={wave} score={LastScore?.Display ?? "unavailable"} evidence={LastScore?.Evidence} damage={LastScore?.Damage} expected={LastScore?.Expected}");
            archivedResult = key;
            MelonLogger.Msg($"[Run Profile] archived attempt={current.AttemptId:N} outcome={outcome} wave={wave} endless={endless} milestones={record.Results.Length}");
        });
    }

    private static RunProfileArchive Archive() => archive ??= new RunProfileArchive(
        Path.Combine(Path.GetDirectoryName(CorrectiveRngGamePersistencePaths.Resolve().NativeSavePath)!, "ToolkitRunArchive"));

    internal static void Register(CommandGrammar grammar)
    {
        grammar.RegisterDomain(new("run profile", "Observed Toolkit run configuration and history"));
        grammar.RegisterDomain(new("run archive", "Archived run results by unique attempt"));
        grammar.Register(new("list", "run archive", "List archived attempts", Array.Empty<ArgumentDefinition>(),
            Handler: _ =>
            {
                var records = Archive().List();
                return CommandOutcome.Ok(records.Count == 0 ? "No archived runs." : string.Join("\n", records.Select(r =>
                    $"{r.Profile.AttemptId:N}  {r.Profile.Seed}  {string.Join(", ", r.Results.Select(x => $"{x.Outcome} W{x.Wave} score={x.Score?.Display ?? "unavailable"}"))}")));
            }));
        foreach (string verb in new[] { "show", "copy" })
            grammar.Register(new(verb, "run archive", "Read an archived attempt", new[] { new ArgumentDefinition("attempt", "Full attempt ID", Completion: ArgumentCompletion.FreeForm) },
                Handler: i =>
                {
                    if (!Guid.TryParse(i.Arguments[0], out var id) || Archive().Read(id) is not { } record)
                        return CommandOutcome.Failure("Archived attempt not found.");
                    return verb == "show" ? CommandOutcome.Ok(record.DisplayText) :
                        RunProfileClipboard.TryCopy(record.DisplayText) ? CommandOutcome.Ok("Archived profile copied.") : CommandOutcome.Failure("Clipboard unavailable.");
                }));
        grammar.Register(new("show", "run profile", "Show the current or last observed run profile", Array.Empty<ArgumentDefinition>(),
            Handler: _ => current == null ? CommandOutcome.Failure("No run profile available.") : CommandOutcome.Ok(CopyText)));
        grammar.Register(new("copy", "run profile", "Copy the current or last observed run profile", Array.Empty<ArgumentDefinition>(),
            Handler: _ =>
            {
                if (current == null) return CommandOutcome.Failure("No run profile available.");
                return RunProfileClipboard.TryCopy(CopyText) ? CommandOutcome.Ok("Run profile copied.") : CommandOutcome.Failure("Clipboard unavailable.");
            }));
    }

    private static void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { MelonLogger.Warning("[Run Profile] " + ex.Message); }
    }
}
