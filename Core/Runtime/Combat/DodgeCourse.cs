using System;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// The dodge course (README 7j, the fourth skill trial): gates on the Scrap Yard's floor to drive through one after another,
    /// round and round, against the clock. The loop crosses both floor-blade strips and passes three times through the reach
    /// of the sparring dummy bolted at the north end, so getting round fast means timing the blades and slipping past its
    /// strikes (a hit knocks the robot off its line; a blade's push does too). The score is gates reached. Nothing here is
    /// random: the same driving passes the same gates.
    /// </summary>
    public sealed class DodgeCourse
    {
        /// <summary>
        /// The gates in order, for the Scrap Yard with the dummy at its start spot (0, 6) and the player starting at (0, -6).
        /// The loop runs anticlockwise: the south-west corner, over the west blades, past the dummy's left, in front of it, past
        /// its right, over the east blades, the south-east corner and back by the south wall. About 36 m a lap.
        /// </summary>
        public static readonly Vec2[] Gates =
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

        /// <summary>A gate is passed when the robot's middle comes this close to its centre.</summary>
        public const float GateRadius = 1.0f;

        /// <summary>The gates in the dummy's face (it strikes at whoever comes near): 2, 3 and 4.</summary>
        public static bool NearDummy(int gate) => gate >= 2 && gate <= 4;

        float _hazardFree;

        /// <summary>Seconds taken off the clock for each hit: a dummy strike landing, or a blade or spike catching the robot.</summary>
        public const float HitPenalty = 3f;
        /// <summary>One contact with a hazard costs one penalty, however long the robot stays on it (it is hurt every tick).</summary>
        const float HazardGap = 1f;

        /// <summary>Seconds taken off the clock so far, and the hits that cost them.</summary>
        public float Penalty;
        public int Hits;

        /// <summary>Called for each hit that costs time (true: the dummy's strike; false: a hazard).</summary>
        public Action<bool> OnHit;

        readonly int _player;

        /// <summary>Gates reached so far (the score).</summary>
        public int Passed;

        /// <summary>Called with the new count as each gate is reached.</summary>
        public Action<int> OnGate;

        public DodgeCourse(int player = 0) { _player = player; }

        /// <summary>The gate to reach next (0..7) and its centre; then the one after it.</summary>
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

        /// <summary>The course is over when the trial's time, less the penalties, has run out.</summary>
        public float TimeLeft(MatchState s, float seconds) => MathF.Max(0f, seconds - s.FightTime - Penalty);

        /// <summary>
        /// A plain driver, for the medal targets and for autoplay: full speed at the next gate, boosting on the long straight
        /// runs, never waiting for the blades or the dummy. A player who times them gets round faster.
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
