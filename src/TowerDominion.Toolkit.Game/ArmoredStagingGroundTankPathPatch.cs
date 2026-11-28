using HarmonyLib;
using Il2CppNvizzio.Game.GamePlay.GameEntities;
using Il2CppNvizzio.Game.GamePlay.Paths;
using MelonLoader;

namespace TowerDominion.Toolkit.Game;

/// <summary>Use the HQ's native remaining-enemy-HP selector for staging-ground tanks.</summary>
[HarmonyPatch(typeof(EntityManager), nameof(EntityManager.SpawnCharacter))]
internal static class ArmoredStagingGroundTankPathPatch
{
    private const string BuildingDataName = "F201";
    private const string TankEntityType = "F2V_Tank";

    private static void Prefix(EntityManager __instance, string characterId,
        ref TilePath path, float dotIndex, GameEntity parentEntity, bool isEnemy)
    {
        // The F201 effect schedules its tank at the HQ endpoint (dot 0).
        // Preserve other tank sources, non-HQ spawn positions and the native random
        // fallback. The vanilla path roll has already occurred, preserving RNG use.
        if (isEnemy || characterId != TankEntityType || dotIndex != 0f) return;
        try
        {
            if (parentEntity?.TryCast<BuildingEntity>()?.Data?.name != BuildingDataName) return;
            var hq = __instance.GetHQEntity();
            if (hq == null) return;
            var preferredPath = hq.GetPathWithMoreHPs();
            if (preferredPath != null) path = preferredPath;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"Armored Staging Ground tank routing skipped: {ex.Message}");
        }
    }
}
