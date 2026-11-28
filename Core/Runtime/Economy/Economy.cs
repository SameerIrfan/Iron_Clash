using System;
using System.Collections.Generic;

namespace IronClash.Core.Economy
{
    public enum Currency { Coins, SpecialCash, MetalScraps, PowerCells, GearComponents, WeaponCores }

    public enum TransactionResult { Applied, AlreadyApplied, Insufficient, Invalid }

    /// <summary>
    /// A change to a player's balances. Every transaction has a unique id; applying the same id twice
    /// does nothing, which is what stops duplicated rewards from retries or replays (GDD 19).
    /// </summary>
    [Serializable]
    public sealed class Transaction
    {
        public string Id;
        public string Reason;
        public Dictionary<Currency, long> Deltas = new Dictionary<Currency, long>();

        public static Transaction Grant(string id, Currency c, long amount, string reason) =>
            new Transaction { Id = id, Reason = reason, Deltas = { [c] = amount } };

        public static Transaction Spend(string id, Currency c, long amount, string reason) =>
            new Transaction { Id = id, Reason = reason, Deltas = { [c] = -amount } };
    }

    /// <summary>Server-side balances. The phone never edits these directly.</summary>
    public sealed class Wallet
    {
        readonly Dictionary<Currency, long> _balances = new Dictionary<Currency, long>();
        readonly HashSet<string> _applied = new HashSet<string>();
        public readonly List<Transaction> Log = new List<Transaction>();

        public long Get(Currency c) => _balances.TryGetValue(c, out var v) ? v : 0;

        public bool HasApplied(string transactionId) => _applied.Contains(transactionId);

        public TransactionResult Apply(Transaction tx)
        {
            if (tx == null || string.IsNullOrEmpty(tx.Id) || tx.Deltas.Count == 0) return TransactionResult.Invalid;
            if (_applied.Contains(tx.Id)) return TransactionResult.AlreadyApplied;
            foreach (var d in tx.Deltas)
                if (Get(d.Key) + d.Value < 0) return TransactionResult.Insufficient;
            foreach (var d in tx.Deltas)
                _balances[d.Key] = Get(d.Key) + d.Value;
            _applied.Add(tx.Id);
            Log.Add(tx);
            return TransactionResult.Applied;
        }
    }

    public enum MatchMode { QuickMatch, Ranked, Practice, Friendly, BotBackfill }

    public enum FinalBlowRating { None, Missed, Good, Excellent, Perfect }

    public static class MatchRewards
    {
        /// <summary>Friendly matches pay a small amount, capped per day so friends cannot farm each other.</summary>
        public const int FriendlyCoinsPerMatch = 20;
        public const int FriendlyRewardedMatchesPerDay = 5;

        /// <summary>
        /// Coins for a finished match. Bot backfill pays 60%, practice pays nothing.
        /// A perfect Final Blow adds a bonus; it never changes the match result (GDD 10.3).
        /// </summary>
        public static long Coins(MatchMode mode, bool won, bool draw, FinalBlowRating finalBlow, int friendlyMatchesRewardedToday = 0)
        {
            switch (mode)
            {
                case MatchMode.Practice: return 0;
                case MatchMode.Friendly:
                    return friendlyMatchesRewardedToday < FriendlyRewardedMatchesPerDay ? FriendlyCoinsPerMatch : 0;
            }
            long baseCoins = won ? 120 : (draw ? 70 : 40);
            long bonus = finalBlow switch
            {
                FinalBlowRating.Good => 10,
                FinalBlowRating.Excellent => 25,
                FinalBlowRating.Perfect => 50,
                _ => 0
            };
            long total = baseCoins + bonus;
            if (mode == MatchMode.BotBackfill) total = (long)Math.Round(total * 0.6);
            return total;
        }

        public static long Xp(MatchMode mode, bool won) => mode == MatchMode.Practice ? 5 : (won ? 30 : 15);

        /// <summary>Friendly and practice matches never cause persistent damage.</summary>
        public static bool AppliesPersistentDamage(MatchMode mode) =>
            mode == MatchMode.QuickMatch || mode == MatchMode.Ranked || mode == MatchMode.BotBackfill;

        public static bool ChangesRank(MatchMode mode) => mode == MatchMode.Ranked;
    }
}
