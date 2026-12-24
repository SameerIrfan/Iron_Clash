using System;
using System.Collections.Generic;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// The dodge courses (README 7j, skill trials): gates on an arena's floor to drive through one after another, round and
    /// round, against the clock. Each loop crosses the arena's own hazards and passes through the reach of the sparring dummy
    /// bolted at the north end, so getting round fast means timing the hazards and slipping past its strikes (a hit knocks
    /// the robot off its line; a blade's or a grid's push does too). The score is gates reached. Nothing here is random: the
    /// same driving passes the same gates.
    /// </summary>
    public sealed class DodgeCourse
    {
        /// <summary>The arenas with a course, each with its gates in order. The dummy stands at (0, 6); the player starts at (0, -6).</summary>
        static readonly Dictionary<string, Vec2[]> Routes = new Dictionary<string, Vec2[]>
        {
            [Arenas.ScrapYard.Id] = ScrapYard(),
            [Arenas.FurnacePit.Id] = FurnacePit(),
            [Arenas.Substation.Id] = Substation(),
            [Arenas.Cage.Id] = Cage(),
        };

        public static bool Has(string arena) => Routes.ContainsKey(arena);
        /// <summary>An arena's gates in order (not to be changed).</summary>
        public static Vec2[] GatesIn(ArenaDef arena) => Routes[arena.Id];

        /// <summary>
        /// Anticlockwise: the south-west corner, over the west blades, past the dummy's left, in front of it, past its right,
        /// over the east blades, the south-east corner and back by the south wall. About 36 m a lap.
        /// </summary>
        static Vec2[] ScrapYard() => new[]
        {
            new Vec2(-6.0f, -5.6f),
            new Vec2(-4.5f, -0.5f),
            new Vec2(-2.1f, 4.6f),
            new Vec2(0f, 3.4f),
            new Vec2(2.1f, 4.6f),
            new Vec2(4.5f, -0.5f),
            new Vec2(6.0f, -5.6f),
            new Vec2(0f, -8.2f),
        };

        /// <summary>
        /// Clockwise over all four flame vents, which fire one after another two seconds apart, with the west and east walls
        /// (spikes), the dummy's face and the middle between them. About 43 m a lap.
        /// </summary>
        static Vec2[] FurnacePit() => new[]
        {
            new Vec2(-4.5f, -4.5f),
            new Vec2(-8.2f, 0f),
            new Vec2(-4.5f, 4.5f),
            new Vec2(0f, 3.4f),
            new Vec2(4.5f, 4.5f),
            new Vec2(8.2f, 0f),
            new Vec2(4.5f, -4.5f),
            new Vec2(0f, -1.5f),
        };

        /// <summary>
        /// Clockwise over the four floor grids, which go live in diagonal pairs, and in from the north to the coil in the middle.
        /// All the gates but the coil's stand on safe floor, with a grid between each pair, so there is somewhere to wait for the
        /// floor to go dead. About 57 m a lap, half of it long straights beside the west and east spikes.
        /// </summary>
        static Vec2[] Substation() => new[]
        {
            new Vec2(-2.2f, -5f),
            new Vec2(-7.7f, -5f),
            new Vec2(-7.7f, 5f),
            new Vec2(-2.2f, 4.6f),
            new Vec2(0f, 0f),
            new Vec2(2.2f, 4.6f),
            new Vec2(7.7f, 5f),
            new Vec2(7.7f, -5f),
            new Vec2(2.2f, -5f),
        };

        /// <summary>
        /// A figure of eight through both hammers, crossing in the middle over the pit's doors (shut until the 45 seconds are
        /// up), with the dummy's two sides at the top. The hammers slam in turn, so the lobe that is safe now is the other one
        /// 3.4 seconds later. There is safe floor before and after each hammer. About 48 m a lap.
        /// </summary>
        static Vec2[] Cage() => new[]
        {
            new Vec2(-5f, -4.5f),
            new Vec2(-6f, 0f),
            new Vec2(-5.5f, 4.2f),
            new Vec2(-2.1f, 4.6f),
            new Vec2(0f, 0f),
            new Vec2(5f, -4.5f),
            new Vec2(6f, 0f),
            new Vec2(5.5f, 4.2f),
            new Vec2(2.1f, 4.6f),
            new Vec2(0f, 0f),
        };

        /// <summary>A gate is passed when the robot's middle comes this close to its centre.</summary>
        public const float GateRadius = 1.0f;

        float _hazardFree;

        /// <summary>Seconds taken off the clock for each hit: a dummy strike landing, or a hazard catching the robot.</summary>
        public const float HitPenalty = 3f;
        /// <summary>One contact with a hazard costs one penalty, however long the robot stays on it (it is hurt every tick).</summary>
        const float HazardGap = 1f;

        /// <summary>Seconds taken off the clock so far, and the hits that cost them.</summary>
        public float Penalty;
        public int Hits;

        /// <summary>Called for each hit that costs time (true: the dummy's strike; false: a hazard).</summary>
        public Action<bool> OnHit;

        readonly int _player;

        /// <summary>This course's gates in order.</summary>
        public readonly Vec2[] Gates;

        /// <summary>Gates reached so far (the score).</summary>
        public int Passed;

        /// <summary>Called with the new count as each gate is reached.</summary>
        public Action<int> OnGate;

        public DodgeCourse(ArenaDef arena, int player = 0) { Gates = GatesIn(arena); _player = player; }

        /// <summary>The gate to reach next and its centre; then the one after it.</summary>
        public int NextIndex => Passed % Gates.Length;
        public Vec2 Next => Gates[NextIndex];
        public Vec2 After => Gates[(Passed + 1) % Gates.Length];

        /// <summary>Reads the tick (after <see cref="Simulation.Step(MatchState, InputCmd[])"/>): a gate reached counts.</summary>
        public void Observe(MatchState s)
        {
            if (s.Phase != MatchPhase.Fighting) return;
            foreach (var e in s.Events)
            {
                if (e.Other == _player && e.Robot != _player && (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit)
                    && e.Amount > 0f && e.Absorbed < e.Amount * 0.5f)
                    Hit(true); // a shield that takes most of it blocks it, at no cost
                else if (e.Type == SimEventType.HazardHit && e.Robot == _player && s.FightTime >= _hazardFree)
                {
                    _hazardFree = s.FightTime + HazardGap;
                    Hit(false);
                }
                else if (e.Type == SimEventType.HazardHit && e.Robot == _player)
                    _hazardFree = s.FightTime + HazardGap;
            }
            if (Vec2.Distance(s.Robots[_player].Pos, Next) > GateRadius) return;
            Passed++;
            OnGate?.Invoke(Passed);
        }

        void Hit(bool dummy)
        {
            Hits++;
            Penalty += HitPenalty;
            OnHit?.Invoke(dummy);
        }

        /// <summary>The clock used so far: the time fought plus the seconds the hits cost. What a ghost is timed by.</summary>
        public float Clock(MatchState s) => s.FightTime + Penalty;

        /// <summary>The course is over when the trial's time, less the penalties, has run out.</summary>
        public float TimeLeft(MatchState s, float seconds) => MathF.Max(0f, seconds - s.FightTime - Penalty);

        /// <summary>
        /// A plain driver, for the medal targets and for autoplay: full speed at the next gate, boosting on the long straight
        /// runs, never waiting for the hazards or the dummy. A player who times them gets round faster.
        /// </summary>
        public InputCmd Drive(MatchState s)
        {
            var r = s.Robots[_player];
            var to = Next - r.Pos;
            if (to.LengthSq < 1e-6f) return InputCmd.Idle;
            var dir = to.Normalized;
            bool straight = Vec2.Dot(Vec2.FromHeading(r.Heading), dir) > 0.97f && to.Length > 4.5f;
            return new InputCmd(dir.X, dir.Y, straight ? InputButtons.Boost : InputButtons.None);
        }
    }
}
