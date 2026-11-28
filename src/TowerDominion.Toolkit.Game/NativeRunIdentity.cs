using HarmonyLib;
using Il2CppNvizzio.Game.Services;
using Il2CppNvizzio.Game.Services.Utils;
using Il2CppNvizzio.Game.Utils;
using MelonLoader;
using TowerDominion.Toolkit.Rng;

namespace TowerDominion.Toolkit.Game;

// ProgressSaveData receives the actual return value of GenerateSeeds. The
// RandomService static display string can lag behind it across native starts.
internal static class NativeRunIdentity
{
    internal static bool Starting { get; private set; }
    private static int? capturedSeed;
    internal static string? GameId => Services.ProgressDataService?.ProgressSaveData?.EncodedSeed;
    internal static void Begin() { Starting = true; capturedSeed = null; ToolkitMod.CorrectiveRng?.Clear(); }
    internal static void End() => Starting = false;
    internal static void Clear() { Starting = false; capturedSeed = null; }
    internal static void ObserveSeed(int seed) { if (Starting) capturedSeed = seed; }

    internal static void ObserveRoot()
    {
        var lifecycle = ToolkitMod.CorrectiveRng;
        if (lifecycle == null) return;
        try
        {
            string? id = GameId;
            if (string.IsNullOrWhiteSpace(id)) return;
            if (lifecycle.EncodedGameId == id && lifecycle.Phase != CorrectiveRngLifecyclePhase.Detached) return;
            // Do not silently replace a manager that has already consumed streams.
            if (lifecycle.Phase == CorrectiveRngLifecyclePhase.Attached)
            {
                lifecycle.BlockActivation();
                MelonLogger.Warning("[Toolkit RNG] Native identity changed after attachment; corrective activation blocked.");
                return;
            }
            int decoded = CustomTextNumberConverter.DecodeStringToInt(id);
            if (capturedSeed is int actual && actual != decoded)
            {
                lifecycle.Clear();
                MelonLogger.Warning($"[Toolkit RNG] Native seed disagrees with GAME ID {id}; corrective RNG remains detached.");
                return;
            }
            lifecycle.ObserveRoot(id, decoded);
            MelonLogger.Msg($"[Toolkit RNG] Root observed; corrective RNG not attached. GAME ID={id}, root=0x{NativeRunSeed.ToRootSeed(decoded):X8}.");
        }
        catch (Exception ex)
        {
            lifecycle.Clear();
            MelonLogger.Warning("[Toolkit RNG] Root observation failed; corrective RNG remains detached: " + ex.Message);
        }
    }
}

[HarmonyPatch(typeof(RandomService), nameof(RandomService.SetSeed))]
internal static class NativeRunNumericSeedPatch
{
    private static void Postfix(int __0) => NativeRunIdentity.ObserveSeed(__0);
}
