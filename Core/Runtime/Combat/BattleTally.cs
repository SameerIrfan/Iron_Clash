using System;
using IronClash.Core.Data;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// Battle statistics (Ideas.md, "Battle statistics"): where a robot's damage came from and where it landed, and where it
    /// was hit. Kept by the simulation for each robot during a fight, and added up over all fights in the player's profile.
    /// Presentation only: it changes nothing in the fight and is not sent over the network.
    /// </summary>
    [Serializable]
    public sealed class BattleTally
    {
        public static readonly int WeaponCount = Enum.GetValues(typeof(WeaponType)).Length;
        public const int ZoneCount = 3;

        /// <summary>Damage dealt with each weapon (by <see cref="WeaponType"/>), a Piston Ram's wall slam included.</summary>
        public float[] ByWeapon = new float[WeaponCount];
        /// <summary>Damage dealt by driving into the opponent, and by the fire a flamethrower left burning.</summary>
        public float Ramming, Burning;
        /// <summary>Damage dealt to the opponent's front, sides and rear (<see cref="HitZone"/> order), and taken on this robot's.</summary>
        public float[] DealtTo = new float[ZoneCount], TakenOn = new float[ZoneCount];
        /// <summary>Damage this robot's shields soaked, and the damage it took from the arena (hazards and their fire).</summary>
        public float Soaked, Hazards;
        /// <summary>Damage taken from the opponent's fire and from being rammed into a wall: it has no side.</summary>
        public float TakenOther;
        /// <summary>Combos landed, and the longest chain.</summary>
        public int Combos, BestCombo;
        /// <summary>Fights added up in this tally (1 for a single fight).</summary>
        public int Fights;

        public float Dealt
        {
            get
            {
                float sum = Ramming + Burning;
                foreach (var d in ByWeapon) sum += d;
                return sum;
            }
        }

        public float Taken
        {
            get
            {
                float sum = Hazards + TakenOther;
                foreach (var d in TakenOn) sum += d;
                return sum;
            }
        }

        /// <summary>Puts right a tally from an older save (fewer weapons then, or missing arrays).</summary>
        public void Fix()
        {
            ByWeapon = Sized(ByWeapon, WeaponCount);
            DealtTo = Sized(DealtTo, ZoneCount);
            TakenOn = Sized(TakenOn, ZoneCount);
        }

        static float[] Sized(float[] a, int n)
        {
            if (a != null && a.Length == n) return a;
            var b = new float[n];
            if (a != null) Array.Copy(a, b, Math.Min(a.Length, n));
            return b;
        }

        /// <summary>Adds a fight's tally to this one.</summary>
        public void Add(BattleTally fight)
        {
            if (fight == null) return;
            Fix();
            fight.Fix();
            for (int i = 0; i < WeaponCount; i++) ByWeapon[i] += fight.ByWeapon[i];
            for (int i = 0; i < ZoneCount; i++) { DealtTo[i] += fight.DealtTo[i]; TakenOn[i] += fight.TakenOn[i]; }
            Ramming += fight.Ramming;
            Burning += fight.Burning;
            Soaked += fight.Soaked;
            Hazards += fight.Hazards;
            TakenOther += fight.TakenOther;
            Combos += fight.Combos;
            BestCombo = Math.Max(BestCombo, fight.BestCombo);
            Fights += Math.Max(1, fight.Fights);
        }

        public BattleTally Clone()
        {
            var c = (BattleTally)MemberwiseClone();
            c.ByWeapon = (float[])ByWeapon.Clone();
            c.DealtTo = (float[])DealtTo.Clone();
            c.TakenOn = (float[])TakenOn.Clone();
            return c;
        }
    }
}
