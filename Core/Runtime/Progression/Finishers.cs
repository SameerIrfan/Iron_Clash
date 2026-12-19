using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Economy;

namespace IronClash.Core.Progression
{
    /// <summary>Which of a weapon's two finishing moves the player wants.</summary>
    public enum FinisherPick { Both, Classic, Second }

    /// <summary>Final Blows the player has landed with one weapon, and the move they picked for it (kept in the profile).</summary>
    [Serializable]
    public sealed class FinisherRecord
    {
        public WeaponType Weapon;
        /// <summary>Final Blows landed with this weapon (Good or better).</summary>
        public int Landed;
        public FinisherPick Pick;
    }

    /// <summary>
    /// The second finishing move (README.md, Appendix A, 7d): every weapon with a finishing move has a second one, earned by
    /// landing <see cref="UnlockAt"/> Final Blows (Good or better) with that weapon in matches that count for mastery. It is
    /// only a show: the Final Blow's rating, pay and result are the same whichever move plays, and nothing here can be bought.
    /// Once both are earned the player picks one, or lets them take turns (the default, so the new move is seen at once).
    /// </summary>
    public static class Finishers
    {
        /// <summary>Final Blows with a weapon that earn its second move.</summary>
        public static int UnlockAt = 5;

        /// <summary>The weapons with finishing moves, in the order the Finishing moves screen shows them.</summary>
        public static readonly IReadOnlyList<WeaponType> Weapons = new[]
        {
            WeaponType.SledgeHammer, WeaponType.SawDisc, WeaponType.ShockClaws, WeaponType.Rammer, WeaponType.SpikeLance, WeaponType.Wedge,
            WeaponType.LifterForks, WeaponType.Flamethrower, WeaponType.Chainsaw, WeaponType.SpinningBlade, WeaponType.ElectricShocker,
        };

        public static bool HasMoves(WeaponType w)
        {
            foreach (var x in Weapons) if (x == w) return true;
            return false;
        }

        /// <summary>The record for a weapon (made when it has none).</summary>
        public static FinisherRecord Of(List<FinisherRecord> records, WeaponType weapon)
        {
            var r = records.Find(x => x.Weapon == weapon);
            if (r != null) return r;
            r = new FinisherRecord { Weapon = weapon };
            records.Add(r);
            return r;
        }

        public static int Landed(List<FinisherRecord> records, WeaponType weapon) => records?.Find(x => x.Weapon == weapon)?.Landed ?? 0;

        public static bool Unlocked(List<FinisherRecord> records, WeaponType weapon) => Landed(records, weapon) >= UnlockAt;

        /// <summary>How many weapons have their second move.</summary>
        public static int UnlockedCount(List<FinisherRecord> records)
        {
            int n = 0;
            foreach (var w in Weapons) if (Unlocked(records, w)) n++;
            return n;
        }

        /// <summary>Counts a Final Blow the player landed. Returns true when it earned the weapon's second move.</summary>
        public static bool Count(List<FinisherRecord> records, WeaponType weapon, FinalBlowRating rating)
        {
            if (rating < FinalBlowRating.Good || !HasMoves(weapon)) return false; // a miss is only a tap
            var r = Of(records, weapon);
            if (r.Landed < int.MaxValue) r.Landed++;
            return r.Landed == UnlockAt;
        }

        /// <summary>
        /// The move to play for the player's next Final Blow with a weapon: 0 the first move, 1 the second. Taking turns
        /// plays the new move first. Call it before <see cref="Count"/> counts that Final Blow.
        /// </summary>
        public static int Variant(List<FinisherRecord> records, WeaponType weapon)
        {
            var r = records?.Find(x => x.Weapon == weapon);
            if (r == null || r.Landed < UnlockAt) return 0;
            return r.Pick switch
            {
                FinisherPick.Classic => 0,
                FinisherPick.Second => 1,
                _ => (r.Landed - UnlockAt) % 2 == 0 ? 1 : 0,
            };
        }

        /// <summary>A bot's move, the same on every screen for the same match: either, so players see what there is to earn.</summary>
        public static int BotVariant(int seed, WeaponType weapon) => HasMoves(weapon) ? (int)(((uint)seed * 2654435761u + (uint)weapon * 40503u) >> 16) & 1 : 0;

        /// <summary>Sets the player's pick for a weapon (only once its second move is earned). Returns whether it changed.</summary>
        public static bool Choose(List<FinisherRecord> records, WeaponType weapon, FinisherPick pick)
        {
            if (!Unlocked(records, weapon)) return false;
            var r = Of(records, weapon);
            if (r.Pick == pick) return false;
            r.Pick = pick;
            return true;
        }

        /// <summary>Puts an edited or old save right: unknown weapons and duplicates dropped, numbers in range. Returns how many were wrong.</summary>
        public static int Clean(List<FinisherRecord> records)
        {
            int wrong = records.RemoveAll(r => r == null || !HasMoves(r.Weapon));
            var seen = new HashSet<WeaponType>();
            wrong += records.RemoveAll(r => !seen.Add(r.Weapon));
            foreach (var r in records)
            {
                if (r.Landed < 0) { r.Landed = 0; wrong++; }
                if (!Enum.IsDefined(typeof(FinisherPick), r.Pick)) { r.Pick = FinisherPick.Both; wrong++; }
            }
            return wrong;
        }
    }
}
