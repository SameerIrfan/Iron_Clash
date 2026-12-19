using System;
using System.Collections.Generic;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// A fight's inputs, tick by tick, for the knockout replay (README Appendix A, 6m). The simulation is deterministic, so
    /// the same seed, loadouts and inputs play the same fight again exactly: nothing of the fight itself is stored. Only
    /// one-on-one fights against a bot are kept, and only the last one; a replay pays, records and changes nothing.
    /// </summary>
    public sealed class MatchRecording
    {
        /// <summary>Seconds of fighting shown before the knockout (or from the start of a shorter fight).</summary>
        public const float LeadSeconds = 7f;
        /// <summary>The last seconds before the knockout play at half speed.</summary>
        public const float SlowSeconds = 1.5f;
        public const float SlowSpeed = 0.5f;
        /// <summary>A fight longer than this (ten minutes) is not kept: no duel lasts that long.</summary>
        public const int MaxTicks = 600 * SimConstants.TickRate;

        public readonly uint Seed;
        readonly List<InputCmd[]> _ticks = new List<InputCmd[]>();
        /// <summary>The tick the fighting began and the first tick after it ended (the Final Blow or the knockout); -1 until then.</summary>
        public int FightStart { get; private set; } = -1;
        public int KnockoutTick { get; private set; } = -1;
        /// <summary>Which of the weapon's two finishing moves played (Finishers), so the replay plays the same one.</summary>
        public int FinisherVariant = -1;
        public bool Full { get; private set; }

        public MatchRecording(uint seed) { Seed = seed; }

        public int Count => _ticks.Count;

        /// <summary>Keeps one tick's inputs; call just before <see cref="Simulation.Step(MatchState, InputCmd[], Pose?[])"/>.</summary>
        public void Add(MatchState s, InputCmd[] inputs)
        {
            if (Full) return;
            if (_ticks.Count >= MaxTicks) { Full = true; return; }
            if (FightStart < 0 && s.Phase == MatchPhase.Fighting) FightStart = _ticks.Count;
            if (KnockoutTick < 0 && FightStart >= 0 && s.Phase != MatchPhase.Fighting) KnockoutTick = _ticks.Count;
            _ticks.Add((InputCmd[])inputs.Clone());
        }

        /// <summary>The inputs of a tick (idle past the end).</summary>
        public InputCmd[] At(int tick, int robots)
        {
            if (tick >= 0 && tick < _ticks.Count && _ticks[tick].Length == robots) return _ticks[tick];
            return new InputCmd[robots];
        }

        /// <summary>Worth watching again: a one-on-one fight won by a knockout (wrecked, Final Blow or into the pit).</summary>
        public bool Worth(MatchState end) =>
            !Full && end != null && end.IsOver && end.Rumble == null && end.Reason == WinReason.Destroyed && end.Winner >= 0
            && KnockoutTick > FightStart && FightStart >= 0 && end.Tick == _ticks.Count;

        /// <summary>The tick the replay is shown from: a few seconds before the knockout, never before the fight began.</summary>
        public int ShowFrom => Math.Max(FightStart, KnockoutTick - (int)(LeadSeconds * SimConstants.TickRate));

        /// <summary>How fast the replay runs at a tick: slower into the knockout.</summary>
        public float SpeedAt(int tick) => tick >= KnockoutTick - (int)(SlowSeconds * SimConstants.TickRate) && tick < KnockoutTick ? SlowSpeed : 1f;
    }
}
