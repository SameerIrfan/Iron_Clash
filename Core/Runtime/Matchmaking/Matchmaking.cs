using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Progression;

namespace IronClash.Core.Matchmaking
{
    /// <summary>
    /// Single number describing how strong a loadout is, used to keep new players away from heavily
    /// upgraded opponents (GDD 9.1). Includes condition, because a damaged robot is weaker.
    /// <para>Everything is counted in robot levels, and what each thing is worth comes from fights, not from its numbers on
    /// paper (`BalanceSim 120 --power --fit`, 23 Dec 2026: 120,000 fights between random loadouts). Rated on paper, a saw's
    /// steady damage and a shield's health counted far too much: RoboRage and anyone with two shields met opponents well
    /// above them. Run the fit again after changing the balance, and check with `BalanceSim 40 --power`.</para>
    /// </summary>
    public static class PowerRating
    {
        /// <summary>A bare robot at level 0 in perfect order, and what one level adds.</summary>
        public const float Base = 2700f, PerLevel = 95f;

        /// <summary>Levels lost to wear, times the natural logarithm of the condition: a robot at 60% fights like one 4 levels lower.</summary>
        const float ConditionWorth = 8.8f;
        /// <summary>Levels a tier adds to an add-on (weapons and shields come out alike), and one level of the add-on itself.</summary>
        const float TierWorth = 0.14f, AddOnLevelWorth = 0.05f;

        /// <summary>The designs are close to even; what is left between them, in levels from the middle of the roster.</summary>
        static readonly Dictionary<string, float> RobotWorth = new Dictionary<string, float>
        {
            ["brawler_bolt"] = 0.3f, ["brawler_riveter"] = 0.1f, ["jugg_anvil"] = -0.3f, ["jugg_bulwark"] = 0.9f,
            ["striker_dart"] = 1.1f, ["ripper_roborage"] = -0.9f, ["vanguard_ironcrusher"] = 1.4f, ["trickster_yarddog"] = -1.4f,
        };

        /// <summary>The add-on kinds in the order of the two tables below; anything else has not been measured.</summary>
        static int KindOf(AddOnDef d) => d.Kind == AddOnKind.Shield
            ? d.Shield.Type == ShieldType.FrontShield ? 5 : 6
            : d.Weapon.Type switch
            {
                WeaponType.SledgeHammer => 0, WeaponType.Flamethrower => 1, WeaponType.Chainsaw => 2, WeaponType.ElectricShocker => 3, WeaponType.SpinningBlade => 4,
                _ => -1,
            };

        /// <summary>What each kind is worth on its own, in levels: hammer, flames, chainsaw, shocker, blade, front shield, wrap.</summary>
        static readonly float[] Worth = { 2.7f, 3.3f, 3.7f, 2.8f, 3.1f, 2.7f, 2.3f };
        /// <summary>For a kind nobody has measured yet.</summary>
        const float UnknownAddOn = 2.7f;

        /// <summary>
        /// Two together are not worth one and one: two weapons get in each other's way (one of them often ends up at the back),
        /// and a front shield takes the place of a weapon that would sit there. Wrap Armour adds all it is worth beside anything.
        /// In levels, first kind by second.
        /// </summary>
        static readonly float[,] Together =
        {
            // hammer flames  chain   shock   blade   front   wrap
            { 0f,    -0.8f,  -1.5f,  -2.0f,  -2.4f,  0f,     0.4f },  // hammer
            { 0f,    0f,     -4.5f,  -3.7f,  -3.6f,  -3.2f,  -0.4f }, // flames
            { 0f,    0f,     0f,     -2.0f,  -3.6f,  -1.2f,  0.2f },  // chainsaw
            { 0f,    0f,     0f,     0f,     -2.4f,  -2.2f,  0f },    // shocker
            { 0f,    0f,     0f,     0f,     0f,     -2.8f,  0.5f },  // blade
            { 0f,    0f,     0f,     0f,     0f,     0f,     -0.2f }, // front shield
            { 0f,    0f,     0f,     0f,     0f,     0f,     0f },
        };

        /// <summary>The robot (with its base weapon, which levels with the robot) plus its fitted add-ons.</summary>
        public static int Of(RobotInstance robot, params AddOnInstance[] addOns)
        {
            float levels = robot.Level + ConditionWorth * MathF.Log(MathF.Max(0.1f, robot.Condition));
            if (RobotWorth.TryGetValue(robot.DefId, out float own)) levels += own;
            if (addOns != null)
                for (int i = 0; i < addOns.Length; i++)
                {
                    if (addOns[i] == null) continue;
                    var d = addOns[i].Def;
                    int kind = KindOf(d);
                    levels += (kind < 0 ? UnknownAddOn : Worth[kind]) + TierWorth * (int)d.Tier + AddOnLevelWorth * addOns[i].Level;
                    for (int k = 0; k < i; k++)
                    {
                        int other = addOns[k] == null ? -1 : KindOf(addOns[k].Def);
                        if (kind >= 0 && other >= 0) levels += Together[Math.Min(kind, other), Math.Max(kind, other)];
                    }
                }
            return (int)MathF.Round(MathF.Max(500f, Base + PerLevel * levels));
        }
    }

    /// <summary>The AI opponent of a Quick Match nobody joined: a robot and add-ons worth the player's power.</summary>
    public sealed class BotOpponent
    {
        /// <summary>How far down a bot's robot is worn to meet a weak or damaged player.</summary>
        public const float WorstCondition = 0.6f;
        const int HighestAddOnTier = (int)Tier.Epic;

        public RobotInstance Robot;
        public List<string> AddOns = new List<string>();

        public int Power => PowerRating.Of(Robot, AddOns.Select(id => new AddOnInstance { DefId = id }).ToArray());

        /// <summary>
        /// A random robot near the player's tier (never the same one) with random add-ons, as many as the player's. Its level
        /// and the add-ons' tier are the ones that come closest to the power asked for, and its condition makes up the rest.
        /// With <paramref name="prefer"/> (a rival's robots, for a rematch) it takes one of those when any is allowed.
        /// </summary>
        /// With <paramref name="force"/> it takes one of those whatever its tier, even the player's own robot (the daily challenge).
        public static BotOpponent Build(RobotDef player, int addOns, int power, Func<int, int> next, IReadOnlyCollection<string> prefer = null, bool force = false)
        {
            var pool = GameData.Robots.Where(r => r.Id != player.Id && Math.Abs((int)r.Tier - (int)player.Tier) <= 1).ToList();
            if (pool.Count == 0) pool = GameData.Robots.Where(r => r.Id != player.Id).ToList();
            if (prefer != null && force) pool = GameData.Robots.Where(r => prefer.Contains(r.Id)).ToList();
            else if (prefer != null && pool.Any(r => prefer.Contains(r.Id))) pool = pool.Where(r => prefer.Contains(r.Id)).ToList();
            var def = pool[next(pool.Count)];
            var options = GameData.AllAddOns().Where(def.CanMount).ToList();
            var kinds = new List<string>();
            while (kinds.Count < Math.Min(addOns, RobotDef.AddOnSlots) && options.Count > 0)
            {
                int i = next(options.Count);
                kinds.Add(options[i].Id.Substring(0, options[i].Id.Length - 1)); // without its tier
                options.RemoveAt(i);
            }

            BotOpponent best = null;
            int bestGap = int.MaxValue;
            for (int level = 0; level <= Upgrades.MaxLevel(def.Tier); level++)
                for (int tier = 0; tier <= (kinds.Count == 0 ? 0 : HighestAddOnTier); tier++)
                {
                    var bot = new BotOpponent
                    {
                        Robot = new RobotInstance { InstanceId = "bot", DefId = def.Id, Level = level },
                        AddOns = kinds.Select(k => k + tier).ToList(),
                    };
                    int gap = Math.Abs(bot.Power - power);
                    if (gap >= bestGap) continue;
                    best = bot;
                    bestGap = gap;
                }
            while (best.Power > power && best.Robot.Condition > WorstCondition)
                best.Robot.Condition = MathF.Max(WorstCondition, best.Robot.Condition - 0.02f);
            return best;
        }

        /// <summary>How well it fights: gently at first and after losses, hard for someone who keeps winning.</summary>
        public static BotDifficulty Skill(int quickMatches, int streak) =>
            quickMatches < 2 || streak <= -2 ? BotDifficulty.Easy : streak >= 3 ? BotDifficulty.Hard : BotDifficulty.Normal;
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
