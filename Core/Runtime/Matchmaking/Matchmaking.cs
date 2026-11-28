using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Progression;

namespace IronClash.Core.Matchmaking
{
    /// <summary>
    /// Single number describing how strong a loadout is, used to keep new players away from heavily
    /// upgraded opponents (GDD 9.1). Includes condition, because a damaged robot is weaker.
    /// </summary>
    public static class PowerRating
    {
        /// <summary>The robot (with its base weapon, which levels with the robot) plus its fitted add-ons.</summary>
        public static int Of(RobotInstance robot, params AddOnInstance[] addOns)
        {
            var s = Upgrades.EffectiveStats(robot.Def, robot.Level);
            float effectiveHp = s.Health * robot.Condition * (1f + s.Armour / 100f);
            float mobility = s.Speed * 40f + s.Acceleration * 10f;
            float equipment = WeaponScore(GameData.BaseWeapon(robot.Def), robot.Level);
            if (addOns != null)
                foreach (var a in addOns)
                {
                    if (a == null) continue;
                    var d = a.Def;
                    equipment += d.Kind == AddOnKind.Weapon
                        ? WeaponScore(d.Weapon, a.Level) * 0.6f
                        : d.Shield.Health * d.Shield.Absorb * Upgrades.WeaponDamageMultiplier(a.Level) * 0.25f;
                }
            return (int)MathF.Round(effectiveHp * 0.5f + mobility + s.Strength + s.Stability * 0.5f + equipment);
        }

        static float WeaponScore(WeaponDef d, int level)
        {
            float mult = Upgrades.WeaponDamageMultiplier(level);
            float dps = d.Mode == DamageMode.Burst ? d.Damage / MathF.Max(0.1f, d.Cooldown) : d.Damage;
            return dps * mult * 3f;
        }
    }

    /// <summary>Simple Elo for now; swapped for Glicko-2 before Ranked mode ships.</summary>
    public static class SkillRating
    {
        public const int Initial = 1000;
        public const int K = 32;

        public static (int newA, int newB) Update(int a, int b, float scoreA)
        {
            float expectedA = 1f / (1f + MathF.Pow(10f, (b - a) / 400f));
            int delta = (int)MathF.Round(K * (scoreA - expectedA));
            return (a + delta, b - delta);
        }
    }

    [Serializable]
    public sealed class MatchTicket
    {
        public string PlayerId;
        public int Skill;
        public int Power;
        public string Region;
        public double EnqueuedAt;
    }

    public sealed class MatchPairing
    {
        public MatchTicket A;
        /// <summary>Null when the match is against a bot.</summary>
        public MatchTicket B;
        public bool IsBotMatch => B == null;
        /// <summary>For bot matches: the power level the bot is built to.</summary>
        public int BotPower;
    }

    /// <summary>
    /// Quick Match queue. Allowed skill and power gaps widen the longer someone waits; after
    /// <see cref="BotBackfillSeconds"/> the player is matched with a bot at their power level.
    /// </summary>
    public sealed class Matchmaker
    {
        public const double BotBackfillSeconds = 20;
        public const double CrossRegionSeconds = 12;

        readonly List<MatchTicket> _queue = new List<MatchTicket>();

        public int Count => _queue.Count;

        public void Enqueue(MatchTicket t)
        {
            _queue.RemoveAll(q => q.PlayerId == t.PlayerId);
            _queue.Add(t);
        }

        public bool Cancel(string playerId) => _queue.RemoveAll(q => q.PlayerId == playerId) > 0;

        public static int SkillBand(double waited) => (int)(100 + 25 * waited);
        public static float PowerBand(double waited) => 0.10f + 0.02f * (float)waited;

        public List<MatchPairing> Tick(double now)
        {
            var result = new List<MatchPairing>();
            var ordered = _queue.OrderBy(t => t.EnqueuedAt).ToList();
            var taken = new HashSet<string>();

            foreach (var a in ordered)
            {
                if (taken.Contains(a.PlayerId)) continue;
                double waitA = now - a.EnqueuedAt;
                MatchTicket best = null;
                int bestGap = int.MaxValue;

                foreach (var b in ordered)
                {
                    if (b == a || taken.Contains(b.PlayerId)) continue;
                    double waitB = now - b.EnqueuedAt;
                    double wait = Math.Min(waitA, waitB);
                    if (a.Region != b.Region && wait < CrossRegionSeconds) continue;
                    int skillGap = Math.Abs(a.Skill - b.Skill);
                    float powerGap = Math.Abs(a.Power - b.Power) / (float)Math.Max(1, Math.Max(a.Power, b.Power));
                    if (skillGap > SkillBand(wait) || powerGap > PowerBand(wait)) continue;
                    if (skillGap < bestGap) { best = b; bestGap = skillGap; }
                }

                if (best != null)
                {
                    taken.Add(a.PlayerId);
                    taken.Add(best.PlayerId);
                    result.Add(new MatchPairing { A = a, B = best });
                }
                else if (waitA >= BotBackfillSeconds)
                {
                    taken.Add(a.PlayerId);
                    result.Add(new MatchPairing { A = a, BotPower = a.Power });
                }
            }

            _queue.RemoveAll(t => taken.Contains(t.PlayerId));
            return result;
        }
    }
}
