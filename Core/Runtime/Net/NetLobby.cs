using System;
using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Social;

namespace IronClash.Core.Net
{
    /// <summary>How a player wants to be matched.</summary>
    public enum RoomMode : byte
    {
        /// <summary>Whoever is waiting.</summary>
        Anyone = 0,
        /// <summary>A new private room with this code.</summary>
        Create = 1,
        /// <summary>A room that must exist.</summary>
        Join = 2,
        /// <summary>The room the player was in (a rematch, or a reconnect): made again if it is gone.</summary>
        Return = 3,
        /// <summary>A match already being played (the app was closed): never a place in the lobby.</summary>
        Rejoin = 4,
    }

    /// <summary>What a player says when they arrive, repeated while they wait.</summary>
    public sealed class Hello
    {
        public ulong Token;
        public LoadoutSpec Loadout = new LoadoutSpec();
        public string Name = "";
        public RoomMode Mode;
        public string Room = "";
        public bool Ready;
        /// <summary>The fight numbers the player's app uses (Tuning.Fingerprint).</summary>
        public uint Numbers = Tuning.Fingerprint;
    }

    /// <summary>A private room as one of its players sees it.</summary>
    public sealed class RoomView
    {
        public string Code;
        public bool FoeHere, FoeReady;
        public string FoeName = "", FoeRobot = "";
    }

    /// <summary>
    /// The players waiting on a match server: strangers paired in order of arrival, and private rooms (two players who share
    /// a 6-character code and both press Ready). Knows nothing about sockets; the host keeps an address in <see cref="Player.At"/>.
    /// </summary>
    public sealed class NetLobby
    {
        public const double SilenceSeconds = 3;

        public sealed class Player
        {
            public ulong Token;
            public object At;
            public LoadoutSpec Loadout;
            public string Name;
            public string Room; // null: waiting for anyone
            public bool Ready;
            public double Since, LastHello;
        }

        readonly List<Player> _players = new List<Player>();
        readonly int _max;

        public int Count => _players.Count;

        public NetLobby(int maxPlayers = 50) { _max = maxPlayers; }

        /// <summary>Takes a hello and returns the answer to send back. <paramref name="admit"/> false: no new players now.</summary>
        public byte[] Hello(Hello h, object at, double now, bool admit = true)
        {
            if (h.Mode == RoomMode.Rejoin) return Reject(NetProtocol.MatchOver);
            if (h.Numbers != Tuning.Fingerprint) return Reject(NetProtocol.NumbersDiffer);
            string room = h.Mode == RoomMode.Anyone ? null : RoomCode.Normalize(h.Room);
            if (room != null && !RoomCode.IsValid(room)) return Reject("room_missing");
            var p = _players.Find(x => x.Token == h.Token);
            if (p != null && p.Room != room) { _players.Remove(p); p = null; }
            if (p == null)
            {
                var spec = h.Loadout;
                spec.Level = 0;       // until the backend vouches for levels and condition, everyone is equal
                spec.Condition = 1f;
                if (spec.ToLoadout(out string why) == null) return Reject(why);
                if (room != null)
                {
                    int there = _players.FindAll(x => x.Room == room).Count;
                    if (h.Mode == RoomMode.Create && there > 0) return Reject("room_taken");
                    if (h.Mode == RoomMode.Join && there == 0) return Reject("room_missing");
                    if (there >= 2) return Reject("room_full");
                }
                if (!admit || _players.Count >= _max) return Reject("server_full");
                p = new Player { Token = h.Token, Loadout = spec, Room = room, Since = now, Name = PlayerTag.IsValidName(h.Name) ? h.Name : "" };
                _players.Add(p);
            }
            p.At = at;
            p.Ready = h.Ready;
            p.LastHello = now;
            return room == null ? NetProtocol.Simple(PacketType.Wait) : NetProtocol.Room(View(p));
        }

        static byte[] Reject(string why) => NetProtocol.Simple(PacketType.Reject, 0, why);

        Player FoeOf(Player p) => p.Room == null ? null : _players.Find(x => x.Room == p.Room && x != p);

        RoomView View(Player p)
        {
            var foe = FoeOf(p);
            return new RoomView
            {
                Code = p.Room, FoeHere = foe != null, FoeReady = foe != null && foe.Ready,
                FoeName = foe?.Name ?? "", FoeRobot = foe?.Loadout.Robot ?? "",
            };
        }

        /// <summary>The player is gone; whoever shares their room keeps it.</summary>
        public bool Leave(ulong token) => _players.RemoveAll(x => x.Token == token) > 0;

        /// <summary>
        /// The next two players to fight, removed from the lobby (b is null for an AI), or null when nobody is due. Call
        /// until null. Players who have gone quiet are dropped first.
        /// </summary>
        public (Player a, Player b)? Next(double now, double botAfter = double.PositiveInfinity)
        {
            _players.RemoveAll(x => now - x.LastHello > SilenceSeconds);
            Player alone = null;
            foreach (var p in _players)
            {
                if (p.Room == null)
                {
                    if (alone != null) return Take(alone, p);
                    alone = p;
                }
                else if (p.Ready)
                {
                    var foe = FoeOf(p);
                    if (foe != null && foe.Ready) return Take(p, foe);
                }
            }
            if (alone != null && now - alone.Since > botAfter) return Take(alone, null);
            return null;
        }

        (Player, Player)? Take(Player a, Player b)
        {
            _players.Remove(a);
            if (b != null) _players.Remove(b);
            return (a, b);
        }
    }
}
