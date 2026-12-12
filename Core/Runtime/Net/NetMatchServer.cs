using System;
using System.Collections.Generic;
using IronClash.Core.Combat;

namespace IronClash.Core.Net
{
    /// <summary>
    /// One match on the server: the referee. It takes nothing from a phone but inputs, runs the shared simulation at 50 Hz
    /// and reports the result. It knows nothing about sockets; whoever hosts it passes packets in and out.
    /// </summary>
    public sealed class NetMatchServer
    {
        const int Ring = 256;
        const int History = 32;
        /// <summary>Inputs further ahead than this are ignored (a client cannot queue up a whole match).</summary>
        const int MaxLead = 100;
        /// <summary>A robot whose player has gone quiet keeps its last input this long, then stands still.</summary>
        const int CoastTicks = 25;

        sealed class Peer
        {
            public ulong Token;
            public readonly InputCmd[] Inputs = new InputCmd[Ring];
            public readonly int[] InputTick = new int[Ring];
            /// <summary>How many ticks in the past this player saw the opponent when making each input.</summary>
            public readonly float[] LookBack = new float[Ring];
            public float LastLookBack;
            public InputCmd Last;
            public int Newest;
            public int LastHeard;
            public bool Left;
            public uint AckedEvents;
        }

        public readonly MatchState State;
        public readonly int ArenaIndex;
        public readonly LoadoutSpec[] Specs;
        readonly Peer[] _peers = new Peer[2];
        readonly BotBrain[] _bots = new BotBrain[2];
        readonly List<SimEvent> _events = new List<SimEvent>();
        readonly Pose[,] _history = new Pose[2, History];
        readonly Pose?[] _seen = new Pose?[2];
        int _ticks;

        /// <summary>The longest rewind in ticks (0 turns lag compensation off).</summary>
        public float MaxRewind { get; set; } = NetProtocol.RewindSeconds * SimConstants.TickRate;
        /// <summary>Where the player's opponent stood when their weapons were judged on the last tick; null for where it was.</summary>
        public Pose? Seen(int slot) => _seen[slot];

        /// <summary>Inputs that had not arrived in time, and how many were needed (for tuning).</summary>
        public int MissedInputs { get; private set; }
        public int NeededInputs { get; private set; }
        public bool IsOver => State.IsOver;

        /// <summary>A token of 0 makes that robot an AI's.</summary>
        public NetMatchServer(int arenaIndex, LoadoutSpec a, LoadoutSpec b, ulong tokenA, ulong tokenB, uint seed, BotDifficulty bot = BotDifficulty.Normal)
        {
            ArenaIndex = arenaIndex;
            Specs = new[] { a, b };
            var la = a.ToLoadout(out string errA);
            var lb = b.ToLoadout(out string errB);
            if (la == null || lb == null) throw new ArgumentException(errA ?? errB);
            State = Simulation.CreateMatch(Arenas.All[arenaIndex], la, lb, seed);
            Remember();
            var tokens = new[] { tokenA, tokenB };
            for (int i = 0; i < 2; i++)
            {
                if (tokens[i] == 0) _bots[i] = new BotBrain(i, bot, seed + (uint)i);
                else
                {
                    _peers[i] = new Peer { Token = tokens[i] };
                    for (int k = 0; k < Ring; k++) _peers[i].InputTick[k] = -1;
                }
            }
        }

        public int SlotOf(ulong token)
        {
            for (int i = 0; i < 2; i++) if (_peers[i] != null && _peers[i].Token == token) return i;
            return -1;
        }

        public byte[] Welcome(int slot)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Welcome);
            w.U16(NetProtocol.Version);
            w.U8(slot);
            w.U8(ArenaIndex);
            Specs[0].Write(w);
            Specs[1].Write(w);
            return w.ToArray();
        }

        /// <summary>The token and kind of a client packet, so a host can route it (false: not a client packet).</summary>
        public static bool Peek(byte[] packet, out PacketType type, out ulong token)
        {
            type = 0;
            token = 0;
            if (packet == null || packet.Length < 9 || packet.Length > NetProtocol.MaxPacket) return false;
            var r = new ByteReader(packet);
            type = (PacketType)r.U8();
            if (type != PacketType.Input && type != PacketType.Bye) return false;
            token = r.U64();
            return r.Ok;
        }

        /// <summary>Takes an input or goodbye packet. Anything malformed, or from a stranger, is ignored.</summary>
        public void Receive(byte[] packet)
        {
            if (!Peek(packet, out var type, out ulong token)) return;
            int slot = SlotOf(token);
            if (slot < 0) return;
            var p = _peers[slot];
            if (type == PacketType.Bye)
            {
                p.Left = true;
                return;
            }
            var r = new ByteReader(packet);
            r.U8();
            r.U64();
            uint ack = r.U32();
            int newest = (int)(r.U32() & 0x7FFFFFFF);
            float lookBack = r.U8() * 0.25f;
            int n = r.Upto(NetProtocol.InputRedundancy);
            var cmds = new InputCmd[n];
            for (int i = 0; i < n; i++) cmds[i] = NetProtocol.ReadCmd(r);
            if (!r.Ok) return;

            p.LastHeard = _ticks;
            if (ack > p.AckedEvents && ack <= (uint)_events.Count) p.AckedEvents = ack;
            for (int i = 0; i < n; i++)
            {
                int tick = newest - i;
                if (tick <= State.Tick || tick > State.Tick + MaxLead) continue; // already played, or absurdly early
                if (p.InputTick[tick % Ring] != tick) p.LookBack[tick % Ring] = lookBack;
                p.Inputs[tick % Ring] = cmds[i];
                p.InputTick[tick % Ring] = tick;
                if (tick > p.Newest) p.Newest = tick;
            }
        }

        InputCmd Take(int slot, int tick)
        {
            var p = _peers[slot];
            if (p == null) return _bots[slot].Think(State);
            NeededInputs++;
            if (p.InputTick[tick % Ring] == tick)
            {
                p.LastLookBack = p.LookBack[tick % Ring];
                return p.Last = p.Inputs[tick % Ring];
            }
            MissedInputs++;
            if (_ticks - p.LastHeard > CoastTicks) return p.Last = InputCmd.Idle;
            var held = p.Last;
            held.Buttons &= ~(InputButtons.Boost | InputButtons.FinalBlowTap); // one-shot presses never repeat by themselves
            return held;
        }

        void Remember()
        {
            for (int i = 0; i < 2; i++) _history[i, State.Tick % History] = Pose.Of(State.Robots[i]);
        }

        /// <summary>
        /// Lag compensation: where the opponent was on this player's screen, at most <see cref="MaxRewind"/> ago. The player's
        /// own claim is only a wish within that limit. An AI sees the present.
        /// </summary>
        Pose? Rewound(int slot)
        {
            var p = _peers[slot];
            if (p == null || MaxRewind <= 0f) return null;
            float at = Math.Max(0f, State.Tick - Math.Min(p.LastLookBack, MaxRewind));
            int t = (int)at;
            if (t >= State.Tick) return Pose.Of(State.Robots[1 - slot]);
            return Pose.Between(_history[1 - slot, t % History], _history[1 - slot, (t + 1) % History], at - t);
        }

        /// <summary>Advances the match by one tick (call 50 times a second once both players are in).</summary>
        public void Tick()
        {
            _ticks++;
            if (State.IsOver) return;
            int tick = State.Tick + 1;
            var a = Take(0, tick);
            var b = Take(1, tick);
            _seen[0] = Rewound(0);
            _seen[1] = Rewound(1);
            Simulation.Step(State, a, b, _seen[0], _seen[1]);
            Remember();
            for (int i = 0; i < 2; i++)
            {
                var p = _peers[i];
                if (p == null || State.IsOver) continue;
                if (p.Left || _ticks - p.LastHeard > NetProtocol.ReconnectSeconds * SimConstants.TickRate) Simulation.Forfeit(State, i);
            }
            _events.AddRange(State.Events);
        }

        /// <summary>The state for one player, with every event that player has not acknowledged yet.</summary>
        public byte[] Snapshot(int slot)
        {
            var p = _peers[slot];
            var w = new ByteWriter();
            w.U8((int)PacketType.Snapshot);
            NetProtocol.WriteState(w, State);
            // How far ahead this player's inputs are arriving, so its clock can run just early enough
            w.U8(Math.Max(-100, Math.Min(100, p.Newest - State.Tick)) + 128);
            var foe = _peers[1 - slot];
            NetProtocol.WriteCmd(w, foe != null ? foe.Last : InputCmd.Idle);
            w.U8(foe == null ? 0 : Math.Min(255, (_ticks - foe.LastHeard) * 10 / SimConstants.TickRate)); // tenths of a second
            w.U32(p.AckedEvents);
            int n = Math.Min(NetProtocol.MaxEventsPerSnapshot, _events.Count - (int)p.AckedEvents);
            w.U8(n);
            for (int i = 0; i < n; i++) NetProtocol.WriteEvent(w, _events[(int)p.AckedEvents + i]);
            return w.ToArray();
        }
    }
}
