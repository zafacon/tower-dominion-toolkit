using Il2CppNvizzio.Game.Services;
using Il2CppNvizzio.Game.Utils;
using MelonLoader;

namespace TowerDominion.Toolkit.Game;

// Apply at StartNewGame before native seed generation, rather than relying on
// GenerateSeeds interception (native internal calls may bypass Harmony).
internal static class SeedGenerationPatch
{
    private static string? requested;
    private static string? applied;
    private static bool attempted;

    internal static string Normalize(string value)
    {
        if (int.TryParse(value, out int numeric))
            return CustomTextNumberConverter.EncodeIntToString(CustomTextNumberConverter.FormatValue(numeric));
        if (value.Length != 6) throw new ArgumentException("GAME ID must have exactly 6 characters, or be a signed integer.");
        int decoded = CustomTextNumberConverter.DecodeStringToInt(value);
        if (CustomTextNumberConverter.EncodeIntToString(decoded) != value)
            throw new ArgumentException("GAME ID is not canonical.");
        return value;
    }

    internal static string? ValidateRequest(string value)
    {
        try { Normalize(value); return null; }
        catch (Exception ex) { return "Invalid seed: " + ex.Message; }
    }

    internal static void Prepare(int startingRoundIndex)
    {
        requested = null; applied = null; attempted = false;
        // Never override a loaded checkpoint. Native progress owns its seed.
        if (startingRoundIndex != 0) return;
        var progress = Services.ProgressDataService?.ProgressSaveData;
        if (progress == null || ToolkitMod.SeedBridge == null) return;
        requested = ToolkitMod.RequestedSeed;
        if (requested == null) return;
        attempted = true;
        try
        {
            // The native StartNewGame path decodes this field and initializes
            // every native RNG stream from it. No second seed generation.
            string normalized = Normalize(requested);
            progress.EncodedSeed = normalized;
            applied = normalized;
            MelonLogger.Msg($"[Toolkit Seed] Prepared requested={requested} encoded={normalized}");
        }
        catch (Exception ex) { MelonLogger.Warning("[Toolkit Seed] Request not applied: " + ex.Message); }
    }

    internal static void FinalizeStart(int startingRoundIndex)
    {
        if (startingRoundIndex != 0) return;
        string? finalized = NativeRunIdentity.GameId;
        if (string.IsNullOrWhiteSpace(finalized)) return;
        bool matched = applied != null && finalized == applied;
        // Model confirmation is tied to the finalized native progress identity.
        if (attempted && ToolkitMod.SeedBridge is { } bridge)
        {
            bridge.OnSeedGenerated(finalized, _ => matched ? applied! : throw new InvalidOperationException("Native seed override not confirmed."));
            bridge.ObserveEffectiveSeed(finalized);
        }
        RunProfileTracker.SeedGenerated(finalized, matched, requested, applied);
        MelonLogger.Msg($"[Toolkit Seed] Finalized requested={requested ?? "none"} prepared={applied ?? "none"} native={finalized} matched={matched}");
    }
}
