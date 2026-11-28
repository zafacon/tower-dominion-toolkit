using HarmonyLib;
using Il2CppNvizzio.Core.Singleton;
using Il2CppNvizzio.Game.GamePlay.DataStructure.Characters;
using Il2CppNvizzio.Game.GamePlay.DataStructure.Threats;
using Il2CppNvizzio.Game.GamePlay.GameEntities;
using Il2CppNvizzio.Game.GamePlay.Paths;
using Il2CppNvizzio.Game.GamePlay.Threats;
using Il2CppNvizzio.Game.Services;
using Il2CppNvizzio.Game.Services.Threats;
using MelonLoader;
using System.Text.Json;
using TowerDominion.Toolkit.Modules;
using SwarmEntry = Il2CppSystem.ValueTuple<Il2CppNvizzio.Game.GamePlay.DataStructure.Threats.EnemySwarmData, Il2CppSystem.Collections.Generic.List<int>, Il2CppNvizzio.Game.GamePlay.Threats.ThreatLevel, float>;
using Swarms = Il2CppSystem.Collections.Generic.List<Il2CppSystem.ValueTuple<Il2CppNvizzio.Game.GamePlay.DataStructure.Threats.EnemySwarmData, Il2CppSystem.Collections.Generic.List<int>, Il2CppNvizzio.Game.GamePlay.Threats.ThreatLevel, float>>;

namespace TowerDominion.Toolkit.Game;

[HarmonyPatch(typeof(EnemySwarmService), nameof(EnemySwarmService.GetEnemySwarmsInAdvance))]
internal static class SmackabichmobPatch
{
    internal const string Id = "FW02";
    internal sealed record Plan(int Wave, double Hp, float Scale, UnityEngine.Color Tint, float TintStrength, float EmissionIntensity, int Original, int Remaining, SwarmEntry Entry, SmackabichmobSettings Settings);
    internal static Plan? Pending;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    internal static SmackabichmobSettings ReadSettings(bool createIfMissing = true)
    {
        string path = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "TowerDominionToolkit", "smackabichmob.json");
        if (!File.Exists(path))
        {
            if (!createIfMissing) return new SmackabichmobSettings();
            File.WriteAllText(path, JsonSerializer.Serialize(new SmackabichmobSettings(), JsonOptions));
        }
        var settings = JsonSerializer.Deserialize<SmackabichmobSettings>(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty boss settings.");
        settings.Validate();
        return settings;
    }
    internal static (int Index, int Length) LongestEligibleRoad(EnemySwarmData data)
    {
        var paths = MonoSingleton<PathsManager>.Instance?.Paths;
        if (paths == null) return (-1, -1);
        int best = -1, length = -1;
        for (int i = 0; i < paths.Count; i++)
        {
            var p = paths[i];
            if (p == null || p.IsRemoved || p.Tiles == null ||
                !data.IsSupportedNestZoneType(p.nestZoneName)) continue;
            if (p.Tiles.Count <= length) continue;
            best = i; length = p.Tiles.Count;
        }
        return (best, length);
    }

    private static bool Prefix(EnemySwarmService __instance, ref int invasionScore, ref Swarms __result, out Plan? __state)
    {
        Pending = null; __state = null;
        if (ToolkitMod.SavedGameplayRules?.IsEnabled("smackabichmob") != true) return true;
        try
        {
            var round = Services.GameRoundService;
            if (round == null || !round.IsEndlessMode) return true;
            int wave = round.RoundIndex + 1;
            var settings = ReadSettings();
            if (wave < settings.StartWave) return true;
            EnemySwarmData? data = null; ThreatLevel? threat = null;
            foreach (var t in __instance.ThreatLevels)
            {
                if (!t.IsFinalWave) continue;
                foreach (var s in t.Data.enemySwarms)
                    if (s.CharacterId == Id && s.Population == 1) { data = s; threat = t; break; }
                if (data != null) break;
            }
            if (data == null || threat == null || CharacterData.ResourceLoadEnemy(Id) == null) throw new InvalidOperationException("FW02 template unavailable.");
            var (best, length) = LongestEligibleRoad(data);
            if (best < 0) throw new InvalidOperationException("No eligible FW02 road.");
            var indices = new Il2CppSystem.Collections.Generic.List<int>(); indices.Add(best);
            var entry = new SwarmEntry(data, indices, threat, 0f);
            int remaining = settings.RemainingBudget(wave, Math.Max(0, invasionScore));
            var tint = new UnityEngine.Color((float)settings.TintRed, (float)settings.TintGreen, (float)settings.TintBlue, 1f);
            var plan = new Plan(wave, settings.HpAt(wave), (float)settings.ScaleAt(wave), tint, (float)settings.TintAt(wave), (float)settings.EmissionIntensity, invasionScore, remaining, entry, settings);
            if (remaining == 0) __result = new Swarms();
            __state = plan; invasionScore = remaining;
            MelonLogger.Msg($"[Smackabichmob] planned wave={wave} hp={plan.Hp:F0} road={best} tiles={length} budget={plan.Original} remaining={remaining}");
            return remaining != 0;
        }
        catch (Exception ex) { MelonLogger.Warning($"[Smackabichmob] native fallback: {ex.Message}"); return true; }
    }
    private static void Postfix(EnemySwarmService __instance, ref Swarms __result, Plan? __state)
    {
        if (__state == null || __result == null) return;
        for (int i = __result.Count - 1; i >= 0; i--) if (__result[i].Item1.CharacterId == Id) __result.RemoveAt(i);
        __result.Insert(0, __state.Entry);
        __instance.lastInvasionScoreAsked = __state.Original;
        if (__state.Remaining == 0) __instance.lastInvasionScoreLost = 0;
        Pending = __state;
        RunProfileTracker.BossApplied(__state.Settings);
    }
}

// Native spawn-position skills can override the allocation's path indices.
// Correct the actual FW02 spawn request, preserving native path RNG consumption
// and keeping the spawn dot at the selected road's entrance.
[HarmonyPatch(typeof(EntityManager), nameof(EntityManager.SpawnCharacter))]
internal static class SmackabichmobRoadPatch
{
    private static void Prefix(string characterId, ref TilePath path, ref float dotIndex,
        GameEntity parentEntity, bool isEnemy)
    {
        var plan = SmackabichmobPatch.Pending;
        if (plan == null || characterId != SmackabichmobPatch.Id || !isEnemy ||
            parentEntity != null || Services.GameRoundService?.RoundIndex + 1 != plan.Wave) return;
        try
        {
            var (index, length) = SmackabichmobPatch.LongestEligibleRoad(plan.Entry.Item1);
            var paths = MonoSingleton<PathsManager>.Instance?.Paths;
            if (index < 0 || paths == null || length <= 0)
                throw new InvalidOperationException("No eligible boss road at spawn.");
            var selected = paths[index];
            int originalLength = path?.Tiles?.Count ?? -1;
            bool changed = path == null || path.Pointer != selected.Pointer;
            path = selected;
            dotIndex = length;
            MelonLogger.Msg($"[Smackabichmob] spawn road wave={plan.Wave} index={index} tiles={length} nativeTiles={originalLength} corrected={changed} dot={dotIndex}");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[Smackabichmob] spawn road fallback: {ex.Message}");
            RunProfileTracker.Intervention("Smackabichmob road fallback", ex.Message);
        }
    }
}

[HarmonyPatch(typeof(CharacterEntity), nameof(CharacterEntity.Initialize))]
internal static class SmackabichmobCharacterPatch
{
    private static readonly Dictionary<int, UnityEngine.Vector3> OriginalScales = new();
    internal static CharacterEntity? ActiveBoss;
    internal static bool IsBoss(CharacterEntity foe) => ActiveBoss != null && foe.Pointer == ActiveBoss.Pointer;

    private static void Prefix(CharacterEntity __instance)
    {
        if (__instance?.CharacterData?.name != SmackabichmobPatch.Id) return;
        if (IsBoss(__instance)) ActiveBoss = null;
        foreach (var renderer in __instance.Renderers)
        {
            if (renderer == null) continue;
            int id = renderer.GetInstanceID();
            if (OriginalScales.Remove(id, out var original)) renderer.transform.localScale = original;
            SmackabichmobVisuals.Restore(renderer);
        }
    }

    private static void Postfix(CharacterEntity __instance)
    {
        var plan = SmackabichmobPatch.Pending;
        if (plan == null || __instance?.CharacterData?.name != SmackabichmobPatch.Id || !__instance.IsEnemy) return;
        if (Services.GameRoundService?.RoundIndex + 1 != plan.Wave) return;
        SmackabichmobPatch.Pending = null;
        ActiveBoss = __instance;
        try
        {
            var hp = __instance.maxHp;
            if (hp == null) throw new InvalidOperationException("HP value unavailable.");
            float multiplier = 1f + hp.PctModifier / 100f;
            if (multiplier <= 0) throw new InvalidOperationException("Invalid HP multiplier.");
            hp.BaseValue = (float)plan.Hp / multiplier - hp.RawModifier;
            __instance.hp = hp.Value;
            foreach (var renderer in __instance.Renderers)
                if (renderer != null)
                {
                    var original = renderer.transform.localScale;
                    OriginalScales[renderer.GetInstanceID()] = original;
                    renderer.transform.localScale = original * plan.Scale;
                    SmackabichmobVisuals.Apply(renderer, plan.Tint, plan.TintStrength, plan.EmissionIntensity);
                }
            MelonLogger.Msg($"[Smackabichmob] spawned wave={plan.Wave} hp={__instance.MaxHp:F0} scale={plan.Scale:F2}");
        }
        catch (Exception ex) { MelonLogger.Warning($"[Smackabichmob] character adjustment failed: {ex.Message}"); }
    }
}
