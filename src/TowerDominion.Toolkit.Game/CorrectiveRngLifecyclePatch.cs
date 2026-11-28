using HarmonyLib;
using Il2CppNvizzio.Core.SaveManager;
using Il2CppNvizzio.Game.Services;
using Il2CppNvizzio.Game.Services.Threats;
using Il2CppNvizzio.Game.Services.Utils;
using Il2CppNvizzio.Game.Utils;
using Il2CppNvizzio.Game.GamePlay.Zones;
using Il2CppNvizzio.Game.GamePlay.Contexts;
using MelonLoader;
using TowerDominion.Toolkit.Rng;

namespace TowerDominion.Toolkit.Game;

/// <summary>
/// Observes the native run identity after StartNewGame has finalized ProgressSaveData.
/// Observation is deliberately non-attaching: it consumes no corrective RNG.
/// </summary>
[HarmonyPatch(typeof(GameRoundService), nameof(GameRoundService.StartNewGame))]
internal static class CorrectiveRngRunRootPatch
{
    private static void Prefix(int startingRoundIndex)
    {
        CorrectiveNeutralPlacement.Complete();
        CorrectiveNeutralPlacement.ResetPersistence();
        NativeRunIdentity.Begin();
        SeedGenerationPatch.Prepare(startingRoundIndex);
    }
    private static void Postfix(int startingRoundIndex)
    {
        NativeRunIdentity.End();
        SeedGenerationPatch.FinalizeStart(startingRoundIndex);
        NativeRunIdentity.ObserveRoot();
    }

}

/// <summary>Immediately invalidates corrective state when native progress is cleaned.</summary>
[HarmonyPatch(typeof(ProgressDataService), nameof(ProgressDataService.Clean))]
internal static class CorrectiveRngProgressCleanPatch
{
    private static void Prefix()
    {
        CorrectiveNeutralPlacement.Complete();
        CorrectiveNeutralPlacement.ResetPersistence();
        NativeRunIdentity.Clear();
        // This existing native hook also signals the end of gameplay UI lifetime.
        // Independent of whether corrective RNG is enabled or attached.
        if (ToolkitMod.SavedChallenges?.RunActive == true)
            ChallengeHudOverlay.TeardownStarted = true;

        CorrectiveRngLifecycle? lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle is null || lifecycle.Phase == CorrectiveRngLifecyclePhase.Detached)
            return;

        lifecycle.Clear();
        MelonLogger.Msg("[Toolkit RNG] Native progress clean observed; corrective RNG session cleared.");
    }
}

[HarmonyPatch(typeof(RandomService), nameof(RandomService.RestoreSavedSeeds))]
internal static class CorrectiveRngLoadedRunAttachmentPatch
{
    private static void Postfix()
    {
        CorrectiveRngLifecycle? lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle is null) return;
        // The load path explicitly restores the native encoded seed before its streams.
        NativeRunIdentity.ObserveRoot();
        if (lifecycle.Phase != CorrectiveRngLifecyclePhase.RootObserved) return;

        try
        {
            var coordinator = new CorrectiveRngAttachmentCoordinator(
                lifecycle,
                new FileCorrectiveRngPersistenceStore());
            CorrectiveRngAttachmentResult result =
                coordinator.Attach(CorrectiveRngGamePersistencePaths.Resolve());

            switch (result.Status)
            {
                case CorrectiveRngAttachmentStatus.LegacyAttached:
                    MelonLogger.Msg("[Toolkit RNG] Loaded legacy run attached with pristine corrective streams; no persistence written.");
                    break;
                case CorrectiveRngAttachmentStatus.CorrectiveRestored:
                    MelonLogger.Msg("[Toolkit RNG] Corrective RNG snapshot restored and attached.");
                    if (result.Detail != null) MelonLogger.Msg($"[Toolkit RNG] {result.Detail}");
                    break;
                default:
                    MelonLogger.Warning(
                        $"[Toolkit RNG] Corrective RNG attachment blocked ({result.Status}): {result.Detail}");
                    break;
            }
        }
        catch (Exception exception)
        {
            lifecycle.BlockActivation();
            MelonLogger.Warning(
                $"[Toolkit RNG] Loaded-run attachment failed; corrective RNG remains unavailable: {exception.Message}");
        }
    }
}


[HarmonyPatch(typeof(SaveSystem), "SaveToStorage", typeof(string), typeof(string))]
internal static class CorrectiveRngNativeSavePersistencePatch
{
    private static void Postfix(string __1)
    {
        if (!string.Equals(__1, "Progress.gd", StringComparison.OrdinalIgnoreCase))
            return;

        CorrectiveRngLifecycle? lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle is null || lifecycle.Phase != CorrectiveRngLifecyclePhase.Attached)
            return;

        // The native write may complete asynchronously. The stable-checkpoint
        // observer handles both initial creation and subsequent generations.
        CorrectiveNeutralPlacement.RequestPersistence();
    }
}

// Native position selection uses two RangeInt objects, each [-2, 2].
// Supply the committed global cell relative to the native zone center.
[HarmonyPatch(typeof(RandomService), nameof(RandomService.Range), typeof(RandomType), typeof(NvizzioRangeInt))]
internal static class CorrectiveNeutralPositionRangePatch
{
    private static bool Prefix(RandomType __0, NvizzioRangeInt __1, ref int __result)
    {
        if (__0 != RandomType.Zone || CorrectiveNeutralPlacement.NativeSpawnDepth <= 0 ||
            !CorrectiveNeutralPlacement.HasValidatedTile || __1 == null ||
            __1.Min != -2 || __1.Max != 2) return true;
        try
        {
            if (CorrectiveNeutralPlacement.PositionComponent >= 2)
            {
                CorrectiveNeutralPlacement.FallBackToNative("Native rejected corrective position; resume native selection");
                return true;
            }
            var tile = CorrectiveNeutralPlacement.ResolveCommittedTile();
            var basement = CorrectiveNeutralPlacement.PlacementBasement;
            if (tile == null || basement?.ZonePos == null)
            {
                CorrectiveNeutralPlacement.FallBackToNative("Committed position unavailable before native selection");
                return true;
            }
            var center = new Il2CppNvizzio.Game.GamePlay.Zones.Coordinates.NormalizedTilePos(0, 0, basement.ZonePos).ConvertToGlobalizedTilePos();
            var target = tile.GlobalizedTilePos;
            int x = target.X - center.X, y = target.Y - center.Y;
            if (x < -2 || x > 2 || y < -2 || y > 2)
            {
                CorrectiveNeutralPlacement.FallBackToNative("Committed position outside native zone bounds");
                return true;
            }
            __result = CorrectiveNeutralPlacement.PositionComponent++ == 0 ? x : y;
            if (CorrectiveNeutralPlacement.PositionComponent == 2)
                MelonLogger.Msg($"[Toolkit RNG] Corrective native position supplied: ({x},{y}) seed={NeutralPreviewProbe.ZoneSeed}");
            return false;
        }
        catch (Exception ex)
        {
            CorrectiveNeutralPlacement.FallBackToNative(ex.Message);
            return true;
        }
    }
}

[HarmonyPatch(typeof(RandomService), nameof(RandomService.Range), typeof(RandomType), typeof(int), typeof(int))]
internal static class CorrectiveNeutralRangePatch
{
    private static bool Prefix(RandomType __0, int __1, int __2, ref int __result)
    {
        RandomType randomType = __0;
        int min = __1;
        int max = __2;
        if (randomType != RandomType.Zone || CorrectiveNeutralPlacement.NativeSpawnDepth <= 0 ||
            !CorrectiveNeutralPlacement.HasValidatedTile || CorrectiveNeutralPlacement.PositionComponent != 2)
            return true;

        if (min == 0 && !CorrectiveNeutralPlacement.IdentityReturnedToNative &&
            CorrectiveNeutralPlacement.IdentityIndex is int identity && max >= identity)
        {
            CorrectiveNeutralPlacement.IdentityReturnedToNative = true;
            __result = identity;
            return false;
        }

        if (min == 0 && max == 3 &&
            CorrectiveNeutralPlacement.IdentityReturnedToNative &&
            CorrectiveNeutralPlacement.OrientationIndex is int orientation)
        {
            __result = orientation;
            return false;
        }

        return true;
    }
}


[HarmonyPatch(typeof(ZoneManager), nameof(ZoneManager.IsNeutralBuildingToPlace))]
internal static class CorrectiveNeutralExistenceScopePatch
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(out bool __state)
    {
        __state = CorrectiveNeutralPlacement.ExistenceRoll is not null;
        if (__state) CorrectiveNeutralPlacement.ExistenceNativeDepth++;
    }

    private static void Postfix(bool __result, bool __state)
    {
        if (!__state) return;
        CorrectiveNeutralPlacement.RequestPersistence();
        if (!__result) CorrectiveNeutralPlacement.Complete();
    }

    private static Exception? Finalizer(Exception? __exception, bool __state)
    {
        if (__state) CorrectiveNeutralPlacement.ExistenceNativeDepth--;
        return __exception;
    }
}

[HarmonyPatch(typeof(RandomService), nameof(RandomService.Range), typeof(RandomType), typeof(float), typeof(float))]
internal static class CorrectiveNeutralExistenceRangePatch
{
    private static bool Prefix(RandomType __0, float __1, float __2, ref float __result)
    {
        if (__0 != RandomType.Zone || CorrectiveNeutralPlacement.ExistenceNativeDepth <= 0 ||
            CorrectiveNeutralPlacement.ExistenceRoll is not float roll)
            return true;

        __result = Math.Clamp(roll, __1, __2);
        return false;
    }
}


// Native IsNeutralBuildingToPlace calls this RangeFloat overload directly.
// Returning the cached roll preserves its native odds update and avoids a
// separate native RNG draw, including when the predicted result is negative.
[HarmonyPatch(typeof(RandomService), nameof(RandomService.Range), typeof(RandomType), typeof(RangeFloat))]
internal static class CorrectiveNeutralExistenceRangeObjectPatch
{
    private static bool Prefix(RandomType __0, ref float __result)
    {
        if (__0 != RandomType.Zone || CorrectiveNeutralPlacement.ExistenceNativeDepth <= 0 ||
            CorrectiveNeutralPlacement.ExistenceRoll is not float roll)
            return true;

        __result = Math.Clamp(roll, 0f, 100f);
        MelonLogger.Msg($"[Toolkit RNG] Corrective existence roll supplied: {__result:F4}");
        return false;
    }
}

[HarmonyPatch(typeof(PlaceTheNewZoneContext), nameof(PlaceTheNewZoneContext.CancelZonePlacement))]
internal static class CorrectiveNeutralCancelPatch
{
    private static void Postfix()
    {
        NeutralPreviewProbe.DestroyVisualPreview();
        CorrectiveNeutralPlacement.Complete();
        NeutralPreviewProbe.Pending = null;
    }
}

[HarmonyPatch(typeof(PlaceTheNewZoneContext), nameof(PlaceTheNewZoneContext.Stop))]
internal static class CorrectiveNeutralStopPatch
{
    private static void Postfix()
    {
        NeutralPreviewProbe.DestroyVisualPreview();
        CorrectiveNeutralPlacement.Complete();
        NeutralPreviewProbe.Pending = null;
    }
}
