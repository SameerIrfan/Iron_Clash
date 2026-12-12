using System.Collections.Generic;
using IronClash.Core.Data;

namespace IronClash.Core.Economy
{
    /// <summary>
    /// What the shop sells for coins (GDD 17). Everything that changes a fight has a price here in coins, which are earned by
    /// playing: the pay-to-win check (README.md, Appendix F, PayToWinTests) reads this list.
    /// Robot prices follow the economy model's schedule: an Uncommon by day 2, a Rare by day 7, an Epic by day 14.
    /// </summary>
    public static class ShopCatalogue
    {
        /// <summary>The robot every player is given after their first match, so a second one comes within ten minutes.</summary>
        public const string FirstMatchRobot = "striker_dart";

        public static float FeaturedDiscount { get; internal set; } = 0.25f;

        internal static readonly long[] RobotPrices = { 800, 1500, 3500, 6000, 12000, 24000 };

        internal static long ShieldPrice = 500, WeaponPrice = 600, HeavyWeaponPrice = 800;

        public static long RobotPrice(RobotDef r) => RobotPrices[(int)r.Tier];

        /// <summary>A Common add-on. Higher tiers are not sold: they are fused.</summary>
        public static long AddOnPrice(AddOnDef d) => d.Kind == AddOnKind.Shield ? ShieldPrice : d.Weapon.Class == WeaponClass.Heavy ? HeavyWeaponPrice : WeaponPrice;

        public static IReadOnlyList<(Currency material, long amount, long coins)> Materials => MaterialPacks;

        internal static readonly (Currency material, long amount, long coins)[] MaterialPacks =
        {
            (Currency.MetalScraps, 20L, 300L),
            (Currency.PowerCells, 5L, 400L),
            (Currency.GearComponents, 3L, 600L),
            (Currency.WeaponCores, 1L, 800L),
        };

        /// <summary>Coins for this much of a material at shop prices (whole packs), or -1 when it is not sold for coins.</summary>
        public static long MaterialCoins(Currency material, long amount)
        {
            foreach (var m in Materials)
                if (m.material == material) return (amount + m.amount - 1) / m.amount * m.coins;
            return -1;
        }
    }
}
