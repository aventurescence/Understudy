using Understudy.Managers;

namespace Understudy;

/// <summary>
/// Provides tier-specific data discovered automatically from SpecialShop at startup.
/// No manual updates needed when a new raid tier releases.
/// </summary>
public static class TierConfig
{
    private static TierDiscovery? Discovery;

    /// <summary>Called once at startup to bind the discovery data.</summary>
    public static void Initialize(TierDiscovery tierDiscovery) => Discovery = tierDiscovery;

    // ── Raid Tier ──────────────────────────────────────────────────
    public static string[] RaidNames => Discovery?.RaidNames ?? [];

    // ── Gear Source Classification (item name prefixes) ────────────
    public static string SavageGearPrefix => Discovery?.SavageGearPrefix ?? string.Empty;
    public static string AugmentedTomeGearPrefix => Discovery?.AugmentedTomeGearPrefix ?? string.Empty;
    public static string BaseTomeGearPrefix => Discovery?.BaseTomeGearPrefix ?? string.Empty;

    // ── Miscellany Item Keywords ──────────────────────────────────
    public static string BookKeyword => Discovery?.BookKeyword ?? string.Empty;
    public static string MaterialKeyword => Discovery?.MaterialKeyword ?? string.Empty;
    public static string CofferKeyword => Discovery?.CofferKeyword ?? string.Empty;
    public static string UniversalTomestoneKeyword => Discovery?.UniversalTomestoneKeyword ?? string.Empty;

    // ── Display ───────────────────────────────────────────────────
    public static string CofferDisplayTrim => Discovery?.CofferDisplayTrim ?? string.Empty;

    // ── Food Filtering ──────────────────────────────────────────
    public const uint FoodCategoryId = 46;       // ItemUICategory: Meal (stable across tiers)
    public static uint FoodMinItemLevel => Discovery?.FoodMinItemLevel ?? 690;
}
