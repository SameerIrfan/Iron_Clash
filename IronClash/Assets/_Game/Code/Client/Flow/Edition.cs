using IronClash.Core.Economy;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Which kind of build this is. Set by <c>BuildScript</c> through scripting defines, never at run time:
    /// <list type="bullet">
    /// <item><b>Store</b> (no define): what Google Play gets. A new player starts with Bolt, two add-ons and 1,500 coins.</item>
    /// <item><b>Playtest</b> (IRONCLASH_PLAYTEST): the APK handed to friends. No development tools or logs, but a new player
    /// starts rich, so robots, weapons, upgrades and paint can all be bought and tried.</item>
    /// <item><b>Admin</b> (IRONCLASH_ADMIN): the owner's own phone. Everything owned, and the wallet never runs low.</item>
    /// </list>
    /// </summary>
    public static class Edition
    {
#if IRONCLASH_ADMIN
        public static readonly bool AdminBuild = true;
#else
        public static readonly bool AdminBuild = false;
#endif
        /// <summary>The admin wallet and grants: the admin APK, or the store build with developer mode on (DevMode).</summary>
        public static bool Admin => AdminBuild || DevMode.Unlimited;
#if IRONCLASH_PLAYTEST || IRONCLASH_ADMIN
        public static readonly bool Playtest = true;
#else
        public static readonly bool Playtest = false;
#endif

        /// <summary>What a new player starts with in a playtest build (indexed by <see cref="Currency"/>).</summary>
        static readonly long[] PlaytestStart = { 250_000, 5_000, 2_000, 500, 500, 200 };

        /// <summary>The admin wallet is filled back up to this whenever it drops below half.</summary>
        static readonly long[] AdminWallet = { 10_000_000, 1_000_000, 100_000, 100_000, 100_000, 100_000 };

        /// <summary>A new profile's starting balances in a playtest build; leaves the store amounts alone otherwise.</summary>
        public static void StartingWallet(long[] balances)
        {
            if (!Playtest && !Admin) return;
            for (int i = 0; i < balances.Length && i < PlaytestStart.Length; i++) balances[i] = System.Math.Max(balances[i], PlaytestStart[i]);
            TopUp(balances);
        }

        /// <summary>Admin build: refills any currency that has dropped below half of the admin wallet.</summary>
        public static void TopUp(long[] balances)
        {
            if (!Admin) return;
            for (int i = 0; i < balances.Length && i < AdminWallet.Length; i++)
                if (balances[i] < AdminWallet[i] / 2) balances[i] = AdminWallet[i];
        }
    }
}
