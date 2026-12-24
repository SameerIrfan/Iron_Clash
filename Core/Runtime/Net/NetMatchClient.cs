using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Numerics;

namespace IronClash.Core.Net
{
    /// <summary>
    /// One player's end of a match. Their own robot answers at once (prediction); every snapshot corrects it by replaying
    /// the inputs the server has not played yet, and the correction is blended in over about 100 ms. The opponent is drawn
    /// about 100 ms in the past, between snapshots. <see cref="View"/> is what the game shows: the player is always robot 0.
    /// </summary>
    public sealed class NetMatchClient
    {
        const int Ring = 256;
        /// <summary>Inputs should reach the server this many ticks before they are played.</summary>
        const int WantedMargin = 2, TooEarlyMargin = 4;
        /// <summary>With no news from the server for this long, stop predicting further ahead.</summary>
        const int MaxAhead = 60;
        /// <summary>After a hitch the clock makes up at most this many ticks at once.</summary>
        const int MaxCatchUp = 15;
        const InputButtons OneShot = InputButtons.Boost | InputButtons.FinalBlowTap;
        const float SnapDistance = 3f;

        public readonly ulong Token;
        readonly Hello _hello;
        readonly InputCmd[] _inputs = new InputCmd[Ring];
        readonly List<(int tick, RobotSim robot)> _foe = new List<(int, RobotSim)>();
        readonly List<SimEvent> _incoming = new List<SimEvent>();
        readonly Queue<int> _margins = new Queue<int>();
        MatchState _auth, _predicted;
        InputCmd _foeInput;
        uint _eventsSeen;
        InputButtons _heldOver;
        int _tick, _sinceAdjust, _helloTimer;
        double _foeTick;
        /// <summary>How many ticks before the player's own clock the opponent on screen was: as drawn, and when the last input was made.</summary>
        double _drawnBack, _inputBack;
        Vec2 _error;
        float _headingError;

        public bool Welcomed { get; private set; }
        public bool Waiting { get; private set; }
        /// <summary>How often the server has said "still waiting"; while this grows, it is alive.</summary>
        public int WaitReplies { get; private set; }
        public string Rejected { get; private set; }
        /// <summary>The private room, once the server has let the player in; null when matched with anyone.</summary>
        public RoomView Room { get; private set; }
        /// <summary>The player has pressed Ready in the room.</summary>
        public bool Ready => _hello.Ready;
        public int Slot { get; private set; }
        public int ArenaIndex { get; private set; }
        public LoadoutSpec Mine { get; private set; }
        public LoadoutSpec Theirs { get; private set; }
        /// <summary>True once the first snapshot is in and the match can be shown.</summary>
        public bool Playing => _auth != null && _tick > 0;
        /// <summary>The match as this player sees it (robot 0 is theirs). Events holds what happened this tick.</summary>
        public MatchState View { get; private set; }

        // For tuning and tests
        public int Corrections { get; private set; }
        public float LastCorrection { get; private set; }
        public float WorstCorrection { get; private set; }
        public double TotalCorrection { get; private set; }
        public int Snapshots { get; private set; }
        /// <summary>How many ticks the player's clock runs ahead of the last snapshot.</summary>
        public int TicksAhead => Playing ? _tick - _auth.Tick : 0;
        /// <summary>Ticks since the last snapshot arrived.</summary>
        public int Silence { get; private set; }
        /// <summary>Seconds since the server last heard from the opponent.</summary>
        public float FoeSilence { get; private set; }
        /// <summary>The server does not have this match any more.</summary>
        public bool Gone { get; private set; }

        public NetMatchClient(ulong token, LoadoutSpec loadout, RoomMode mode = RoomMode.Anyone, string room = "", string name = "")
        {
            Token = token;
            _hello = new Hello { Token = token, Loadout = loadout, Mode = mode, Room = room ?? "", Name = name ?? "" };
        }

        public void SetReady(bool ready)
        {
            if (_hello.Ready == ready) return;
            _hello.Ready = ready;
            _helloTimer = 0; // say so at once
        }

        // ---------------------------------------------------------------- receiving

        public void Receive(byte[] packet)
        {
            if (packet == null || packet.Length == 0 || packet.Length > NetProtocol.MaxPacket) return;
            var r = new ByteReader(packet);
            switch ((PacketType)r.U8())
            {
                case PacketType.Wait: Waiting = true; WaitReplies++; break;
                case PacketType.Room:
                    var room = NetProtocol.ReadRoom(r);
                    if (!r.Ok || Welcomed) break;
                    Waiting = true;
                    WaitReplies++;
                    if (Room != null && Room.FoeHere && !room.FoeHere) SetReady(false); // ready for that opponent, not for the next one
                    Room = room;
                    _hello.Mode = RoomMode.Return; // in from now on: after a dropout the room may have to be made again
                    break;
                case PacketType.Reject:
                    ulong whose = r.U64();
                    string why = r.Str();
                    if (!r.Ok) break;
                    if (!Welcomed) Rejected = why;
                    else if (whose == Token && why == NetProtocol.MatchOver) Gone = true;
                    break;
                case PacketType.Welcome: ReadWelcome(r); break;
                case PacketType.Snapshot: ReadSnapshot(r); break;
            }
        }

        void ReadWelcome(ByteReader r)
        {
            if (Welcomed) return;
            if (r.U16() != NetProtocol.Version) return;
            int slot = r.Upto(1);
            int arena = r.Upto(Arenas.All.Count - 1);
            var a = LoadoutSpec.Read(r);
            var b = LoadoutSpec.Read(r);
            if (!r.Ok) return;
            var la = a.ToLoadout(out _);
            var lb = b.ToLoadout(out _);
            if (la == null || lb == null) return;
            Slot = slot;
            ArenaIndex = arena;
            Mine = slot == 0 ? a : b;
            Theirs = slot == 0 ? b : a;
            _predicted = Simulation.CreateMatch(Arenas.All[arena], la, lb, 1);
            View = Simulation.CreateMatch(Arenas.All[arena], slot == 0 ? la : lb, slot == 0 ? lb : la, 1);
            Welcomed = true;
            Waiting = false;
        }

        void ReadSnapshot(ByteReader r)
        {
            if (!Welcomed) return;
            var s = (_auth ?? _predicted).Clone();
            NetProtocol.ReadState(r, s);
            int margin = r.U8() - 128;
            var foeInput = NetProtocol.ReadCmd(r);
            float foeSilence = r.U8() / 10f;
            uint first = r.U32();
            int n = r.Upto(NetProtocol.MaxEventsPerSnapshot);
            var events = new SimEvent[n];
            for (int i = 0; i < n; i++) events[i] = NetProtocol.ReadEvent(r);
            if (!r.Ok) return;

            // A restarted app joins in the middle: what it missed is over, it listens from here
            if (_auth == null) _eventsSeen = first;
            // Events come in order and exactly once, whatever the packets did
            for (int i = 0; i < n; i++)
                if (first + (uint)i == _eventsSeen) { _incoming.Add(events[i]); _eventsSeen++; }

            if (_auth != null && s.Tick <= _auth.Tick) return; // old or repeated
            bool firstState = _auth == null;
            _auth = s;
            _foeInput = foeInput;
            FoeSilence = foeSilence;
            _foeInput.Buttons &= ~OneShot;
            Snapshots++;
            Silence = 0;
            // Right after a change of pace the margins still describe the old one: wait for the round trip
            if (_sinceAdjust > TicksAhead + 4) _margins.Enqueue(margin);
            while (_margins.Count > 12) _margins.Dequeue();
            _foe.Add((s.Tick, s.Robots[1 - Slot].Clone()));
            while (_foe.Count > 40) _foe.RemoveAt(0);

            if (firstState)
            {
                _tick = s.Tick + 6;
                _foeTick = s.Tick - NetProtocol.InterpolationSeconds * SimConstants.TickRate;
                _predicted = s.Clone();
                for (int t = s.Tick + 1; t <= _tick; t++) StepPredicted(t);
                return;
            }
            Reconcile();
        }

        /// <summary>Takes the server's word, replays what it has not played yet, and keeps the difference to blend away.</summary>
        void Reconcile()
        {
            var before = _predicted.Robots[Slot];
            var beforePos = before.Pos;
            float beforeHeading = before.Heading;
            _predicted = _auth.Clone();
            if (_tick < _auth.Tick) _tick = _auth.Tick; // we fell behind the server: catch up
            for (int t = _auth.Tick + 1; t <= _tick; t++) StepPredicted(t);
            var after = _predicted.Robots[Slot];
            var d = beforePos - after.Pos;
            LastCorrection = d.Length;
            TotalCorrection += LastCorrection;
            if (LastCorrection > 0.01f) Corrections++;
            if (LastCorrection > WorstCorrection) WorstCorrection = LastCorrection;
            _error += d;
            _headingError += FMath.WrapAngle(beforeHeading - after.Heading);
            if (_error.Length > SnapDistance) { _error = Vec2.Zero; _headingError = 0f; }
        }

        void StepPredicted(int tick)
        {
            var mine = _inputs[tick % Ring];
            if (Slot == 0) Simulation.Step(_predicted, mine, _foeInput);
            else Simulation.Step(_predicted, _foeInput, mine);
        }

        // ---------------------------------------------------------------- playing

        /// <summary>
        /// One 50 Hz tick of the player's clock with their input. The clock occasionally runs extra ticks (after a hitch, or
        /// when the connection slows) or skips one, so inputs keep reaching the server just in time.
        /// </summary>
        public void Tick(InputCmd input)
        {
            if (View != null) View.Events.Clear();
            if (!Playing) return;
            Silence++;
            int steps = 1;
            _sinceAdjust++;
            if (_margins.Count >= 2)
            {
                int worst = int.MaxValue;
                foreach (var m in _margins) worst = Math.Min(worst, m);
                if (worst < WantedMargin) { steps = 1 + Math.Min(MaxCatchUp, WantedMargin - worst); _sinceAdjust = 0; _margins.Clear(); }
                else if (worst > TooEarlyMargin && _margins.Count >= 10) { steps = 0; _sinceAdjust = 0; _margins.Clear(); }
            }
            if (_tick + steps > _auth.Tick + MaxAhead) steps = 0;
            if (steps > 0) _inputBack = _drawnBack + steps - 1; // the input answers the picture drawn before it

            var cmd = NetProtocol.Quantise(input);
            cmd.Buttons |= _heldOver;
            _heldOver = steps == 0 ? cmd.Buttons & OneShot : InputButtons.None; // a press on a skipped tick counts on the next
            for (int i = 0; i < steps; i++)
            {
                _tick++;
                var c = cmd;
                if (i > 0) c.Buttons &= ~OneShot;
                _inputs[_tick % Ring] = c;
                StepPredicted(_tick);
                // The player's own swings and boosts show at once; everything else waits for the server's word
                foreach (var e in _predicted.Events)
                    if (e.Robot == Slot && Predicted(e.Type)) View.Events.Add(Mirror(e));
            }
            foreach (var e in _incoming)
                if (!(e.Robot == Slot && Predicted(e.Type))) View.Events.Add(Mirror(e));
            _incoming.Clear();
            _foeTick += 1;
            BuildView();
        }

        static bool Predicted(SimEventType t) => t == SimEventType.WeaponSwing || t == SimEventType.Boost;

        int MirrorSlot(int s) => s < 0 || Slot == 0 ? s : 1 - s;

        SimEvent Mirror(SimEvent e)
        {
            e.Robot = MirrorSlot(e.Robot);
            e.Other = MirrorSlot(e.Other);
            return e;
        }

        void BuildView()
        {
            float keep = MathF.Exp(-SimConstants.Dt / NetProtocol.SmoothingSeconds);
            _error = _error * keep;
            _headingError *= keep;

            View.Tick = _tick;
            View.Phase = _auth.Phase;
            View.Winner = MirrorSlot(_auth.Winner);
            View.Reason = _auth.Reason;
            // The snapshot does not carry the loser: in a duel destroyed (or into the pit) it is the other robot
            View.Loser = View.Winner >= 0 && _auth.Reason == WinReason.Destroyed ? 1 - View.Winner : -1;
            View.FinalBlow = _auth.FinalBlow;
            bool same = _predicted.Phase == _auth.Phase;
            View.PhaseTimer = same ? _predicted.PhaseTimer : _auth.PhaseTimer;
            View.FightTime = _predicted.FightTime;
            View.FinalBlowElapsed = same ? _predicted.FinalBlowElapsed : _auth.FinalBlowElapsed;

            // Mine: where I predict I am, with the server's word on health and shields
            var me = View.Robots[0];
            Copy(_predicted.Robots[Slot], me);
            var truth = _auth.Robots[Slot];
            me.Health = truth.Health;
            me.Disabled = truth.Disabled;
            me.Fell = truth.Fell;
            me.DamageDealt = truth.DamageDealt;
            me.DamageTaken = truth.DamageTaken;
            for (int i = 0; i < me.Shields.Length; i++) me.Shields[i].Health = truth.Shields[i].Health;
            me.Pos += _error;
            me.Heading += _headingError;

            // Theirs: a little in the past, between two snapshots
            double want = _auth.Tick + Silence - NetProtocol.InterpolationSeconds * SimConstants.TickRate;
            _foeTick += Math.Max(-0.5, Math.Min(0.5, (want - _foeTick) * 0.1));
            int k = _foe.Count - 1;
            while (k > 0 && _foe[k].tick > _foeTick) k--;
            var from = _foe[k];
            var foe = View.Robots[1];
            Copy(from.robot, foe);
            if (k + 1 < _foe.Count)
            {
                var to = _foe[k + 1];
                float f = FMath.Clamp01((float)((_foeTick - from.tick) / Math.Max(1, to.tick - from.tick)));
                foe.Pos = from.robot.Pos + (to.robot.Pos - from.robot.Pos) * f;
                foe.Heading = from.robot.Heading + FMath.WrapAngle(to.robot.Heading - from.robot.Heading) * f;
            }
            _drawnBack = _tick - Math.Max(_foe[0].tick, Math.Min(_foeTick, _foe[_foe.Count - 1].tick));
            // Health is never late: bars show the latest the server said
            var latest = _auth.Robots[1 - Slot];
            foe.Health = latest.Health;
            foe.Disabled = latest.Disabled;
            foe.Fell = latest.Fell;
            foe.DamageDealt = latest.DamageDealt;
            foe.DamageTaken = latest.DamageTaken;
            for (int i = 0; i < foe.Shields.Length; i++) foe.Shields[i].Health = latest.Shields[i].Health;
        }

        static void Copy(RobotSim from, RobotSim to)
        {
            to.Pos = from.Pos; to.Vel = from.Vel; to.Knock = from.Knock;
            to.Heading = from.Heading; to.Health = from.Health; to.Energy = from.Energy;
            to.StunTimer = from.StunTimer; to.StunImmunity = from.StunImmunity;
            to.SlowTimer = from.SlowTimer; to.SlowFraction = from.SlowFraction;
            to.BurnTimer = from.BurnTimer; to.BurnDps = from.BurnDps; to.BurnFromHazard = from.BurnFromHazard;
            to.ExposedTimer = from.ExposedTimer; to.UnbalanceTimer = from.UnbalanceTimer;
            to.WallSlamTimer = from.WallSlamTimer; to.WallSlamDamage = from.WallSlamDamage;
            to.BoostCooldown = from.BoostCooldown; to.Disabled = from.Disabled; to.Fell = from.Fell;
            to.PrevButtons = from.PrevButtons; to.HazardEventTimer = from.HazardEventTimer;
            to.DamageDealt = from.DamageDealt; to.DamageTaken = from.DamageTaken;
            to.EnvironmentDamageTaken = from.EnvironmentDamageTaken; to.PressureTime = from.PressureTime;
            to.RearDamageDealt = from.RearDamageDealt; to.SideDamageDealt = from.SideDamageDealt;
            Array.Copy(from.SinceHit, to.SinceHit, to.SinceHit.Length);
            to.Combo = from.Combo; to.ComboTimer = from.ComboTimer;
            if (to.Primary != null) Copy(from.Primary, to.Primary);
            for (int i = 0; i < to.AddOnWeapons.Length; i++) Copy(from.AddOnWeapons[i], to.AddOnWeapons[i]);
            for (int i = 0; i < to.Shields.Length; i++) to.Shields[i].Health = from.Shields[i].Health;
        }

        static void Copy(WeaponSim from, WeaponSim to)
        {
            to.Cooldown = from.Cooldown; to.WindupTimer = from.WindupTimer; to.Winding = from.Winding;
            to.Firing = from.Firing; to.HitEventTimer = from.HitEventTimer;
            to.PendingDealt = from.PendingDealt; to.PendingSoaked = from.PendingSoaked;
            to.BiteTime = from.BiteTime;
            to.Contact = from.Contact;
        }

        // ---------------------------------------------------------------- sending

        /// <summary>The packet to send this tick, or null: a hello until the match starts, then inputs.</summary>
        public byte[] Outgoing()
        {
            if (!Playing)
            {
                // Hello twice a second until the server has answered with a state
                return _helloTimer++ % (SimConstants.TickRate / 2) == 0 ? NetProtocol.Hello(_hello) : null;
            }
            var w = new ByteWriter();
            w.U8((int)PacketType.Input);
            w.U64(Token);
            w.U32(_eventsSeen);
            w.U32((uint)_tick);
            w.U8((int)Math.Round(Math.Max(0, Math.Min(63, _inputBack)) * 4)); // quarter ticks
            int n = Math.Min(NetProtocol.InputRedundancy, _tick);
            w.U8(n);
            for (int i = 0; i < n; i++) NetProtocol.WriteCmd(w, _inputs[(_tick - i) % Ring]);
            return w.ToArray();
        }

        public byte[] Goodbye() => NetProtocol.Simple(PacketType.Bye, Token);
    }

    /// <summary>
    /// A bad connection on demand: delays, jitter, loss, repeats and reordering, from a fixed seed. Used by the tests and by
    /// the game's -netlag and -netloss flags.
    /// </summary>
    public sealed class BadLink
    {
        readonly List<(double due, byte[] packet)> _flight = new List<(double, byte[])>();
        readonly double _delay, _jitter;
        readonly float _loss, _repeat;
        DetRandom _rng;

        /// <param name="delaySeconds">One way. A player's ping is twice this.</param>
        public BadLink(double delaySeconds, double jitterSeconds, float loss, float repeat, uint seed)
        {
            _delay = delaySeconds;
            _jitter = jitterSeconds;
            _loss = loss;
            _repeat = repeat;
            _rng = new DetRandom(seed);
        }

        public void Send(byte[] packet, double now)
        {
            if (packet == null || _rng.NextFloat() < _loss) return;
            _flight.Add((now + _delay + _rng.NextFloat() * _jitter, packet));
            if (_rng.NextFloat() < _repeat) _flight.Add((now + _delay + _rng.NextFloat() * _jitter, packet));
        }

        public byte[] Receive(double now)
        {
            int best = -1;
            for (int i = 0; i < _flight.Count; i++)
                if (_flight[i].due <= now && (best < 0 || _flight[i].due < _flight[best].due)) best = i;
            if (best < 0) return null;
            var p = _flight[best].packet;
            _flight.RemoveAt(best);
            return p;
        }
    }
}
