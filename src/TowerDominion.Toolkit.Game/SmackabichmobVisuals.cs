using MelonLoader;
using UnityEngine;

namespace TowerDominion.Toolkit.Game;

internal static class SmackabichmobVisuals
{
    private const string EmissiveMap = "_EmissiveMap";
    private const string EmissionColor = "_EmissionColor";
    private sealed record Override(Renderer Renderer, Texture? Original, Color Color);
    private static readonly Dictionary<int, Override> Overrides = new();

    internal static void Restore(Renderer renderer)
    {
        if (!Overrides.Remove(renderer.GetInstanceID(), out var old)) return;
        var material = renderer.material;
        if (material == null) return;
        material.SetTexture(EmissiveMap, old.Original);
        material.SetColor(EmissionColor, old.Color);
    }

    internal static void CollectDestroyed()
    {
        if (Overrides.Count == 0) return;
        foreach (var pair in Overrides.ToArray())
            if (pair.Value.Renderer == null) Overrides.Remove(pair.Key);
    }

    internal static void Apply(Renderer renderer, Color tint, float strength, float intensity)
    {
        if (strength <= 0 || intensity <= 0) return;
        try
        {
            var material = renderer.material;
            if (material == null || !material.HasProperty(EmissiveMap) || !material.HasProperty(EmissionColor)) return;
            var original = new Override(renderer, material.GetTexture(EmissiveMap), material.GetColor(EmissionColor));
            Overrides[renderer.GetInstanceID()] = original;
            // Diagnostic uniform emission; preserve native base and animation maps.
            var emission = new Color(tint.r * strength * intensity, tint.g * strength * intensity, tint.b * strength * intensity, 1);
            material.SetTexture(EmissiveMap, Texture2D.whiteTexture);
            material.SetColor(EmissionColor, emission);
            MelonLogger.Msg($"[Smackabichmob] emission={material.GetColor(EmissionColor)} map={material.GetTexture(EmissiveMap)?.name} material={material.name}");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[Smackabichmob] emission fallback: {ex.Message}");
            try { Restore(renderer); } catch (Exception restore) { MelonLogger.Warning($"[Smackabichmob] emission restore: {restore.Message}"); }
        }
    }
}
