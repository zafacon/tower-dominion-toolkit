namespace TowerDominion.Toolkit.Modules;

public sealed record SmackabichmobSettings
{
    public int StartWave { get; init; } = 50;
    public double StartingHp { get; init; } = 250000;
    public double GrowthFactor { get; init; } = Math.Pow(320, 1.0 / 19);
    public double CostPerHp { get; init; } = 328000 * Math.Pow(1.14, 34) / 80000000;
    public double SizeGrowth { get; init; } = .10;
    public double MaxSize { get; init; } = 3;
    public int TerminalWave { get; init; } = 70;
    public double TerminalGrowthFactor { get; init; } = 2.5;
    public double TintRed { get; init; } = .25;
    public double TintGreen { get; init; } = .85;
    public double TintBlue { get; init; } = .12;
    public double InitialTintStrength { get; init; } = .35;
    public double TintGrowth { get; init; } = .035;
    public double EmissionIntensity { get; init; } = .08;
    public double MaxHp { get; init; } = 2000000000;
    public void Validate()
    {
        if (StartWave < 36 || TerminalWave <= StartWave ||
            !double.IsFinite(TerminalGrowthFactor) || TerminalGrowthFactor < 1 || TerminalGrowthFactor > 10 ||
            !double.IsFinite(EmissionIntensity) || EmissionIntensity < 0 || EmissionIntensity > 16 || !Unit(TintRed) || !Unit(TintGreen) || !Unit(TintBlue) || !Unit(InitialTintStrength) || !Unit(TintGrowth) || !double.IsFinite(StartingHp) || StartingHp < 1 ||
            !double.IsFinite(MaxHp) || MaxHp < StartingHp || MaxHp > 2000000000 ||
            !double.IsFinite(GrowthFactor) || GrowthFactor < 1 || GrowthFactor > 3 ||
            !double.IsFinite(CostPerHp) || CostPerHp <= 0 || CostPerHp > 100 ||
            !double.IsFinite(SizeGrowth) || SizeGrowth < 0 || SizeGrowth > 1 ||
            !double.IsFinite(MaxSize) || MaxSize < 1 || MaxSize > 5)
            throw new ArgumentException("Invalid Smackabichmob parameters.");
    }
    private static bool Unit(double value) => double.IsFinite(value) && value >= 0 && value <= 1;
    public double HpAt(int wave) => Math.Min(MaxHp, StartingHp * Math.Pow(GrowthFactor, Math.Max(0, Math.Min(wave, TerminalWave - 1) - StartWave)) * Math.Pow(TerminalGrowthFactor, Math.Max(0, wave - TerminalWave + 1)));
    public double TintAt(int wave) => Math.Min(1, InitialTintStrength + TintGrowth * Math.Max(0, wave - StartWave));
    public double ScaleAt(int wave) => Math.Min(MaxSize, 1 + SizeGrowth * Math.Max(0, wave - StartWave));
    public int RemainingBudget(int wave, int budget) => (int)Math.Max(0, budget - Math.Ceiling(HpAt(wave) * CostPerHp));
}
