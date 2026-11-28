namespace TowerDominion.Toolkit.Modules;

public static class FoeStatsMath
{
    public static string Family(string id) => id switch
    {
        "F06" or "F17" => "medacris",
        _ => id
    };
    public const string UnattributedMucos = "mucos-unattributed";
    public static string MucosRoot(string id, bool descendant, string? parentRoot) =>
        !descendant ? id : parentRoot ?? UnattributedMucos;
    public static int MucosTier(string id) => id switch
    {
        "F01" => 1,
        "F05" => 2,
        "F22" => 3,
        "F12" => 4,
        "FE04" => 5,
        _ => 0
    };
    public static bool IsMucosSplit(string child, string? parent) =>
        parent != null && MucosTier(child) > 0 && MucosTier(parent) > MucosTier(child);
    public static bool IsMucosDescendant(bool knownSplit, bool allocationKnown, int allocated, int primarySeen) =>
        knownSplit || (allocationKnown && primarySeen >= allocated);
    public static double ActualDamage(double before, double after) =>
        double.IsFinite(before) && double.IsFinite(after) ? Math.Max(0, before - Math.Max(0, after)) : 0;
    public static double DepletedPercent(double capacity, double remaining) =>
        capacity > 0 ? Math.Clamp(100 * (1 - remaining / capacity), 0, 100) : 0;
}
