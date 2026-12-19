using System;
using IronClash.Core.Data;
using IronClash.Core.Numerics;

namespace IronClash.Core.Combat
{
    /// <summary>How one of the sparring dummy's strikes went for the player.</summary>
    public enum SparOutcome
    {
        /// <summary>The strike missed: the player backed off or stepped out of its arc.</summary>
        Dodged,
        /// <summary>It landed on a shield, which took most of it.</summary>
        Blocked,
        /// <summary>It landed.</summary>
        Hit,
        /// <summary>The player struck back while the dummy's weapon was still recovering from a dodged strike.</summary>
        Punished,
    }

    /// <summary>
    /// The training dummy that strikes back (Appendix A, 6n). It stays bolted to the floor (<see cref="MatchState.Sparring"/>)
    /// but turns, at most <see cref="TurnDegrees"/> a second, to face the player; when the player comes within reach of its base
    /// weapon it readies a strike for <see cref="TellSeconds"/> (the client shows the tell), holding still, then strikes, then
    /// rests. It keeps score of the player's dodges, blocks and hits taken, and of dodges punished. No randomness, so a drill
    /// plays the same for the same moves.
    /// </summary>
    public sealed class SparringDummy
    {
        public const float TellSeconds = 0.8f;
        public const float RestSeconds = 1.2f;
        public const float TurnDegrees = 110f;
        /// <summary>A saw or a flamer runs this long a strike.</summary>
        public const float HoldSeconds = 1.0f;
        /// <summary>How far beyond its weapon's reach the dummy starts readying a strike.</summary>
        public const float Threat = 0.5f;
        /// <summary>After a dodge, a hit back within this long punishes it.</summary>
        public const float PunishSeconds = 1.2f;
        /// <summary>A burst strike is judged this long after it lands (the weapon's windup).</summary>
        const float Grace = 0.15f;

        readonly int _slot, _player;
        float _aim;
        bool _aimSet;
        float _tell = -1f;      // seconds into the tell, -1 none
        float _hold;            // seconds left holding a continuous weapon
        float _rest;
        // The strike being judged: when it is decided, and what it did so far
        float _judgeAt = float.MaxValue;
        float _dealt, _soaked;
        bool _touched;
        float _punishUntil = -1f;

        public int Thrown, Dodged, Blocked, Hits, Punished;
        /// <summary>Called for each strike's outcome, and for each punished dodge.</summary>
        public Action<SparOutcome> OnOutcome;

        public SparringDummy(int slot = 1, int player = 0) { _slot = slot; _player = player; }

        /// <summary>How far the tell has come, 0..1 (0 when the dummy is not readying a strike).</summary>
        public float Tell => _tell < 0f ? 0f : FMath.Clamp01(_tell / TellSeconds);
        /// <summary>The dummy's strike is under way (from the end of the tell until it is judged).</summary>
        public bool Striking => _judgeAt < float.MaxValue;
        /// <summary>Resting after a strike: it will not ready another until this is over (the moment to get in close).</summary>
        public float Resting => _tell < 0f && _hold <= 0f && !Striking ? MathF.Max(MathF.Max(0f, _rest), _cool) : 0f;
        float _cool;

        public InputCmd Think(MatchState s)
        {
            var me = s.Robots[_slot];
            var foe = s.Robots[_player];
            const float dt = SimConstants.Dt;
            if (!_aimSet) { _aim = me.Heading; _aimSet = true; }
            if (s.Phase != MatchPhase.Fighting || me.Primary == null) return Face(_aim);

            var w = me.Primary;
            _cool = MathF.Max(0f, w.Cooldown);
            var buttons = InputButtons.None;
            if (_hold > 0f)
            {
                _hold -= dt;
                buttons = InputButtons.Primary;
                if (_hold <= 0f) _rest = RestSeconds;
            }
            else if (_tell >= 0f)
            {
                _tell += dt;
                if (_tell >= TellSeconds)
                {
                    _tell = -1f;
                    buttons = InputButtons.Primary;
                    Thrown++;
                    _dealt = _soaked = 0f;
                    _touched = false;
                    if (w.Def.Mode == DamageMode.Burst)
                    {
                        _judgeAt = s.FightTime + w.Def.Windup + Grace;
                        _rest = RestSeconds;
                    }
                    else
                    {
                        _hold = HoldSeconds - dt;
                        _judgeAt = s.FightTime + HoldSeconds + Grace;
                    }
                }
            }
            else
            {
                if (_rest > 0f) _rest -= dt;
                // Turn towards the player, slower than a robot can: circling round it works
                float want = (foe.Pos - me.Pos).ToHeading();
                _aim = FMath.RotateTowards(_aim, want, TurnDegrees * (MathF.PI / 180f) * dt);
                bool ready = _rest <= 0f && !Striking && w.Cooldown <= 0f && me.Energy >= w.Def.EnergyCost && foe.InPlay && !foe.Disabled;
                if (ready && Vec2.Distance(me.Pos, foe.Pos) <= me.Def.Front + w.Def.Range + foe.Radius + Threat)
                    _tell = 0f;
            }
            var cmd = Face(_aim);
            cmd.Buttons = buttons;
            return cmd;
        }

        static InputCmd Face(float heading)
        {
            var f = Vec2.FromHeading(heading);
            return new InputCmd(f.X, f.Y, InputButtons.None);
        }

        /// <summary>Reads the tick's events (after <see cref="Simulation.Step(MatchState, InputCmd[])"/>) to judge strikes.</summary>
        public void Observe(MatchState s)
        {
            foreach (var e in s.Events)
            {
                bool mine = (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) && e.Robot == _slot && e.Other == _player;
                if (mine && Striking)
                {
                    _touched = true;
                    _dealt += e.Amount;
                    _soaked += e.Absorbed;
                }
                bool theirs = (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) && e.Robot == _player && e.Other == _slot;
                if (theirs && _punishUntil >= 0f && s.FightTime <= _punishUntil)
                {
                    _punishUntil = -1f;
                    Punished++;
                    OnOutcome?.Invoke(SparOutcome.Punished);
                }
            }
            if (_punishUntil >= 0f && s.FightTime > _punishUntil) _punishUntil = -1f;
            if (!Striking || s.FightTime < _judgeAt) return;
            _judgeAt = float.MaxValue;
            SparOutcome o;
            if (!_touched) { o = SparOutcome.Dodged; Dodged++; _punishUntil = s.FightTime + PunishSeconds; }
            else if (_soaked >= _dealt) { o = SparOutcome.Blocked; Blocked++; }
            else { o = SparOutcome.Hit; Hits++; }
            OnOutcome?.Invoke(o);
        }
    }
}
