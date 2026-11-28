using HarmonyLib;
using Il2CppNvizzio.Core.Singleton;
using Il2CppNvizzio.Game.GamePlay.DataStructure.Characters;
using Il2CppNvizzio.Game.GamePlay.GameEntities;
using Il2CppNvizzio.Game.Services;
using Il2CppNvizzio.Game.Services.Threats;
using Il2CppNvizzio.Game.UI;
using Il2CppNvizzio.Game.UI.Views;
using Il2CppTMPro;
using MelonLoader;
using TowerDominion.Toolkit.Modules;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using Swarms = Il2CppSystem.Collections.Generic.List<Il2CppSystem.ValueTuple<Il2CppNvizzio.Game.GamePlay.DataStructure.Threats.EnemySwarmData, Il2CppSystem.Collections.Generic.List<int>, Il2CppNvizzio.Game.GamePlay.Threats.ThreatLevel, float>>;

namespace TowerDominion.Toolkit.Game;

// Read-only wave ledger: capacity of actually initialized foes, not attempted damage.
internal static class FoeWaveLedger
{
    internal sealed class Entry { public string IconId = ""; public double Capacity; public double MaxHp; public double MaxShield; public int Alive; public int Spawned; public int Descendants; public double Remaining; public double Damage; }
    internal static readonly WaveScoreDiagnostics Score = new();
    private static double? firstProjection;
    private static readonly Dictionary<IntPtr, double> ScoreRemaining = new();
    private static double scoreDamage;
    private static int scoreCheckpointWave;
    private static bool scoreWaveObserved;
    internal static WaveScore ResultScore(bool won, int wave)
    {
        if (won) return WaveScore.Victory(wave);
        if (!Ready) return WaveScore.Unavailable(wave);
        if (Wave == wave && scoreWaveObserved)
            return WaveScore.Defeat(wave, scoreDamage, Score.ExpectedDurability());
        // Native saves are between waves. No allocation/spawn has advanced
        // the ledger to the interrupted wave: this is pre-combat progress.
        if (Wave < wave && (wave == scoreCheckpointWave ||
            (Wave == wave - 1 && !Partial)))
            return WaveScore.Defeat(wave, 0, null);
        return WaveScore.Unavailable(wave);
    }
    internal static void CreditScore(IntPtr pointer, double damage)
    {
        if (!ScoreRemaining.TryGetValue(pointer, out double remaining)) return;
        double credited = Math.Min(remaining, Math.Max(0, damage));
        scoreDamage += credited;
        ScoreRemaining[pointer] = remaining - credited;
    }
    internal static readonly Dictionary<string, Entry> Rows = new(StringComparer.Ordinal);
    private static readonly Dictionary<IntPtr, (string Root, bool Descendant)> MucosLineages = new();
    private static readonly Dictionary<string, int> MucosAllocated = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> MucosPrimarySeen = new(StringComparer.Ordinal);
    private static bool mucosAllocationKnown;
    internal static void SetMucosAllocation(Dictionary<string, int> counts)
    {
        MucosAllocated.Clear();
        foreach (var pair in counts) MucosAllocated[pair.Key] = pair.Value;
        mucosAllocationKnown = true;
        MelonLogger.Msg($"[Foe Stats] mucos allocation wave={Wave} {string.Join(", ", counts.Select(p => p.Key + ":" + p.Value))}");
    }
    internal static bool ClassifyMucosSpawn(string id, bool split)
    {
        if (FoeStatsMath.MucosTier(id) == 0) return false;
        int seen = MucosPrimarySeen.GetValueOrDefault(id);
        bool descendant = FoeStatsMath.IsMucosDescendant(split, mucosAllocationKnown, MucosAllocated.GetValueOrDefault(id), seen);
        if (!descendant) MucosPrimarySeen[id] = seen + 1;
        return descendant;
    }
    internal static FoeHistory? History;
    internal static bool RunSummary;
    internal static readonly Dictionary<string, Entry> SummaryRows = new(StringComparer.Ordinal);
    internal static bool SummaryPartial;
    internal static bool Ready;
    internal static void Begin(bool loaded)
    {
        Ready = false; Reset(); ClearSummary();
        scoreCheckpointWave = 0;
        try
        {
            History = new FoeHistory(CorrectiveRngGamePersistencePaths.Resolve().NativeSavePath);
            History.Begin(loaded);
            if (History?.Waves.Values.LastOrDefault() is { } last)
            {
                Wave = last.Wave; Partial = last.Partial; Finished = true;
                Restore(last.Families);
            }
            scoreCheckpointWave = loaded
                ? (Services.ProgressDataService?.ProgressSaveData?.RoundIndex ?? -1) + 1
                : 1;
            Ready = true;
            MelonLogger.Msg($"[Foe Stats] begin loaded={loaded} records={History?.Waves.Count ?? 0}");
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] restore: {ex.Message}"); }
    }
    private static void Restore(IEnumerable<FoeFamilyRecord> records, Dictionary<string, Entry>? destination = null)
    {
        destination ??= Rows;
        destination.Clear();
        foreach (var f in records) destination[f.Id] = new Entry
        {
            IconId = f.IconId,
            Spawned = f.Spawned,
            Descendants = f.Descendants,
            MaxHp = f.Hp,
            MaxShield = f.Shield,
            Capacity = f.Hp + f.Shield,
            Damage = f.Damage
        };
        Revision++;
    }
    internal static void Complete(bool partial = false)
    {
        if (Wave < 1 || Finished) return;
        Partial |= partial;
        Finished = true;
        var mucos = Rows.Where(p => FoeStatsMath.MucosTier(p.Key) > 0 || p.Key == FoeStatsMath.UnattributedMucos).ToArray();
        if (mucos.Length > 0)
            MelonLogger.Msg($"[Foe Stats] mucos complete wave={Wave} primary={mucos.Sum(p => p.Value.Spawned)} descendants={mucos.Sum(p => p.Value.Descendants)} allocationKnown={mucosAllocationKnown} allocated={MucosAllocated.Values.Sum()} lineages={string.Join(", ", mucos.Select(p => $"{p.Key}:{p.Value.Spawned}/{p.Value.Descendants}"))}");
        if (Score.AllocationKnown)
        {
            var projected = Score.Projected();
            MelonLogger.Msg($"[Wave Score] wave={Wave} partial={Partial} firstProjection={firstProjection} projected={projected} realized={Score.Realized} damage={Rows.Values.Sum(r => r.Damage)} populationMatches={Score.PopulationMatches} dynamic={Score.DynamicPopulation} counts={Score.PopulationReport()}");
        }
        if (History != null) History.Waves[Wave] = new FoeWaveRecord(Wave, Partial,
            Rows.Select(p => new FoeFamilyRecord(p.Key, p.Value.IconId, p.Value.Spawned,
                p.Value.MaxHp, p.Value.MaxShield, p.Value.Damage, p.Value.Descendants)).ToArray());
    }
    internal static void Persist()
    {
        if (!Ready || History == null) return;
        try
        {
            if (!Finished && Wave > 0 && Services.GameRoundService.RoundIndex + 1 > Wave) Complete();
            History.Save();
            MelonLogger.Msg($"[Foe Stats] persisted records={History?.Waves.Count ?? 0} wave={Wave} finished={Finished}");
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] save: {ex.Message}"); }
    }
    internal static void FinishRun()
    {
        if (!Ready || RunSummary || History == null) return;
        if (Wave > 0 && !Finished && Services.GameRoundService?.RoundIndex + 1 > Wave) Complete();
        Complete(true);
        RunSummary = true;
        SummaryPartial = History.Waves.Values.Any(w => w.Partial) || History.Waves.Count < Wave;
        Restore(History.Totals(), SummaryRows);
        Persist();
        MelonLogger.Msg($"[Foe Stats] run summary waves={History.Waves.Count} families={SummaryRows.Count} finalWave={Wave}");
    }
    internal static void ClearSummary()
    {
        if (RunSummary || SummaryRows.Count > 0) Revision++;
        RunSummary = false;
        SummaryRows.Clear();
        SummaryPartial = false;
    }

    internal static void Advance(int wave)
    {
        if (wave <= Wave) return;
        Complete();
        ClearSummary();
        Reset(wave);
        scoreWaveObserved = true;
        MelonLogger.Msg($"[Foe Stats] tracking wave={wave} historical={History?.Waves.Count ?? 0}");
    }

    internal static int Wave = -1;
    internal static int Revision;
    internal static bool Finished;
    internal static bool Partial;
    internal static void Reset(int wave = -1) { Rows.Clear(); Score.Reset(); ScoreRemaining.Clear(); scoreDamage = 0; scoreWaveObserved = false; firstProjection = null; MucosLineages.Clear(); MucosAllocated.Clear(); MucosPrimarySeen.Clear(); mucosAllocationKnown = false; Wave = wave; Finished = false; Partial = false; Revision++; }
    internal static Entry Reserve(string id, bool encountered = false)
    {
        string family = FoeStatsMath.Family(id);
        if (!Rows.TryGetValue(family, out var row)) Rows[family] = row = new Entry { IconId = family == FoeStatsMath.UnattributedMucos ? "" : family == "medacris" ? "F06" : id == "smackabichmob" ? "FW02" : id };
        if (encountered && family == "mucos" && FoeStatsMath.MucosTier(id) > FoeStatsMath.MucosTier(row.IconId)) row.IconId = id;
        return row;
    }
    internal static bool IsMucosDescendant(CharacterEntity foe, string id) =>
        MucosLineages.TryGetValue(foe.Pointer, out var lineage) && lineage.Descendant;

    internal static string RowIdentity(CharacterEntity foe) =>
        MucosLineages.TryGetValue(foe.Pointer, out var lineage) ? lineage.Root : Identity(foe);

    internal static string? ParentLineage(CharacterEntity parent) =>
        MucosLineages.TryGetValue(parent.Pointer, out var lineage) ? lineage.Root : null;

    internal static void ClassifySpawn(CharacterEntity foe, string id, bool descendant, string? parentRoot)
    {
        MucosLineages.Remove(foe.Pointer);
        if (FoeStatsMath.MucosTier(id) == 0) return;
        string root = FoeStatsMath.MucosRoot(id, descendant, parentRoot);
        MucosLineages[foe.Pointer] = (root, descendant);
    }
    internal static void ObserveScoreSpawn(IntPtr pointer, string id, double durability)
    {
        Score.Observe(id, durability);
        ScoreRemaining[pointer] = double.IsFinite(durability) ? Math.Max(0, durability) : 0;
        // First projection uses actual initialized durability for each expected
        // type; missing types remain unavailable rather than assuming base HP.
        firstProjection ??= Score.Projected();
    }
    internal static string Identity(CharacterEntity foe) => SmackabichmobCharacterPatch.IsBoss(foe) ? "smackabichmob" : foe.CharacterData.name;
}

[HarmonyPatch(typeof(EnemySwarmService), nameof(EnemySwarmService.GetEnemySwarmsInAdvance))]
internal static class FoeStatsAllocationPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(Swarms __result)
    {
        if (__result == null) return;
        try
        {
            int wave = Services.GameRoundService.RoundIndex + 1;
            FoeWaveLedger.Advance(wave);
            if (FoeWaveLedger.Wave != wave || FoeWaveLedger.Finished) return;
            var ids = new SortedSet<string>(StringComparer.Ordinal);
            var mucos = new Dictionary<string, int>(StringComparer.Ordinal);
            var allocated = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var entry in __result)
            {
                string id = entry.Item1.CharacterId;
                if (id == "FW02" && SmackabichmobPatch.Pending?.Wave == wave) id = "smackabichmob";
                ids.Add(id);
                allocated[id] = allocated.GetValueOrDefault(id) + entry.Item1.Population;
                if (FoeStatsMath.MucosTier(id) > 0)
                    mucos[id] = mucos.GetValueOrDefault(id) + entry.Item1.Population;
            }
            FoeWaveLedger.Score.Allocate(allocated);
            FoeWaveLedger.SetMucosAllocation(mucos);
            foreach (var id in ids) FoeWaveLedger.Reserve(id);
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] allocation: {ex.Message}"); }
    }
}

[HarmonyPatch(typeof(CharacterEntity), nameof(CharacterEntity.Initialize))]
internal static class FoeStatsSpawnPatch
{
    private static void Prefix(CharacterEntity __instance, GameEntity parentEntity, out (bool Split, string? Root) __state)
    {
        __state = default;
        if (!FoeWaveLedger.Ready) return;
        try
        {
            if (!__instance.IsEnemy || __instance.CharacterData == null) return;
            // Unity's overloaded null can hide a destroyed split parent whose
            // managed IL2CPP object is still the native initialization argument.
            var parent = parentEntity?.TryCast<CharacterEntity>();
            if (parent is not null)
            {
                var root = FoeWaveLedger.ParentLineage(parent);
                bool split = root != null || FoeStatsMath.IsMucosSplit(__instance.CharacterData.name, parent.CharacterData?.name);
                __state = (split, root);
            }
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] lineage: {ex.Message}"); }
    }

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(CharacterEntity __instance, (bool Split, string? Root) __state)
    {
        if (!FoeWaveLedger.Ready) return;
        try
        {
            if (!__instance.IsEnemy || Services.GameRoundService == null) return;
            int wave = Services.GameRoundService.RoundIndex + 1;
            FoeWaveLedger.Advance(wave);
            if (FoeWaveLedger.Finished || FoeWaveLedger.Wave != wave) return;
            string id = FoeWaveLedger.Identity(__instance);
            bool descendant = FoeWaveLedger.ClassifyMucosSpawn(id, __state.Split);
            FoeWaveLedger.ClassifySpawn(__instance, id, descendant, __state.Root);
            var row = FoeWaveLedger.Reserve(FoeWaveLedger.RowIdentity(__instance), true);
            if (descendant) row.Descendants++;
            else row.Spawned++;
            row.MaxHp += __instance.MaxHp; row.MaxShield += __instance.MaxShield;
            row.Capacity += (double)__instance.MaxHp + __instance.MaxShield;
            FoeWaveLedger.ObserveScoreSpawn(__instance.Pointer, id, (double)__instance.MaxHp + __instance.MaxShield);
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] spawn: {ex.Message}"); }
    }
}

// Capture effective native durability reductions, not attempted or overkill damage.
internal static class FoeStatsDamageObserver
{
    internal readonly record struct Sample(FoeWaveLedger.Entry? Row, double Before, int Revision);
    internal static Sample Capture(CharacterEntity foe, bool shield)
    {
        if (!FoeWaveLedger.Ready || FoeWaveLedger.Finished || FoeWaveLedger.Wave < 0) return default;
        try
        {
            if (!foe.IsEnemy || foe.IsDead || foe.CharacterData == null) return default;
            var row = FoeWaveLedger.Reserve(FoeWaveLedger.RowIdentity(foe), true);
            return new Sample(row, shield ? foe.Shield : foe.HP, FoeWaveLedger.Revision);
        }
        catch { return default; }
    }
    internal static void Complete(CharacterEntity foe, Sample sample, bool shield)
    {
        if (sample.Row == null || sample.Revision != FoeWaveLedger.Revision) return;
        try
        {
            double damage = FoeStatsMath.ActualDamage(sample.Before, shield ? foe.Shield : foe.HP);
            sample.Row.Damage += damage;
            FoeWaveLedger.CreditScore(foe.Pointer, damage);
        }
        catch { /* Observation must never interrupt native damage. */ }
    }
}

[HarmonyPatch(typeof(CharacterEntity), "ApplyDamageOnHealth")]
internal static class FoeStatsHealthPatch
{
    private static void Prefix(CharacterEntity __instance, out FoeStatsDamageObserver.Sample __state) => __state = FoeStatsDamageObserver.Capture(__instance, false);
    private static void Postfix(CharacterEntity __instance, FoeStatsDamageObserver.Sample __state) => FoeStatsDamageObserver.Complete(__instance, __state, false);
}

[HarmonyPatch(typeof(CharacterEntity), "ApplyDamageOnShield")]
internal static class FoeStatsShieldPatch
{
    private static void Prefix(CharacterEntity __instance, out FoeStatsDamageObserver.Sample __state) => __state = FoeStatsDamageObserver.Capture(__instance, true);
    private static void Postfix(CharacterEntity __instance, FoeStatsDamageObserver.Sample __state) => FoeStatsDamageObserver.Complete(__instance, __state, true);
}

[HarmonyPatch(typeof(GameRoundService), nameof(GameRoundService.EndWave))]
internal static class FoeStatsEndWavePatch
{
    private static void Postfix() { FoeWaveLedger.Complete(); }
}

[HarmonyPatch(typeof(GameRoundService), nameof(GameRoundService.StartNewGame))]
internal static class FoeStatsNewGamePatch
{
    private static void Prefix() { FoeWaveLedger.Ready = false; FoeWaveLedger.Reset(); FoeWaveLedger.ClearSummary(); }
}

internal sealed class FoeStatsOverlay
{
    private static FoeStatsSettings? settings;
    internal static bool Enabled => settings?.Enabled == true;
    internal static void Initialize(string directory)
    {
        try
        {
            settings = new FoeStatsSettings(Path.Combine(directory, "qol-foe-stats.json"));
        }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] Settings unavailable: {ex.Message}"); }
    }
    internal static void SetEnabled(bool enabled)
    {
        (settings ?? throw new InvalidOperationException("Foe Stats settings unavailable.")).SetEnabled(enabled);
        // Visibility must not reset the scoring ledger.
    }
    private sealed record Row(GameObject Root, TextMeshProUGUI Name, TextMeshProUGUI Count, TextMeshProUGUI HP, TextMeshProUGUI Progress, string IconId);
    private RectTransform? panel;
    private DoctrineLogUI? doctrineLog;
    private Row? total, header;
    private readonly Dictionary<string, Row> views = new(StringComparer.Ordinal);
    private float nextRefresh;
    private int revision = -1;
    private bool cleanup = true, positionWarned;
    private bool peekPanel;
    private RectTransform? collapseChevron;
    private int styleRevision = -1;
    private const float TableWidth = 800, RowHeight = 42, Padding = 8;
    private GameOverView? gameOverView;
    private float nextPeekScan;
    private bool resultVisible;

    internal void Update(bool consoleOpen)
    {
        bool runActive = ToolkitMod.SavedChallenges?.RunActive == true;
        bool peek = false;
        if (runActive && Enabled && FoeWaveLedger.Ready)
        {
            try
            {
                if (Time.unscaledTime >= nextPeekScan)
                {
                    nextPeekScan = Time.unscaledTime + .25f;
                    gameOverView = Resources.FindObjectsOfTypeAll<GameOverView>().FirstOrDefault(v =>
                        v != null && v.gameObject.scene.IsValid() && v.gameObject.activeInHierarchy);
                }
                if (gameOverView != null && gameOverView.gameObject.activeInHierarchy)
                {
                    if (!resultVisible) FoeWaveLedger.FinishRun();
                    resultVisible = true;
                    peek = gameOverView.peekToggle != null && gameOverView.peekToggle.isOn;
                }
                else
                {
                    resultVisible = false;
                }
            }
            catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] peek: {ex.Message}"); }
        }
        else { gameOverView = null; nextPeekScan = 0; resultVisible = false; }
        if (!runActive || (ChallengeHudOverlay.TeardownStarted && !peek))
        {
            if (panel != null) UnityEngine.Object.Destroy(panel.gameObject);
            panel = null; doctrineLog = null; total = null; header = null; views.Clear(); revision = -1;
            cleanup = true; nextRefresh = 0; return;
        }
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .5f;
        try
        {
            if (!Enabled || consoleOpen) { Hide(); return; }
            if (!FoeWaveLedger.Ready) FoeWaveLedger.Begin(true);
            ChainOfCommandModalVisibility.SampleViews();
            if (peekPanel != peek)
            {
                if (panel != null) UnityEngine.Object.Destroy(panel.gameObject);
                panel = null; doctrineLog = null; header = null; total = null; views.Clear(); revision = -1;
                peekPanel = peek; cleanup = true;
            }
            if (!peek && (resultVisible || ChainOfCommandModalVisibility.IsOpen)) { Hide(); return; }
            if (peek && (ChainOfCommandModalVisibility.Settings || !FoeWaveLedger.RunSummary)) { Hide(); return; }
            bool summary = peek && FoeWaveLedger.RunSummary;
            var manager = summary ? null : MonoSingleton<EntityManager>.Instance;
            if (!summary && (manager == null || manager.GetHQEntity() == null || manager.EnemyCharacters == null)) { Hide(); return; }
            int wave = summary ? FoeWaveLedger.Wave : Services.GameRoundService.RoundIndex + 1;
            // Native round advancement is an additional completion signal when
            // the EndWave hook is bypassed by an internal IL2CPP call.
            if (FoeWaveLedger.Wave >= 0 && wave > FoeWaveLedger.Wave && !FoeWaveLedger.Finished)
            { FoeWaveLedger.Complete(); FoeWaveLedger.Persist(); }
            if (!summary && !FoeWaveLedger.Finished)
            {
                if (FoeWaveLedger.Wave < 0 && manager!.EnemyCharacters.Count > 0)
                {
                    FoeWaveLedger.Reset(wave); FoeWaveLedger.Partial = true;
                }
                foreach (var row in FoeWaveLedger.Rows.Values) { row.Alive = 0; row.Remaining = 0; }
                if (FoeWaveLedger.Wave >= 0)
                    foreach (var foe in manager!.EnemyCharacters)
                    {
                        if (foe == null || foe.IsDead || foe.IsMarkForDeletion || foe.HP <= 0 || foe.CharacterData == null) continue;
                        string id = FoeWaveLedger.Identity(foe);
                        var row = FoeWaveLedger.Reserve(FoeWaveLedger.RowIdentity(foe), true);
                        if (!FoeWaveLedger.IsMucosDescendant(foe, id)) row.Alive++;
                        row.Remaining += (double)foe.HP + Math.Max(0, foe.Shield);
                    }
            }
            NativeUiStyle.Refresh();
            if (panel == null && !Create()) return;
            if (panel == null || total == null || header == null) return;
            if (styleRevision != NativeUiStyle.Revision)
            {
                styleRevision = NativeUiStyle.Revision;
                StyleHeading(header);
                StyleHeading(total);
            }
            if (revision != FoeWaveLedger.Revision)
            {
                foreach (var view in views.Values) { view.Root.SetActive(false); UnityEngine.Object.Destroy(view.Root); }
                views.Clear(); revision = FoeWaveLedger.Revision;
            }
            try { UpdatePosition(); } catch (Exception ex) { if (!positionWarned) { positionWarned = true; MelonLogger.Warning($"[Foe Stats] Layout: {ex.Message}"); } }
            bool final = summary || FoeWaveLedger.Finished, collapsed = settings?.Collapsed == true;
            var rows = summary ? FoeWaveLedger.SummaryRows : FoeWaveLedger.Rows;
            string phase = summary ? "RUN TOTAL" : final ? $"W{FoeWaveLedger.Wave} FINAL" : "FOES";
            if (summary ? FoeWaveLedger.SummaryPartial : FoeWaveLedger.Partial) phase += "*";
            header.Name.text = phase;
            if (collapseChevron != null)
            {
                collapseChevron.anchoredPosition = new Vector2(12 + header.Name.GetPreferredValues(phase).x + 14, 0);
                collapseChevron.localRotation = Quaternion.Euler(0, 0, collapsed ? 90 : 0);
            }
            header.Count.text = collapsed ? "" : final ? "COUNT" : "ALIVE";
            header.HP.text = collapsed ? "" : final ? "DAMAGE" : "HP+SH";
            header.Progress.text = collapsed ? "" : final ? "SHARE" : "DMG %";
            total.Root.SetActive(!collapsed && FoeWaveLedger.Wave >= 0);
            double capacity = 0, remaining = 0, damage = 0; int alive = 0, spawned = 0;
            foreach (var row in rows.Values)
            {
                row.Capacity = Math.Max(row.Capacity, row.Remaining);
                capacity += row.Capacity; remaining += row.Remaining; alive += row.Alive; spawned += row.Spawned; damage += row.Damage;
            }
            int index = 2;
            foreach (var (id, row) in rows.OrderByDescending(x => x.Value.Capacity).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                if (views.TryGetValue(id, out var view) && view.IconId != row.IconId)
                {
                    view.Root.SetActive(false); UnityEngine.Object.Destroy(view.Root); views.Remove(id); view = null;
                }
                if (view == null)
                {
                    if (collapsed) continue;
                    view = MakeRow(id, row.IconId, index); views.Add(id, view);
                }
                view.Root.SetActive(!collapsed);
                if (collapsed) continue;
                view.Root.GetComponent<RectTransform>().anchoredPosition = new Vector2(Padding, -Padding - index * RowHeight);
                index++;
                if (final) SetFinal(view, row.Spawned, row.Damage, damage);
                else Set(view, row.Alive, row.Remaining, row.Capacity);
            }
            if (final) SetFinal(total, spawned, damage, damage);
            else Set(total, alive, remaining, capacity);
            // In compact mode the clickable heading doubles as the total row.
            // Use the same aggregate values and formatting as the expanded table.
            if (collapsed && FoeWaveLedger.Wave >= 0)
            {
                header.Count.text = total.Count.text;
                header.HP.text = total.HP.text;
                header.Progress.text = total.Progress.text;
            }
            panel.sizeDelta = new Vector2(TableWidth + 2 * Padding, RowHeight * (collapsed || FoeWaveLedger.Wave < 0 ? 1 : index) + 2 * Padding);
            panel.gameObject.SetActive(true);
        }
        catch (Exception ex) { Hide(); nextRefresh = Time.unscaledTime + 3; MelonLogger.Warning($"[Foe Stats] {ex}"); }
    }
    private static void Set(Row row, int count, double hp, double capacity)
    {
        row.Count.text = count.ToString("N0"); row.HP.text = Format(hp);
        row.Progress.text = capacity > 0 ? $"{FoeStatsMath.DepletedPercent(capacity, hp):0.0}%" : "—";
    }
    private static void SetFinal(Row row, int count, double damage, double totalDamage)
    {
        row.Count.text = count.ToString("N0"); row.HP.text = Format(damage);
        row.Progress.text = totalDamage > 0 ? $"{100 * damage / totalDamage:0.0}%" : "—";
    }
    private void ToggleCollapsed()
    {
        try { if (settings != null) settings.SetCollapsed(!settings.Collapsed); nextRefresh = 0; }
        catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] collapse: {ex.Message}"); }
    }
    private void Hide() { if (panel != null) panel.gameObject.SetActive(false); }
    private static string Format(double hp) => hp >= 1e12 ? $"{hp / 1e12:0.00}T" : hp >= 1e9 ? $"{hp / 1e9:0.00}B" : hp >= 1e6 ? $"{hp / 1e6:0.00}M" : hp >= 1e3 ? $"{hp / 1e3:0.00}K" : $"{hp:0}";
    private bool Create()
    {
        if (peekPanel)
        {
            var anchor = gameOverView?.GetComponent<RectTransform>();
            if (anchor == null || !anchor.gameObject.activeInHierarchy) return false;
            CreatePanel(anchor, true);
            return true;
        }
        foreach (var doctrine in Resources.FindObjectsOfTypeAll<DoctrineLogUI>())
        {
            if (doctrine == null || !doctrine.gameObject.scene.IsValid() || !doctrine.gameObject.activeInHierarchy) continue;
            var anchor = doctrine.GetComponent<RectTransform>(); if (anchor == null) continue;
            if (cleanup)
            {
                for (int i = anchor.childCount - 1; i >= 0; i--)
                {
                    var child = anchor.GetChild(i); if (child == null || child.name != "ToolkitFoeStats") continue;
                    child.gameObject.SetActive(false); UnityEngine.Object.Destroy(child.gameObject);
                }
                cleanup = false;
            }
            doctrineLog = doctrine;
            CreatePanel(anchor, false);
            return true;
        }
        return false;
    }
    private void CreatePanel(RectTransform anchor, bool peek)
    {
        var go = new GameObject("ToolkitFoeStats"); panel = go.AddComponent<RectTransform>(); panel.SetParent(anchor, false);
        panel.anchorMin = panel.anchorMax = peek ? new Vector2(0, 1) : new Vector2(0, 0);
        panel.pivot = new Vector2(0, 1);
        panel.anchoredPosition = peek ? new Vector2(24, -100) : new Vector2(0, -16);
        panel.sizeDelta = new Vector2(TableWidth + 2 * Padding, 100);
        go.AddComponent<LayoutElement>().ignoreLayout = true;
        var image = go.AddComponent<Image>(); image.color = new Color(.09f, .09f, .09f, .94f); image.raycastTarget = false;
        header = MakeRow("FOES", "", 0);
        var face = header.Root.GetComponent<Image>(); face.color = new Color(1, 1, 1, .055f); face.raycastTarget = true;
        var button = header.Root.AddComponent<Button>(); button.targetGraphic = face;
        button.onClick.AddListener((UnityAction)ToggleCollapsed);
        // Draw the chevron with two UI strokes, independent of font glyphs.
        collapseChevron = new GameObject("CollapseChevron").AddComponent<RectTransform>();
        collapseChevron.SetParent(header.Root.transform, false);
        collapseChevron.anchorMin = collapseChevron.anchorMax = new Vector2(0, .5f);
        collapseChevron.pivot = new Vector2(.5f, .5f);
        collapseChevron.sizeDelta = new Vector2(18, 18);
        for (int i = 0; i < 2; i++)
        {
            var stroke = new GameObject("Stroke").AddComponent<Image>();
            stroke.rectTransform.SetParent(collapseChevron, false);
            stroke.rectTransform.anchorMin = stroke.rectTransform.anchorMax = new Vector2(.5f, .5f);
            stroke.rectTransform.sizeDelta = new Vector2(11, 2.5f);
            stroke.rectTransform.anchoredPosition = new Vector2(i == 0 ? -3.5f : 3.5f, 0);
            stroke.rectTransform.localRotation = Quaternion.Euler(0, 0, i == 0 ? -45 : 45);
            stroke.color = Color.white;
            stroke.raycastTarget = false;
        }
        total = MakeRow("TOTAL", "", 1);
        total.Root.GetComponent<Image>().color = new Color(1, 1, 1, .035f);
        StyleHeading(header);
        StyleHeading(total);
        revision = -1; styleRevision = -1;
        if (peek) MelonLogger.Msg("[Foe Stats] attached run summary to Peek view");
    }
    private Row MakeRow(string id, string iconId, int index)
    {
        var go = new GameObject("FoeRow_" + id); var rect = go.AddComponent<RectTransform>(); rect.SetParent(panel!, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(Padding, -Padding - index * RowHeight); rect.sizeDelta = new Vector2(TableWidth, RowHeight);
        var background = go.AddComponent<Image>(); background.color = Color.clear; background.raycastTarget = false;
        string label = id == "mucos" ? "Mucos (legacy aggregate)" : id == FoeStatsMath.UnattributedMucos ? "Mucos (unknown lineage)" : id == "medacris" ? "Medacris family" : id == "smackabichmob" ? "Smackabichmob" : id;
        if (iconId.Length > 0)
        {
            try
            {
                var data = CharacterData.ResourceLoadEnemy(iconId);
                if (id == iconId) label = data?.CharacterNameLocString?.GetLocalizedString() ?? id;
                if (data?.CharacterIcon != null)
                {
                    var iconGo = new GameObject("Icon"); var image = iconGo.AddComponent<Image>(); var ir = image.rectTransform;
                    ir.SetParent(rect, false); ir.anchorMin = ir.anchorMax = new Vector2(0, .5f); ir.pivot = new Vector2(0, .5f);
                    ir.anchoredPosition = new Vector2(8, 0); ir.sizeDelta = new Vector2(38, 38);
                    image.sprite = data.CharacterIcon; image.preserveAspect = true; image.raycastTarget = false;
                    var bounds = image.sprite.rect;
                    float aspect = bounds.height > 0 ? bounds.width / bounds.height : 1f;
                    aspect = Mathf.Max(.001f, aspect);
                    if (Mathf.Abs(aspect - 1f) > .001f)
                    {
                        // Center-crop every rectangular native portrait into the
                        // same square viewport as ordinary foe portraits.
                        var viewport = new GameObject("PortraitViewport").AddComponent<RectTransform>();
                        viewport.SetParent(rect, false);
                        viewport.anchorMin = viewport.anchorMax = new Vector2(0, .5f);
                        viewport.pivot = new Vector2(0, .5f);
                        viewport.anchoredPosition = new Vector2(8, 0);
                        viewport.sizeDelta = new Vector2(38, 38);
                        viewport.gameObject.AddComponent<RectMask2D>();
                        ir.SetParent(viewport, false);
                        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(.5f, .5f);
                        ir.anchoredPosition = Vector2.zero;
                        ir.sizeDelta = new Vector2(38 * Mathf.Max(1f, aspect), 38 * Mathf.Max(1f, 1f / aspect));
                    }
                    if (id == "smackabichmob") image.color = new Color(.45f, 1f, .45f, 1f);
                }
            }
            catch (Exception ex) { MelonLogger.Warning($"[Foe Stats] icon {iconId}: {ex.Message}"); }
        }
        var name = Label(rect, label, id is "FOES" or "TOTAL" ? 12 : 52, 350, TextAlignmentOptions.MidlineLeft);
        return new Row(go, name, Label(rect, "", 360, 475, TextAlignmentOptions.MidlineRight), Label(rect, "", 475, 650, TextAlignmentOptions.MidlineRight), Label(rect, "", 650, 790, TextAlignmentOptions.MidlineRight), iconId);
    }
    private static void StyleHeading(Row row)
    {
        foreach (var label in new[] { row.Name, row.Count, row.HP, row.Progress })
        {
            NativeUiStyle.ApplyHeading(label);
            label.fontSize = 30;
        }
    }
    private static TextMeshProUGUI Label(RectTransform parent, string value, float left, float right, TextAlignmentOptions alignment)
    {
        var go = new GameObject("Label"); var text = go.AddComponent<TextMeshProUGUI>(); var r = text.rectTransform; r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0, .5f); r.pivot = new Vector2(0, .5f); r.anchoredPosition = new Vector2(left, 0); r.sizeDelta = new Vector2(right - left, RowHeight);
        text.fontSize = 28; text.color = Color.white; text.alignment = alignment; text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Truncate; text.raycastTarget = false; text.text = value; return text;
    }
    private void UpdatePosition()
    {
        if (panel == null || doctrineLog == null) return;
        var anchor = doctrineLog.GetComponent<RectTransform>();
        if (anchor == null) return;
        float bottom = anchor.rect.yMin;
        // CalculateRelativeRectTransformBounds is stripped in this IL2CPP build.
        // Native doctrine rows extend outside the single-row root. Walk their
        // active rects in parent-local coordinates (the HUD is axis aligned).
        foreach (var container in new[] { doctrineLog.regularDoctrineContainer, doctrineLog.buildingDoctrineContainer })
        {
            if (container == null || !container.gameObject.activeInHierarchy) continue;
            IncludeBottom(container, anchor, ref bottom);
        }
        panel.anchoredPosition = new Vector2(0, bottom - anchor.rect.yMin - 16f);
    }

    private static void IncludeBottom(Transform node, RectTransform anchor, ref float bottom)
    {
        if (node == null || !node.gameObject.activeInHierarchy || node.name == "ToolkitFoeStats") return;
        var rect = node.GetComponent<RectTransform>();
        if (rect != null)
        {
            float y = rect.rect.yMin;
            var current = node;
            while (current != null && current.Pointer != anchor.Pointer)
            {
                y = y * current.localScale.y + current.localPosition.y;
                current = current.parent;
            }
            if (current != null && float.IsFinite(y)) bottom = Math.Min(bottom, y);
        }
        for (int i = 0; i < node.childCount; i++) IncludeBottom(node.GetChild(i), anchor, ref bottom);
    }
}
