using IronClash.Core.Combat;
using IronClash.Core.Progression;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// A skill trial being played (README.md, 7j): its clock and its score, read from the fight each tick. The score is what the
    /// trial counts: strikes dodged, dodges punished, damage dealt, or gates reached on the dodge course (whose hits take time off). Done when the trial's time is up, and the
    /// session stops the fight there.
    /// </summary>
    public sealed class TrialRun
    {
        public readonly TrialDef Def;
        public readonly int[] Targets;
        readonly PracticeSession _session;

        public int Score { get; private set; }
        public bool Done { get; private set; }
        /// <summary>Real time when the trial ended (the results wait a moment, so "Time!" is seen).</summary>
        public float DoneAt { get; private set; }

        public TrialRun(TrialDef def, int[] targets, PracticeSession session)
        {
            Def = def;
            Targets = targets;
            _session = session;
        }

        /// <summary>Seconds left; on the dodge course, less the seconds its hits have cost.</summary>
        public float TimeLeft => _session.Course != null && _session.State != null ? _session.Course.TimeLeft(_session.State, Def.Seconds)
            : Mathf.Max(0f, Def.Seconds - (_session.State?.FightTime ?? 0f));

        public Medal Medal => Trials.MedalFor(Score, Targets);

        public void Tick()
        {
            var s = _session.State;
            if (s == null || Done) return;
            var spar = _session.Spar;
            Score = Def.Kind switch
            {
                TrialKind.Dodge => spar != null ? spar.Dodged : 0, // a shield taking it is no dodge
                TrialKind.Punish => spar != null ? spar.Punished : 0,
                TrialKind.Course => _session.Course != null ? _session.Course.Passed : 0,
                _ => Mathf.RoundToInt(s.Robots[0].DamageDealt),
            };
            // A strike still in the air when the clock runs out is judged first
            bool course = _session.Course != null;
            if (course ? TimeLeft <= 0f : s.FightTime >= Def.Seconds && (spar == null || !spar.Striking))
            {
                Done = true;
                DoneAt = Time.unscaledTime;
            }
        }
    }
}
