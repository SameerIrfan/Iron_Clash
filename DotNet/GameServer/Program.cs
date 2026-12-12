using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Progression;

namespace IronClash.GameServer
{
    /// <summary>
    /// The IRON CLASH match server: pairs the players who connect (or share a private room's code) and referees their fights at 50 Hz.
    ///
    ///   dotnet run -c Release --project DotNet/GameServer -- [--port 7777] [--lan] [--bot 10] [--matches N]
    ///
    ///   --lan        accept players from other devices on the network (by default only this computer can connect)
    ///   --bot S      give a player who has waited S seconds an AI opponent
    ///   --matches N  stop after N finished matches
    ///   --tuning F   use the balance numbers in this file; players must use the same ones
    ///
    /// Development server: no encryption or sign-in, and robots are always level 1 at full condition because the backend
    /// that will vouch for loadouts does not exist yet. Do not expose it to the internet.
    /// </summary>
    static class Program
    {
        const int MaxMatches = 100, MaxWaiting = 50, PacketsPerTick = 5000;

        sealed class Match
        {
            public int Id;
            public NetMatchServer Net;
            public readonly EndPoint[] At = new EndPoint[2];
            public int OverTicks;
        }

        static readonly NetLobby Lobby = new NetLobby(MaxWaiting);
        static readonly List<Match> Matches = new List<Match>();
        static readonly Dictionary<ulong, Match> ByToken = new Dictionary<ulong, Match>();
        static Socket _socket;
        static int _nextId, _finished;
        static readonly Random Rng = new Random();

        static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int port = int.Parse(Arg(args, "--port", "7777"));
            double botAfter = args.Contains("--bot") ? double.Parse(Arg(args, "--bot", "10")) : double.PositiveInfinity;
            int stopAfter = int.Parse(Arg(args, "--matches", "0"));
            bool lan = args.Contains("--lan");

            string tuning = Arg(args, "--tuning", null);
            if (tuning != null && !Tuning.Apply(System.IO.File.ReadAllText(tuning), out string problem))
            {
                Console.WriteLine($"{tuning}: {problem}");
                return 1;
            }

            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            // Windows reports a vanished client as an error on the next receive; that must not disturb the others
            if (OperatingSystem.IsWindows()) _socket.IOControl(unchecked((int)0x9800000C), new byte[4], null);
            _socket.ReceiveBufferSize = _socket.SendBufferSize = 1 << 20;
            _socket.Bind(new IPEndPoint(lan ? IPAddress.Any : IPAddress.Loopback, port));
            Console.WriteLine($"IRON CLASH match server on port {port}, {(lan ? "open to this network" : "this computer only")}. Ctrl+C stops it.");
            if (Tuning.Changed > 0) Console.WriteLine($"  {Tuning.Changed} balance numbers changed by {tuning}");

            if (lan)
                foreach (var a in LanAddresses())
                    Console.WriteLine($"  On a phone on the same Wi-Fi: Play > Local match > {a}{(port == 7777 ? "" : ":" + port)}");

            bool stop = false;
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
            var clock = Stopwatch.StartNew();
            double next = 0;
            long tick = 0;
            while (!stop && (stopAfter == 0 || _finished < stopAfter || Matches.Count > 0))
            {
                double now = clock.Elapsed.TotalSeconds;
                if (now < next)
                {
                    if (next - now > 0.002) Thread.Sleep(1);
                    continue;
                }
                next += SimConstants.Dt;
                if (now - next > 0.5) next = now; // the computer slept: do not race to catch up
                tick++;
                Receive(now);
                Pair(now, botAfter);
                foreach (var m in Matches) Step(m, tick);
                Matches.RemoveAll(Done);
            }
            Console.WriteLine("Stopped.");
            return 0;
        }

        /// <summary>This computer's addresses on its networks (those with a router, so not virtual adapters).</summary>
        static IEnumerable<IPAddress> LanAddresses() =>
            from n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            where n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
            let p = n.GetIPProperties()
            where p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))
            from u in p.UnicastAddresses
            where u.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(u.Address)
            select u.Address;

        static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[i + 1] : fallback;
        }

        static void Send(byte[] packet, EndPoint to)
        {
            if (to == null) return;
            try { _socket.SendTo(packet, to); }
            catch (SocketException) { }
        }

        static void Receive(double now)
        {
            var buffer = new byte[2048];
            for (int i = 0; i < PacketsPerTick && _socket.Available > 0; i++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try { n = _socket.ReceiveFrom(buffer, ref from); }
                catch (SocketException) { continue; }
                var p = new byte[n];
                Array.Copy(buffer, p, n);

                if (NetMatchServer.Peek(p, out var type, out ulong token))
                {
                    if (!ByToken.TryGetValue(token, out var m))
                    {
                        // A player who comes back too late is told so (a shorter packet than theirs)
                        if (type == PacketType.Input) Send(NetProtocol.Simple(PacketType.Reject, token, NetProtocol.MatchOver), from);
                        if (type == PacketType.Bye && Lobby.Leave(token)) Console.WriteLine($"{from} left");
                        continue;
                    }
                    int slot = m.Net.SlotOf(token);
                    m.At[slot] = from; // a phone that moved from Wi-Fi to mobile data keeps its seat
                    m.Net.Receive(p);
                }
                else if (NetProtocol.ReadHello(p, out var hello)) Hello(hello, from, now);
            }
        }

        static void Hello(Hello h, EndPoint from, double now)
        {
            if (ByToken.TryGetValue(h.Token, out var m))
            {
                int slot = m.Net.SlotOf(h.Token);
                m.At[slot] = from;
                Send(m.Net.Welcome(slot), from);
                return;
            }
            int before = Lobby.Count;
            Send(Lobby.Hello(h, from, now, Matches.Count < MaxMatches), from);
            if (Lobby.Count > before) Console.WriteLine($"{from} is waiting with {h.Loadout.Robot}{(h.Mode == RoomMode.Anyone ? "" : " in a private room")}");
        }

        static void Pair(double now, double botAfter)
        {
            while (Matches.Count < MaxMatches && Lobby.Next(now, botAfter) is (NetLobby.Player a, var b)) Begin(a, b);
        }

        static void Begin(NetLobby.Player a, NetLobby.Player b)
        {
            int arena = Rng.Next(Arenas.All.Count);
            var foe = b?.Loadout ?? new LoadoutSpec { Robot = "jugg_anvil", Paint = Cosmetics.Random(Rng.Next) };
            var m = new Match { Id = ++_nextId, Net = new NetMatchServer(arena, a.Loadout, foe, a.Token, b?.Token ?? 0, (uint)Rng.Next(1, int.MaxValue)) };
            m.At[0] = (EndPoint)a.At;
            m.At[1] = (EndPoint)b?.At;
            Matches.Add(m);
            ByToken[a.Token] = m;
            if (b != null) ByToken[b.Token] = m;
            Send(m.Net.Welcome(0), m.At[0]);
            if (b != null) Send(m.Net.Welcome(1), m.At[1]);
            Console.WriteLine($"Match {m.Id}: {a.Loadout.Robot} vs {foe.Robot}{(b == null ? " (AI)" : "")} in {Arenas.All[arena].Name}");
        }

        static void Step(Match m, long tick)
        {
            m.Net.Tick();
            if (tick % NetProtocol.SnapshotEvery == 0)
                for (int i = 0; i < 2; i++)
                    if (m.At[i] != null) Send(m.Net.Snapshot(i), m.At[i]);
            if (!m.Net.IsOver) return;
            if (m.OverTicks++ == 0)
            {
                var s = m.Net.State;
                Console.WriteLine($"Match {m.Id} over: winner {s.Winner}, {s.Reason}, {s.FightTime:0.0}s, health {s.Robots[0].HealthFraction:0.00}/{s.Robots[1].HealthFraction:0.00}, " +
                                  $"inputs late or lost {100.0 * m.Net.MissedInputs / Math.Max(1, m.Net.NeededInputs):0.0}%");
            }
        }

        /// <summary>A finished match stays up a few seconds so its last snapshots and events surely arrive.</summary>
        static bool Done(Match m)
        {
            if (m.OverTicks < 5 * SimConstants.TickRate) return false;
            foreach (var t in ByToken.Where(kv => kv.Value == m).Select(kv => kv.Key).ToList()) ByToken.Remove(t);
            _finished++;
            return true;
        }
    }
}
