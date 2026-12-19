using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Economy;

namespace IronClash.Core.Matchmaking
{
    /// <summary>What kind of fight a Circuit event is.</summary>
    public enum CircuitFormat { Duel, Rumble, Hill }

    /// <summary>One of an event's three goals; each met goal is a star, kept for good once earned.</summary>
    public enum CircuitGoal
    {
        /// <summary>Win the fight (a crowd fight: finish first).</summary>
        Win,
        /// <summary>Win by destroying the opponent, not on points.</summary>
        Knockout,
        /// <summary>Win with at least half the robot's health left.</summary>
        HealthHalf,
        /// <summary>Win within <see cref="Circuit.QuickSeconds"/> seconds of fighting.</summary>
        Quick,
        /// <summary>A crowd fight: finish in the top three.</summary>
        Podium,
        /// <summary>A crowd fight: finish first or second.</summary>
        TopTwo,
        /// <summary>A crowd fight: score at least two knockouts.</summary>
        TwoKnockouts,
        /// <summary>King of the Hill: win by reaching the points target, not at time-up.</summary>
        HillTarget,
    }

    /// <summary>One hand-made fight of the Circuit.</summary>
    public sealed class CircuitEvent
    {
        public string Id;
        /// <summary>League 0..3 and the event's place in it, 0..5.</summary>
        public int League, Index;
        public CircuitFormat Format;
        /// <summary>A duel's rival and the robot they drive (one of their own), and the arena (an <see cref="Arenas"/> id).</summary>
        public string RivalId, Robot, ArenaId;
        /// <summary>A daily-challenge rule the fight is played under, or null.</summary>
        public ChallengeRule? Rule;
        public BotDifficulty Skill;
        /// <summary>The opponents are built to the player's power times this.</summary>
        public float PowerScale;
        public CircuitGoal[] Goals;
        public RivalDef Rival => RivalId == null ? null : Rivals.Get(RivalId);
        public int Number => Index + 1;
    }

    /// <summary>How the player has done in one event: the goals met (a bit per goal), fights and wins.</summary>
    [Serializable]
    public sealed class CircuitRecord
    {
        public string Id;
        public int Stars;
        public int Fights, Wins;
    }

    /// <summary>A player's Circuit: every event fought, and the league prizes paid (a bit per prize).</summary>
    [Serializable]
    public sealed class CircuitState
    {
        public List<CircuitRecord> Events = new List<CircuitRecord>();
        public int Prizes;
    }

    /// <summary>How a Circuit fight went, as the goals judge it.</summary>
    public struct CircuitOutcome
    {
        public bool Won;
        public WinReason Reason;
        /// <summary>The player's robot's health at the end, 0..1.</summary>
        public float HealthLeft;
        public float FightSeconds;
        /// <summary>Crowd fights: the place (1 first) and knockouts scored; 0 in a duel.</summary>
        public int Place, Knockouts;
        /// <summary>King of the Hill: the player reached the points target.</summary>
        public bool ReachedTarget;
    }

    /// <summary>What recording a Circuit fight did.</summary>
    public sealed class CircuitResult
    {
        public string EventId;
        /// <summary>The goals met in this fight, and those met for the first time (bits).</summary>
        public int Met, New;
        public int NewStars => Circuit.Count(New);
        public long Coins;
        /// <summary>League prizes this fight reached (each paid once).</summary>
        public readonly List<Reward> Prizes = new List<Reward>();
        /// <summary>The league this fight opened (0..3), or -1.</summary>
        public int Opened = -1;
    }

    /// <summary>
    /// The Circuit (README.md, section 9 "more modes against bots"; Appendix A, 10e): a career ladder of four leagues, six
    /// hand-made fights each, against the named rivals in their own robots, some under a daily-challenge rule and some in a
    /// crowd (Scrap Rumble, King of the Hill). Each event has three goals; every goal met is a star, kept for good, and pays once.
    /// An event opens once the one before it has a star; a league opens at <see cref="StarsToOpen"/> stars in the one before.
    /// Two prizes a league (at 9 and 18 stars). Fights can be played again for missing stars as often as wanted; they are fought
    /// at full condition, leave no lasting damage and pay nothing but the stars, so playing again can never farm coins. The
    /// whole Circuit pays a fixed, finite amount.
    /// </summary>
    public static class Circuit
    {
        public const int Leagues = 4, PerLeague = 6, StarsPerEvent = 3;
        public const int StarsPerLeague = PerLeague * StarsPerEvent;
        /// <summary>Stars in a league that open the next one.</summary>
        public const int StarsToOpen = 10;
        /// <summary>The <see cref="CircuitGoal.Quick"/> goal's time limit.</summary>
        public const float QuickSeconds = 45f;

        /// <summary>Coins for each new star, by league (tuning: circuit.star_coins_1..4).</summary>
        internal static readonly long[] StarCoins = { 15, 20, 25, 35 };
        public static long CoinsPerStar(int league) => StarCoins[Math.Clamp(league, 0, Leagues - 1)];

        /// <summary>Each league's two prizes: at <see cref="PrizeStars"/> stars.</summary>
        public static readonly int[] PrizeStars = { 9, 18 };
        static readonly Reward[,] PrizeRewards =
        {
            { new Reward(Currency.MetalScraps, 15), new Reward(Currency.GearComponents, 3) },
            { new Reward(Currency.PowerCells, 3), new Reward(Currency.SpecialCash, 15) },
            { new Reward(Currency.GearComponents, 5), new Reward(Currency.WeaponCores, 1) },
            { new Reward(Currency.PowerCells, 5), new Reward(Currency.SpecialCash, 30) },
        };
        public static Reward Prize(int league, int i) => PrizeRewards[league, i];
        public static bool PrizePaid(CircuitState s, int league, int i) => (s.Prizes & (1 << (league * PrizeStars.Length + i))) != 0;

        static readonly CircuitGoal[] DuelGoals = { CircuitGoal.Win, CircuitGoal.Knockout, CircuitGoal.HealthHalf };
        static readonly CircuitGoal[] ShortGoals = { CircuitGoal.Win, CircuitGoal.Knockout, CircuitGoal.Quick };
        static readonly CircuitGoal[] RumbleGoals = { CircuitGoal.Podium, CircuitGoal.Win, CircuitGoal.TwoKnockouts };
        static readonly CircuitGoal[] HillGoals = { CircuitGoal.TopTwo, CircuitGoal.Win, CircuitGoal.HillTarget };

        static CircuitEvent Duel(string id, int league, int index, string rival, string robot, string arena, BotDifficulty skill, float scale, ChallengeRule? rule = null) =>
            new CircuitEvent
            {
                Id = id, League = league, Index = index, Format = CircuitFormat.Duel, RivalId = rival, Robot = robot, ArenaId = arena,
                Rule = rule, Skill = skill, PowerScale = scale,
                Goals = rule == ChallengeRule.SuddenDeath ? ShortGoals : DuelGoals, // a fight started at half health cannot end above it
            };

        static CircuitEvent Crowd(string id, int league, int index, CircuitFormat format, BotDifficulty skill, float scale) =>
            new CircuitEvent
            {
                Id = id, League = league, Index = index, Format = format, ArenaId = Rumble.Scrapheap.Id, Skill = skill, PowerScale = scale,
                Goals = format == CircuitFormat.Hill ? HillGoals : RumbleGoals,
            };

        const string Yard = "scrap_yard", Pit = "furnace_pit", Sub = "substation", Cage = "cage";
        const BotDifficulty Easy = BotDifficulty.Easy, Normal = BotDifficulty.Normal, Hard = BotDifficulty.Hard;

        /// <summary>Every event, league by league, in order. Names are in the text table as circuit.event.(id).</summary>
        public static readonly IReadOnlyList<CircuitEvent> Events = new[]
        {
            // The Scrapyard League: a first taste of every kind of fight
            Duel("opening_night", 0, 0, "sparky", "striker_dart", Yard, Easy, 0.85f),
            Duel("tin_can_alley", 0, 1, "coil", "trickster_yarddog", Pit, Easy, 0.88f),
            Duel("bare_knuckles", 0, 2, "hal", "brawler_bolt", Yard, Easy, 0.9f, ChallengeRule.BareMetal),
            Duel("hot_floor", 0, 3, "gus", "ripper_roborage", Pit, Normal, 0.92f, ChallengeRule.HazardStorm),
            Crowd("king_of_the_yard", 0, 4, CircuitFormat.Hill, Easy, 0.9f),
            Duel("yard_boss", 0, 5, "rosa", "brawler_riveter", Yard, Normal, 1f),
            // The Iron League
            Duel("heavy_metal", 1, 0, "dozer", "vanguard_ironcrusher", Pit, Normal, 1f),
            Duel("glass_jaw", 1, 1, "vex", "ripper_roborage", Yard, Normal, 1.02f, ChallengeRule.GlassCannons),
            Duel("shove_off", 1, 2, "torque", "brawler_riveter", Pit, Normal, 1.03f, ChallengeRule.HeavyHitters),
            Crowd("six_way_scrap", 1, 3, CircuitFormat.Rumble, Normal, 1f),
            Duel("live_wire", 1, 4, "volta", "brawler_riveter", Sub, Normal, 1.05f, ChallengeRule.Overcharged),
            Duel("iron_boss", 1, 5, "brick", "jugg_bulwark", Pit, Normal, 1.08f),
            // The Steel League
            Duel("last_minute", 2, 0, "hal", "vanguard_ironcrusher", Yard, Normal, 1.08f, ChallengeRule.SuddenDeath),
            Duel("wall_of_steel", 2, 1, "ironjaw", "jugg_anvil", Pit, Normal, 1.1f),
            Duel("firestorm", 2, 2, "smokestack", "striker_dart", Pit, Hard, 1.1f, ChallengeRule.HazardStorm),
            Crowd("hold_the_line", 2, 3, CircuitFormat.Hill, Normal, 1.05f),
            Duel("paper_armour", 2, 4, "coil", "ripper_roborage", Yard, Hard, 1.12f, ChallengeRule.GlassCannons),
            Duel("steel_boss", 2, 5, "smokestack", "jugg_bulwark", Cage, Hard, 1.16f),
            // The Titan League
            Duel("no_frills", 3, 0, "torque", "vanguard_ironcrusher", Pit, Hard, 1.16f, ChallengeRule.BareMetal),
            Duel("big_hitters", 3, 1, "ironjaw", "jugg_bulwark", Yard, Hard, 1.18f, ChallengeRule.HeavyHitters),
            Crowd("grand_rumble", 3, 2, CircuitFormat.Rumble, Hard, 1.1f),
            Duel("blackout", 3, 3, "sparky", "brawler_bolt", Sub, Hard, 1.2f, ChallengeRule.Overcharged),
            Duel("sudden_death", 3, 4, "vex", "striker_dart", Yard, Hard, 1.22f, ChallengeRule.SuddenDeath),
            Duel("titan_boss", 3, 5, "ironjaw", "jugg_anvil", Cage, Hard, 1.25f), // the last fight of all, in the Championship Cage
        };

        public static CircuitEvent Get(string id)
        {
            foreach (var e in Events) if (e.Id == id) return e;
            return null;
        }

        public static CircuitEvent At(int league, int index)
        {
            foreach (var e in Events) if (e.League == league && e.Index == index) return e;
            return null;
        }

        /// <summary>The event after this one: the next in its league, or the first of the next league; null after the last.</summary>
        public static CircuitEvent After(CircuitEvent e)
        {
            if (e == null) return null;
            return e.Index + 1 < PerLeague ? At(e.League, e.Index + 1) : e.League + 1 < Leagues ? At(e.League + 1, 0) : null;
        }

        /// <summary>The number of bits set (stars in a mask).</summary>
        public static int Count(int mask)
        {
            int n = 0;
            for (; mask != 0; mask &= mask - 1) n++;
            return n;
        }

        public static CircuitRecord RecordOf(CircuitState s, string id) => s.Events.Find(r => r.Id == id);

        /// <summary>The goals met in an event (a bit per goal), 0 for none or an unknown event.</summary>
        public static int StarsOf(CircuitState s, string id) => RecordOf(s, id)?.Stars ?? 0;

        public static int LeagueStars(CircuitState s, int league)
        {
            int n = 0;
            foreach (var e in Events) if (e.League == league) n += Count(StarsOf(s, e.Id));
            return n;
        }

        public static int TotalStars(CircuitState s)
        {
            int n = 0;
            foreach (var r in s.Events) if (Get(r.Id) != null) n += Count(r.Stars);
            return n;
        }

        public static int MaxStars => Events.Count * StarsPerEvent;

        /// <summary>A league is open from the start (the first) or once the one before has <see cref="StarsToOpen"/> stars.</summary>
        public static bool LeagueOpen(CircuitState s, int league) => league <= 0 || (league < Leagues && LeagueStars(s, league - 1) >= StarsToOpen);

        /// <summary>An event is open when its league is, and the event before it in the league has a star.</summary>
        public static bool Open(CircuitState s, CircuitEvent e)
        {
            if (e == null || !LeagueOpen(s, e.League)) return false;
            if (e.Index == 0) return true;
            return StarsOf(s, At(e.League, e.Index - 1).Id) != 0;
        }

        /// <summary>The first open event without all three stars (the one to play next), or null when everything open is done.</summary>
        public static CircuitEvent Next(CircuitState s)
        {
            foreach (var e in Events)
                if (Open(s, e) && Count(StarsOf(s, e.Id)) < StarsPerEvent) return e;
            return null;
        }

        /// <summary>Whether one goal was met.</summary>
        public static bool Met(CircuitGoal goal, CircuitOutcome o) => goal switch
        {
            CircuitGoal.Win => o.Won,
            CircuitGoal.Knockout => o.Won && o.Reason == WinReason.Destroyed,
            CircuitGoal.HealthHalf => o.Won && o.HealthLeft >= 0.5f - 1e-4f,
            CircuitGoal.Quick => o.Won && o.FightSeconds <= QuickSeconds + 1e-3f,
            CircuitGoal.Podium => o.Place >= 1 && o.Place <= 3,
            CircuitGoal.TopTwo => o.Place >= 1 && o.Place <= 2,
            CircuitGoal.TwoKnockouts => o.Knockouts >= 2,
            CircuitGoal.HillTarget => o.Won && o.ReachedTarget,
            _ => false,
        };

        /// <summary>The goals a fight met, a bit per goal of the event.</summary>
        public static int Judge(CircuitEvent e, CircuitOutcome o)
        {
            int mask = 0;
            for (int i = 0; i < e.Goals.Length; i++) if (Met(e.Goals[i], o)) mask |= 1 << i;
            return mask;
        }

        /// <summary>
        /// Records a fight of an open event: the goals met are kept, each new star pays its league's coins, and any league
        /// prize reached pays once. A fight left early counts as fought, nothing more. Unknown or shut events change nothing.
        /// </summary>
        public static CircuitResult Record(CircuitState s, string id, CircuitOutcome o, bool left = false)
        {
            var result = new CircuitResult { EventId = id };
            var e = Get(id);
            if (e == null || !Open(s, e)) return result;
            var rec = RecordOf(s, id);
            if (rec == null) s.Events.Add(rec = new CircuitRecord { Id = id });
            rec.Fights++;
            if (left) return result;
            if (o.Won) rec.Wins++;
            bool nextShut = e.League + 1 < Leagues && !LeagueOpen(s, e.League + 1);
            result.Met = Judge(e, o);
            result.New = result.Met & ~rec.Stars;
            rec.Stars |= result.Met;
            result.Coins = result.NewStars * CoinsPerStar(e.League);
            int stars = LeagueStars(s, e.League);
            for (int i = 0; i < PrizeStars.Length; i++)
            {
                if (stars < PrizeStars[i] || PrizePaid(s, e.League, i)) continue;
                s.Prizes |= 1 << (e.League * PrizeStars.Length + i);
                result.Prizes.Add(Prize(e.League, i));
            }
            if (nextShut && LeagueOpen(s, e.League + 1)) result.Opened = e.League + 1;
            return result;
        }

        /// <summary>Everything the Circuit can ever pay in coins (every star once).</summary>
        public static long AllCoins()
        {
            long sum = 0;
            foreach (var e in Events) sum += StarsPerEvent * CoinsPerStar(e.League);
            return sum;
        }

        /// <summary>Puts an edited or old save right: unknown events go, stars stay within an event's goals, counts stay
        /// sensible, prizes only for leagues with the stars. Returns how many values were wrong.</summary>
        public static int Clean(CircuitState s)
        {
            int wrong = 0;
            if (s.Events == null) { s.Events = new List<CircuitRecord>(); wrong++; }
            wrong += s.Events.RemoveAll(r => r == null || Get(r.Id) == null);
            var seen = new HashSet<string>();
            wrong += s.Events.RemoveAll(r => !seen.Add(r.Id)); // one record an event
            int all = (1 << StarsPerEvent) - 1;
            foreach (var r in s.Events)
            {
                if ((r.Stars & ~all) != 0) { r.Stars &= all; wrong++; }
                if (r.Fights < 0) { r.Fights = 0; wrong++; }
                if (r.Stars != 0 && r.Fights == 0) { r.Fights = 1; wrong++; }
                if (r.Wins < 0 || r.Wins > r.Fights) { r.Wins = Math.Clamp(r.Wins, 0, r.Fights); wrong++; }
            }
            for (int league = 0; league < Leagues; league++)
                for (int i = 0; i < PrizeStars.Length; i++)
                    if (PrizePaid(s, league, i) && LeagueStars(s, league) < PrizeStars[i]) { s.Prizes &= ~(1 << (league * PrizeStars.Length + i)); wrong++; }
            int mask = (1 << (Leagues * PrizeStars.Length)) - 1;
            if ((s.Prizes & ~mask) != 0) { s.Prizes &= mask; wrong++; }
            return wrong;
        }
    }
}
