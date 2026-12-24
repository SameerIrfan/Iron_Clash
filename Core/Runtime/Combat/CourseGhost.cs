using System;
using System.Collections.Generic;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>
    /// A drive round a dodge course to race against (README 7j): where the robot was, and when it reached each gate. Everything
    /// is timed by the clock used (fight time plus the seconds hits cost), the time a course is scored by, so the gap between two robots
    /// on the floor is the gap in the score: a hit makes the ghost surge three seconds ahead, and where the ghost was hit it waits.
    /// Kept in the profile as a short text (about 2.5 KB for 45 seconds).
    /// </summary>
    public sealed class CourseGhost
    {
        /// <summary>Positions a second.</summary>
        public const int Rate = 8;
        const byte Version = 1;
        /// <summary>No course is longer than this (positions, gates); a text claiming more is damaged.</summary>
        const int MaxSamples = 120 * Rate, MaxGates = 250;

        readonly List<Vec2> _at = new List<Vec2>();
        readonly List<float> _heading = new List<float>();
        readonly List<float> _gates = new List<float>();

        /// <summary>Gates reached in the whole run (its score).</summary>
        public int Passed => _gates.Count;
        /// <summary>Seconds on the clock the drive covers.</summary>
        public float Length => MathF.Max(0f, (_at.Count - 1) / (float)Rate);

        /// <summary>Reads a tick of the drive being recorded, after <see cref="DodgeCourse.Observe"/>. <paramref name="clock"/> is the time used, hits counted.</summary>
        public void Record(Vec2 pos, float heading, int passed, float clock)
        {
            while (_gates.Count < passed && _gates.Count < MaxGates) _gates.Add(MathF.Max(0f, clock));
            while (_at.Count < MaxSamples && _at.Count <= clock * Rate) { _at.Add(pos); _heading.Add(heading); } // time lost to a hit is spent standing still
        }

        /// <summary>Where the drive was after so much of the clock (its first or last place outside it).</summary>
        public void At(float clock, out Vec2 pos, out float heading)
        {
            if (_at.Count == 0) { pos = Vec2.Zero; heading = 0f; return; }
            float t = Math.Clamp(clock * Rate, 0f, _at.Count - 1);
            int i = Math.Min((int)t, _at.Count - 1), k = Math.Min(i + 1, _at.Count - 1);
            float f = t - i;
            pos = _at[i] + (_at[k] - _at[i]) * f;
            float turn = _heading[k] - _heading[i];
            turn -= MathF.Round(turn / Turn) * Turn; // the short way round
            heading = _heading[i] + turn * f;
        }

        const float Turn = 2f * MathF.PI;

        /// <summary>The clock when the drive reached its n-th gate (from 1); null when it never did.</summary>
        public float? GateAt(int n) => n >= 1 && n <= _gates.Count ? _gates[n - 1] : (float?)null;

        /// <summary>As text: a version, the positions (centimetres, and the heading in 256 steps), then the gates (hundredths of a second).</summary>
        public string Encode()
        {
            var b = new List<byte>(8 + _at.Count * 5 + _gates.Count * 2) { Version };
            void U16(int v) { b.Add((byte)v); b.Add((byte)(v >> 8)); }
            U16(_at.Count);
            for (int i = 0; i < _at.Count; i++)
            {
                U16((short)Math.Clamp((int)MathF.Round(_at[i].X * 100f), short.MinValue, short.MaxValue));
                U16((short)Math.Clamp((int)MathF.Round(_at[i].Y * 100f), short.MinValue, short.MaxValue));
                b.Add((byte)((int)MathF.Round(_heading[i] / Turn * 256f) & 255));
            }
            b.Add((byte)_gates.Count);
            foreach (float g in _gates) U16((int)Math.Clamp(MathF.Round(g * 100f), 0f, ushort.MaxValue));
            return Convert.ToBase64String(b.ToArray());
        }

        /// <summary>Reads <see cref="Encode"/>'s text; null for a damaged or edited one.</summary>
        public static CourseGhost Decode(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > (MaxSamples * 5 + MaxGates * 2 + 8) * 2) return null;
            byte[] b;
            try { b = Convert.FromBase64String(text); }
            catch (FormatException) { return null; }
            if (b.Length < 4 || b[0] != Version) return null;
            int U16(int at) => b[at] | b[at + 1] << 8;
            int n = U16(1), gatesAt = 3 + n * 5;
            if (n < 1 || n > MaxSamples || b.Length <= gatesAt || b.Length != gatesAt + 1 + b[gatesAt] * 2) return null;
            var g = new CourseGhost();
            for (int i = 0; i < n; i++)
            {
                int at = 3 + i * 5;
                g._at.Add(new Vec2((short)U16(at) / 100f, (short)U16(at + 2) / 100f));
                g._heading.Add(b[at + 4] / 256f * Turn);
            }
            float last = 0f;
            for (int i = 0; i < b[gatesAt]; i++)
            {
                float t = U16(gatesAt + 1 + i * 2) / 100f;
                if (t < last) return null; // gates come one after another
                g._gates.Add(last = t);
            }
            return g;
        }
    }
}
