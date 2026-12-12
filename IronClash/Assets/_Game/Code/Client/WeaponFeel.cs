using IronClash.Core.Data;

namespace IronClash.Client
{
    /// <summary>
    /// How each weapon feels to be hit by: its own sounds (all mixed from real recordings by
    /// ArtSource/audio/build_audio.py), how hard the camera shakes and kicks, how long the picture holds on the hit,
    /// and how strong the phone's buzz is. The look of each hit is <see cref="Fx.WeaponHit"/>; the finishing move is
    /// <see cref="Finisher"/>. Presentation only: damage and the rules stay in the shared simulation.
    /// </summary>
    public sealed class WeaponFeel
    {
        /// <summary>The hit (burst weapons) or the edge biting armour, played every few ticks (continuous weapons).</summary>
        public string Hit;
        /// <summary>Firing: the mechanism's own action (burst weapons) or a loop that runs while it fires (continuous).</summary>
        public string Fire;
        public bool Loops;
        public float Shake, HitStop, Kick, Buzz;

        public static WeaponFeel Of(WeaponType w) => w switch
        {
            WeaponType.SledgeHammer => new WeaponFeel { Hit = "hammer_hit", Fire = "swing_hammer", Shake = 0.32f, HitStop = 0.1f, Kick = 1f, Buzz = 1f },
            WeaponType.Rammer => new WeaponFeel { Hit = "ram_hit", Fire = "swing_ram", Shake = 0.24f, HitStop = 0.08f, Kick = 0.85f, Buzz = 0.9f },
            WeaponType.Wedge => new WeaponFeel { Hit = "wedge_hit", Fire = "swing_wedge", Shake = 0.18f, HitStop = 0.06f, Kick = 0.6f, Buzz = 0.7f },
            WeaponType.SpikeLance => new WeaponFeel { Hit = "lance_hit", Fire = "swing_lance", Shake = 0.14f, HitStop = 0.06f, Kick = 0.55f, Buzz = 0.6f },
            WeaponType.LifterForks => new WeaponFeel { Hit = "forks_hit", Fire = "swing_forks", Shake = 0.18f, HitStop = 0.06f, Kick = 0.6f, Buzz = 0.7f },
            WeaponType.ShockClaws => new WeaponFeel { Hit = "claws_hit", Fire = "charge_shock", Shake = 0.12f, HitStop = 0.05f, Kick = 0.45f, Buzz = 0.6f },
            WeaponType.ElectricShocker => new WeaponFeel { Hit = "shocker_hit", Fire = "charge_shock", Shake = 0.16f, HitStop = 0.06f, Kick = 0.55f, Buzz = 0.7f },
            WeaponType.SawDisc => new WeaponFeel { Hit = "sparks", Fire = "saw_loop", Loops = true, Shake = 0.05f, Kick = 0.1f, Buzz = 0.25f },
            WeaponType.Chainsaw => new WeaponFeel { Hit = "grind_chain", Fire = "chain_loop", Loops = true, Shake = 0.05f, Kick = 0.1f, Buzz = 0.25f },
            WeaponType.SpinningBlade => new WeaponFeel { Hit = "grind_blade", Fire = "blade_loop", Loops = true, Shake = 0.06f, Kick = 0.12f, Buzz = 0.3f },
            WeaponType.Flamethrower => new WeaponFeel { Hit = "flame_hit", Fire = "flame_loop", Loops = true, Shake = 0.02f, Buzz = 0.15f },
            _ => new WeaponFeel { Hit = "hit_heavy", Fire = "swing", Shake = 0.15f, HitStop = 0.05f, Kick = 0.5f, Buzz = 0.6f },
        };
    }
}
