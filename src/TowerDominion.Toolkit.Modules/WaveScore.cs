using System.Globalization;

namespace TowerDominion.Toolkit.Modules;

// S1 measures effective damage credited up to each spawned entity's initial
// durability. Dynamic summons count once realized; missing types are unknown.
public sealed record WaveScore(int Wave, int? Percent, string Evidence, double? Damage = null, double? Expected = null, string ScoringVersion = "S1")
{
    public const string Version = "S1";
    public static WaveScore Victory(int wave) => new(wave + 1, 0, "native completion");
    public static WaveScore Unavailable(int wave) => new(wave, null, "unavailable");
    public static WaveScore Defeat(int wave, double damage, double? expected)
    {
        // A measured zero does not require a denominator. Missing tracking is
        // represented explicitly by Unavailable rather than a fabricated zero.
        if (damage == 0) return new(wave, 0, "no credited damage", 0, expected);
        if (expected is not double total || !double.IsFinite(total) || total <= 0 ||
            !double.IsFinite(damage) || damage < 0)
            return Unavailable(wave);
        int percent = (int)Math.Clamp(Math.Floor(100 * Math.Min(1, damage / total)), 0, 99);
        return new(wave, percent, "estimated", damage, total);
    }
    public string Display => Wave.ToString(CultureInfo.InvariantCulture) + "." +
        (Percent ?? 0).ToString("D2", CultureInfo.InvariantCulture);
}
