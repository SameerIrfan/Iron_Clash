using System;
using System.Collections.Generic;
using System.Text;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;

namespace IronClash.Core.Net
{
    /// <summary>A connection that carries datagrams: they may be lost, repeated or arrive out of order.</summary>
    public interface IPacketLink
    {
        void Send(byte[] packet);
        /// <summary>The next packet that has arrived, or null.</summary>
        byte[] Receive();
        /// <summary>Starts afresh on whatever network there is now (the phone moved from Wi-Fi to mobile data).</summary>
        void Reopen();
    }

    /// <summary>Little-endian packet writer.</summary>
    public sealed class ByteWriter
    {
        readonly List<byte> _b = new List<byte>(512);
        public int Length => _b.Count;
        public byte[] ToArray() => _b.ToArray();
        public void U8(int v) => _b.Add((byte)v);
        public void U16(int v) { U8(v); U8(v >> 8); }
        public void U32(uint v) { U16((int)(v & 0xFFFF)); U16((int)(v >> 16)); }
        public void U64(ulong v) { U32((uint)v); U32((uint)(v >> 32)); }
        public void F32(float v) => U32((uint)BitConverter.SingleToInt32Bits(v));
        public void V2(Vec2 v) { F32(v.X); F32(v.Y); }
        public void Str(string s)
        {
            var bytes = Encoding.UTF8.GetBytes(s ?? "");
            if (bytes.Length > NetProtocol.MaxString) throw new ArgumentException("string too long for a packet");
            U8(bytes.Length);
            _b.AddRange(bytes);
        }
        public void PadTo(int size) { while (_b.Count < size) _b.Add(0); }
    }

    /// <summary>
    /// Packet reader that never throws on bad data: reading past the end (or an invalid value) sets <see cref="Ok"/> to
    /// false and returns zeros. Callers check Ok before using what they read.
    /// </summary>
    public sealed class ByteReader
    {
        readonly byte[] _b;
        int _p;
        public bool Ok { get; private set; } = true;
        public ByteReader(byte[] b) { _b = b ?? Array.Empty<byte>(); }
        public void Fail() => Ok = false;

        public int U8()
        {
            if (_p >= _b.Length) { Ok = false; return 0; }
            return _b[_p++];
        }
        public int U16() => U8() | (U8() << 8);
        public uint U32() => (uint)U16() | ((uint)U16() << 16);
        public ulong U64() => U32() | ((ulong)U32() << 32);
        public float F32()
        {
            float v = BitConverter.Int32BitsToSingle((int)U32());
            if (float.IsNaN(v) || float.IsInfinity(v)) { Ok = false; return 0f; }
            return v;
        }
        public Vec2 V2() { float x = F32(), y = F32(); return new Vec2(x, y); }
        public string Str()
        {
            int n = U8();
            if (n > NetProtocol.MaxString || _p + n > _b.Length) { Ok = false; return ""; }
            string s = Encoding.UTF8.GetString(_b, _p, n);
            _p += n;
            return s;
        }
        /// <summary>A value that must lie in 0..max (an enum or an index).</summary>
        public int Upto(int max)
        {
            int v = U8();
            if (v > max) { Ok = false; return 0; }
            return v;
        }
    }

    public enum PacketType : byte { Hello = 1, Wait = 2, Welcome = 3, Input = 4, Snapshot = 5, Bye = 6, Reject = 7, Room = 8 }

    /// <summary>A robot as it crosses the wire: ids only, so neither side can invent stats or pictures.</summary>
    public sealed class LoadoutSpec
    {
        public string Robot = "brawler_bolt";
        public int Level;
        public float Condition = 1f;
        public List<string> AddOns = new List<string>();
        public Progression.Customisation Paint;
        /// <summary>The parts in the four areas (PartSlot order): id, level and wear. Empty ids: stock parts.</summary>
        public string[] Parts = new string[PartDef.Count];
        public int[] PartLevels = new int[PartDef.Count];
        public float[] PartWear = new float[PartDef.Count];

        public void Write(ByteWriter w)
        {
            w.Str(Robot);
            w.U8(Level);
            w.F32(Condition);
            w.U8(AddOns.Count);
            foreach (var a in AddOns) w.Str(a);
            Progression.Cosmetics.Write(w, Paint);
            for (int i = 0; i < PartDef.Count; i++)
            {
                w.Str(Parts[i] ?? "");
                w.U8(PartLevels[i]);
                w.F32(PartWear[i]);
            }
        }

        public static LoadoutSpec Read(ByteReader r)
        {
            var s = new LoadoutSpec { Robot = r.Str(), Level = r.U8(), Condition = r.F32() };
            int n = r.Upto(RobotDef.AddOnSlots);
            for (int i = 0; i < n && r.Ok; i++) s.AddOns.Add(r.Str());
            s.Paint = Progression.Cosmetics.Read(r);
            for (int i = 0; i < PartDef.Count && r.Ok; i++)
            {
                s.Parts[i] = r.Str();
                s.PartLevels[i] = r.U8();
                s.PartWear[i] = r.F32();
            }
            return s;
        }

        /// <summary>The real loadout, or null with the reason when the ids are unknown or do not fit the robot.</summary>
        public RobotLoadout ToLoadout(out string error)
        {
            RobotDef def = null;
            foreach (var d in GameData.Robots) if (d.Id == Robot) def = d;
            if (def == null) { error = "Unknown robot"; return null; }
            var addOns = new List<AddOnDef>();
            foreach (var id in AddOns)
            {
                AddOnDef a;
                try { a = GameData.AddOnById(id); }
                catch (Exception) { a = null; }
                if (a == null) { error = "Unknown add-on"; return null; }
                addOns.Add(a);
            }
            error = GameData.ValidateAddOns(def, addOns);
            if (error != null) return null;
            var l = RobotLoadout.For(def, addOns.ToArray());
            l.RobotLevel = l.PrimaryLevel = Math.Min(Level, Progression.Upgrades.MaxLevel(def.Tier));
            l.Condition = FMath.Clamp(Condition, 0.01f, 1f);
            l.Parts = new PartFit[PartDef.Count];
            for (int i = 0; i < PartDef.Count; i++)
            {
                var slot = (PartSlot)i;
                var part = PartCatalogue.Stock(def, slot);
                if (!string.IsNullOrEmpty(Parts[i]))
                {
                    if (!PartCatalogue.TryGet(Parts[i], out part) || part.Slot != slot) { error = "Unknown part"; return null; }
                    if (!part.Fits(def)) { error = $"{part.Name} does not fit {def.Name}"; return null; }
                }
                float wear = PartWear[i];
                l.Parts[i] = new PartFit(part, Math.Min(PartLevels[i], Progression.Upgrades.MaxLevel(part.Tier)), float.IsNaN(wear) ? 0f : FMath.Clamp01(wear));
            }
            return l;
        }
    }

    /// <summary>
    /// The wire format. Nothing here is reliable by itself, so every packet stands alone: inputs repeat the last few ticks,
    /// snapshots carry the whole state, and events are sent until the client acknowledges them.
    /// </summary>
    public static class NetProtocol
    {
        public const uint Magic = 0x54434E49; // "INCT"
        public const int Version = 18; // 11: flair (underglow and trail) with the paint; 12: a third arena (Substation); 13: the Championship Cage; 14: flags; 15: mastery rank and finishes with the paint; 16: horns; 17: weapons follow the owner's models (reach, rear mounts, the end that fires); 18: robots start on the painted pads, and the Cage's pit is square
        public const int MaxString = 40;
        public const int MaxPacket = 1200;
        /// <summary>A Hello is padded to this size, so a forged one cannot make the server send more than it received.</summary>
        public const int HelloSize = 256;
        /// <summary>Each input packet repeats this many ticks, so a few lost packets in a row cost nothing.</summary>
        public const int InputRedundancy = 12;
        public const int SnapshotEvery = 2;                    // ticks: 25 a second
        public const int MaxEventsPerSnapshot = 20;
        public const float ReconnectSeconds = 15f;
        /// <summary>What a player is told who speaks to a match that is not there any more.</summary>
        public const string MatchOver = "match_over";
        /// <summary>Refused: the app and the server use different balance numbers (Tuning), so it would show a different fight.</summary>
        public const string NumbersDiffer = "numbers_differ";
        public const float InterpolationSeconds = 0.1f;
        public const float SmoothingSeconds = 0.1f;
        /// <summary>Lag compensation: weapons are judged at most this far in the past.</summary>
        public const float RewindSeconds = 0.15f;

        // ---- inputs: three bytes a tick
        static int Axis(float v) => (int)MathF.Round(FMath.Clamp(v, -1f, 1f) * 127f) & 0xFF;

        public static void WriteCmd(ByteWriter w, InputCmd c)
        {
            w.U8(Axis(c.MoveX));
            w.U8(Axis(c.MoveY));
            w.U8((int)c.Buttons & 0x0F);
        }

        public static InputCmd ReadCmd(ByteReader r)
        {
            float x = (sbyte)r.U8() / 127f, y = (sbyte)r.U8() / 127f;
            var move = new Vec2(x, y).ClampLength(1f); // a modified app cannot push the stick outside its circle
            return new InputCmd(move.X, move.Y, (InputButtons)(r.U8() & 0x0F));
        }

        /// <summary>What an input becomes after crossing the wire; the client predicts with exactly this.</summary>
        public static InputCmd Quantise(InputCmd c)
        {
            var w = new ByteWriter();
            WriteCmd(w, c);
            return ReadCmd(new ByteReader(w.ToArray()));
        }

        public static byte[] Hello(Hello h)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Hello);
            w.U32(Magic);
            w.U16(Version);
            w.U64(h.Token);
            w.U32(h.Numbers);
            h.Loadout.Write(w);
            w.U8((int)h.Mode);
            w.Str(h.Room);
            w.U8(h.Ready ? 1 : 0);
            w.Str(h.Name);
            w.PadTo(HelloSize);
            return w.ToArray();
        }

        public static bool ReadHello(byte[] packet, out Hello h)
        {
            h = null;
            if (packet == null || packet.Length < HelloSize || packet.Length > MaxPacket) return false;
            var r = new ByteReader(packet);
            if (r.U8() != (int)PacketType.Hello || r.U32() != Magic || r.U16() != Version) return false;
            h = new Hello { Token = r.U64(), Numbers = r.U32(), Loadout = LoadoutSpec.Read(r), Mode = (RoomMode)r.Upto((int)RoomMode.Rejoin), Room = r.Str(), Ready = r.Upto(1) == 1, Name = r.Str() };
            return r.Ok && h.Token != 0;
        }

        public static byte[] Room(RoomView v)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Room);
            w.Str(v.Code);
            w.U8((v.FoeHere ? 1 : 0) | (v.FoeReady ? 2 : 0));
            w.Str(v.FoeName);
            w.Str(v.FoeRobot);
            return w.ToArray();
        }

        public static RoomView ReadRoom(ByteReader r)
        {
            string code = r.Str();
            int flags = r.Upto(3);
            return new RoomView { Code = code, FoeHere = (flags & 1) != 0, FoeReady = (flags & 2) != 0, FoeName = r.Str(), FoeRobot = r.Str() };
        }

        public static byte[] Simple(PacketType type, ulong token = 0, string text = "")
        {
            var w = new ByteWriter();
            w.U8((int)type);
            w.U64(token);
            w.Str(text.Length > MaxString ? text.Substring(0, MaxString) : text);
            return w.ToArray();
        }

        // ---- match state
        static void WriteWeapon(ByteWriter w, WeaponSim s)
        {
            w.F32(s.Cooldown);
            w.F32(s.WindupTimer);
            w.F32(s.HitEventTimer);
            w.F32(s.PendingDealt);
            w.F32(s.PendingSoaked);
            w.F32(s.BiteTime);
            w.F32(s.Contact);
            w.U8((s.Winding ? 1 : 0) | (s.Firing ? 2 : 0));
        }

        static void ReadWeapon(ByteReader r, WeaponSim s)
        {
            s.Cooldown = r.F32();
            s.WindupTimer = r.F32();
            s.HitEventTimer = r.F32();
            s.PendingDealt = r.F32();
            s.PendingSoaked = r.F32();
            s.BiteTime = r.F32();
            s.Contact = r.F32();
            int flags = r.Upto(3);
            s.Winding = (flags & 1) != 0;
            s.Firing = (flags & 2) != 0;
        }

        static void WriteRobot(ByteWriter w, RobotSim s)
        {
            w.V2(s.Pos); w.V2(s.Vel); w.V2(s.Knock);
            w.F32(s.Heading); w.F32(s.Health); w.F32(s.Energy);
            w.F32(s.StunTimer); w.F32(s.StunImmunity);
            w.F32(s.SlowTimer); w.F32(s.SlowFraction);
            w.F32(s.BurnTimer); w.F32(s.BurnDps);
            w.F32(s.ExposedTimer); w.F32(s.UnbalanceTimer); w.F32(s.WallSlamTimer); w.F32(s.WallSlamDamage);
            w.F32(s.BoostCooldown); w.F32(s.HazardEventTimer);
            w.F32(s.DamageDealt); w.F32(s.DamageTaken); w.F32(s.EnvironmentDamageTaken); w.F32(s.PressureTime);
            w.U8((int)s.PrevButtons);
            w.U8((s.Disabled ? 1 : 0) | (s.BurnFromHazard ? 2 : 0) | (s.DriveSide < 0f ? 4 : 0) | (s.Fell ? 8 : 0));
            foreach (var wear in s.Wear) w.F32(wear);
            w.F32(s.StallTimer); w.F32(s.PowerCutTimer); w.F32(s.WeaponCutTimer);
            foreach (var t in s.SinceHit) w.F32(t);
            w.F32(s.ComboTimer); w.U8(Math.Min(255, s.Combo));
            if (s.Primary != null) WriteWeapon(w, s.Primary);
            foreach (var a in s.AddOnWeapons) WriteWeapon(w, a);
            foreach (var sh in s.Shields) w.F32(sh.Health);
        }

        static void ReadRobot(ByteReader r, RobotSim s)
        {
            s.Pos = r.V2(); s.Vel = r.V2(); s.Knock = r.V2();
            s.Heading = r.F32(); s.Health = r.F32(); s.Energy = r.F32();
            s.StunTimer = r.F32(); s.StunImmunity = r.F32();
            s.SlowTimer = r.F32(); s.SlowFraction = r.F32();
            s.BurnTimer = r.F32(); s.BurnDps = r.F32();
            s.ExposedTimer = r.F32(); s.UnbalanceTimer = r.F32(); s.WallSlamTimer = r.F32(); s.WallSlamDamage = r.F32();
            s.BoostCooldown = r.F32(); s.HazardEventTimer = r.F32();
            s.DamageDealt = r.F32(); s.DamageTaken = r.F32(); s.EnvironmentDamageTaken = r.F32(); s.PressureTime = r.F32();
            s.PrevButtons = (InputButtons)r.Upto(0x0F);
            int flags = r.Upto(15);
            s.Disabled = (flags & 1) != 0;
            s.BurnFromHazard = (flags & 2) != 0;
            s.DriveSide = (flags & 4) != 0 ? -1f : 1f;
            s.Fell = (flags & 8) != 0;
            for (int i = 0; i < s.Wear.Length; i++) s.Wear[i] = Math.Clamp(r.F32(), 0f, 1f);
            s.StallTimer = r.F32(); s.PowerCutTimer = r.F32(); s.WeaponCutTimer = r.F32();
            for (int i = 0; i < s.SinceHit.Length; i++) s.SinceHit[i] = Math.Clamp(r.F32(), 0f, 99f);
            s.ComboTimer = r.F32(); s.Combo = r.U8();
            if (s.Primary != null) ReadWeapon(r, s.Primary);
            foreach (var a in s.AddOnWeapons) ReadWeapon(r, a);
            foreach (var sh in s.Shields) sh.Health = r.F32();
        }

        public static void WriteState(ByteWriter w, MatchState s)
        {
            w.U32((uint)s.Tick);
            w.U8((int)s.Phase);
            w.F32(s.PhaseTimer);
            w.F32(s.FightTime);
            w.F32(s.FinalBlowElapsed);
            w.U8(s.Winner + 1);
            w.U8((int)s.Reason);
            w.U8((int)s.FinalBlow);
            w.U32(s.Rng.State);
            WriteRobot(w, s.Robots[0]);
            WriteRobot(w, s.Robots[1]);
        }

        /// <summary>Reads a state into <paramref name="s"/>, which must come from the same two loadouts.</summary>
        public static void ReadState(ByteReader r, MatchState s)
        {
            s.Tick = (int)(r.U32() & 0x7FFFFFFF);
            s.Phase = (MatchPhase)r.Upto((int)MatchPhase.Ended);
            s.PhaseTimer = r.F32();
            s.FightTime = r.F32();
            s.FinalBlowElapsed = r.F32();
            s.Winner = r.Upto(2) - 1;
            s.Reason = (WinReason)r.Upto((int)WinReason.Forfeit);
            s.FinalBlow = (FinalBlowRating)r.Upto((int)FinalBlowRating.Perfect);
            s.Rng.State = r.U32();
            ReadRobot(r, s.Robots[0]);
            ReadRobot(r, s.Robots[1]);
        }

        public static void WriteEvent(ByteWriter w, SimEvent e)
        {
            w.U8((int)e.Type);
            w.U8(e.Robot + 1);
            w.U8(e.Other + 1);
            w.F32(e.Amount);
            w.V2(e.Position);
            w.U8((int)e.Weapon);
            w.U8((int)e.Hazard);
            w.U8((int)e.Zone);
            w.F32(e.Absorbed);
        }

        public static SimEvent ReadEvent(ByteReader r) => new SimEvent
        {
            // Every kind: a duel in the Cage sends Eliminated for a robot that falls into the pit
            Type = (SimEventType)r.Upto(Enum.GetValues(typeof(SimEventType)).Length - 1),
            Robot = r.Upto(2) - 1,
            Other = r.Upto(2) - 1,
            Amount = r.F32(),
            Position = r.V2(),
            Weapon = (WeaponType)r.Upto(Enum.GetValues(typeof(WeaponType)).Length - 1),
            Hazard = (HazardType)r.Upto(Enum.GetValues(typeof(HazardType)).Length - 1),
            Zone = (HitZone)r.Upto(Enum.GetValues(typeof(HitZone)).Length - 1),
            Absorbed = r.F32(),
        };
    }
}
