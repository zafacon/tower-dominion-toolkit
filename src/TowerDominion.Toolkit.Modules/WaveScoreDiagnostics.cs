namespace TowerDominion.Toolkit.Modules;

// S1 estimator: deterministic split population plus observed per-type durability.
// Dynamic summons and unseen types prevent a verified full-wave denominator.
public sealed class WaveScoreDiagnostics
{
    private readonly Dictionary<string, long> expected = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long Count, double Durability)> observed = new(StringComparer.Ordinal);
    public bool AllocationKnown { get; private set; }
    public IReadOnlyDictionary<string, long> Expected => expected;

    public void Reset()
    {
        expected.Clear();
        observed.Clear();
        AllocationKnown = false;
    }

    public void Allocate(IEnumerable<KeyValuePair<string, int>> primary)
    {
        expected.Clear();
        foreach (var p in primary) if (p.Value > 0) Expand(p.Key, p.Value);
        AllocationKnown = true;
    }

    private void Expand(string id, long count)
    {
        expected[id] = expected.GetValueOrDefault(id) + count;
        // Native death-spawn counts confirmed by catalog and live lineage totals.
        var (child, n) = id switch
        {
            "FE04" => ("F12", 6),
            "F12" => ("F22", 3),
            "F22" => ("F05", 3),
            "F05" => ("F01", 3),
            _ => ("", 0)
        };
        if (n > 0) Expand(child, count * n);
    }

    public void Observe(string id, double durability)
    {
        if (!double.IsFinite(durability) || durability <= 0) return;
        var old = observed.GetValueOrDefault(id);
        observed[id] = (old.Count + 1, old.Durability + durability);
    }

    public double Realized => observed.Values.Sum(x => x.Durability);
    public bool DynamicPopulation => expected.ContainsKey("F11") || expected.ContainsKey("F13") ||
        observed.Any(p => !expected.ContainsKey(p.Key) || p.Value.Count > expected[p.Key]);
    public bool PopulationMatches => AllocationKnown && expected.All(p => observed.GetValueOrDefault(p.Key).Count == p.Value)
        && observed.All(p => expected.ContainsKey(p.Key));

    public double? Projected(Func<string, double?>? unseen = null)
    {
        if (!AllocationKnown || expected.Count == 0) return null;
        double result = 0;
        foreach (var p in expected)
        {
            var sample = observed.GetValueOrDefault(p.Key);
            double? unit = sample.Count > 0 ? sample.Durability / sample.Count : unseen?.Invoke(p.Key);
            if (unit is not double value || !double.IsFinite(value) || value <= 0) return null;
            result += p.Value * value;
        }
        return result;
    }

    // All realized capacity counts, including summons. Estimate only missing
    // deterministic population, so already spawned extras are not double counted.
    public double? ExpectedDurability()
    {
        if (!AllocationKnown || expected.Count == 0) return null;
        double result = Realized;
        foreach (var p in expected)
        {
            var sample = observed.GetValueOrDefault(p.Key);
            long missing = Math.Max(0, p.Value - sample.Count);
            if (missing == 0) continue;
            if (sample.Count == 0) return null;
            result += missing * (sample.Durability / sample.Count);
        }
        return double.IsFinite(result) && result > 0 ? result : null;
    }

    public string PopulationReport() => string.Join(", ", expected.Keys.Union(observed.Keys).OrderBy(x => x, StringComparer.Ordinal)
        .Select(id => $"{id}:{observed.GetValueOrDefault(id).Count}/{expected.GetValueOrDefault(id)}"));
}
