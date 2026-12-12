using IronClash.Core.Data;

namespace IronClash.Client
{
    /// <summary>
    /// Player-facing words for each weapon's trait (<see cref="WeaponEffect"/>): a short name, and a one-line rule with
    /// the numbers taken from the weapon's own data, so the text never drifts from the rules in the shared simulation.
    /// </summary>
    public static class WeaponTraits
    {
        static string Key(WeaponEffect e) => "trait." + e.ToString().ToLowerInvariant();

        /// <summary>"Wall Slam", "Drain"... or empty for a weapon without a trait.</summary>
        public static string Name(WeaponDef w) => w.Effect == WeaponEffect.None ? "" : UI.L.T(Key(w.Effect));

        /// <summary>The base weapon line: "Piston Ram (Wall Slam)".</summary>
        public static string WithTrait(WeaponDef w) => w.Effect == WeaponEffect.None ? w.Name : w.Name + " (" + Name(w) + ")";

        /// <summary>What the trait does, e.g. "Wall Slam: a robot rammed into a wall takes 25% of the hit again."</summary>
        /// <param name="scale">The weapon's effect scale: add-on weapons use theirs at SimConstants.AddOnWeaponDamage
        /// (the gyro is the blade's own weight, so it is never scaled).</param>
        public static string Rule(WeaponDef w, float scale = 1f)
        {
            if (w.Effect == WeaponEffect.None) return "";
            float v = w.EffectStrength * (w.Effect == WeaponEffect.Gyro ? 1f : scale);
            string arg = w.Effect switch
            {
                WeaponEffect.Stun or WeaponEffect.Expose or WeaponEffect.Unbalance => v.ToString("0.#"),
                WeaponEffect.Burn or WeaponEffect.Drain => v.ToString("0"),
                WeaponEffect.Interrupt => "",
                _ => UnityEngine.Mathf.RoundToInt(v * 100f).ToString(),
            };
            return UI.L.T(Key(w.Effect) + ".rule", arg);
        }
    }
}
