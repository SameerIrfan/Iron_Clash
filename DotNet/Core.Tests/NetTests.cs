using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>A server and two clients in memory, joined by connections as bad as the test asks for.</summary>
    sealed class NetRig
    {
        public const ulong TokenA = 111, TokenB = 222;
        public readonly NetMatchServer Server;
        public readonly NetMatchClient[] Clients;
        public readonly BadLink[] Up, Down;
        public readonly List<SimEvent>[] Seen = { new List<SimEvent>(), new List<SimEvent>() };
        public Func<MatchState, InputCmd>[] Drivers = { _ => InputCmd.Idle, _ => InputCmd.Idle };
        public readonly bool[] Cut = new bool[2];
        /// <summary>Ticks each client's game is frozen for (a hitch on the phone); set from outside, counts down.</summary>
        public readonly int[] Frozen = new int[2];
        public double Now;
        public int Biggest;
        public long Bytes;
        public readonly double[] AheadSum = new double[2];
        public int AheadCount;
        int _ticks;

        public NetRig(double oneWay = 0, double jitter = 0, float loss = 0, float repeat = 0, LoadoutSpec a = null, LoadoutSpec b = null, uint seed = 5, int arena = 0)
        {
            a ??= new LoadoutSpec { Robot = "brawler_bolt", AddOns = { "chainsaw_t0" } };
            b ??= new LoadoutSpec { Robot = "jugg_anvil", AddOns = { "shield_front_t0" } };
            Server = new NetMatchServer(arena, a, b, TokenA, TokenB, seed);
            Clients = new[] { new NetMatchClient(TokenA, a), new NetMatchClient(TokenB, b) };
            Up = new[] { new BadLink(oneWay, jitter, loss, repeat, seed + 1), new BadLink(oneWay, jitter, loss, repeat, seed + 2) };
            Down = new[] { new BadLink(oneWay, jitter, loss, repeat, seed + 3), new BadLink(oneWay, jitter, loss, repeat, seed + 4) };
            for (int i = 0; i < 2; i++) Clients[i].Receive(Server.Welcome(i));
        }

        public void Tick()
        {
            Now += SimConstants.Dt;
            _ticks++;
            for (int i = 0; i < 2; i++)
            {
                byte[] p;
                while ((p = Up[i].Receive(Now)) != null) if (!Cut[i]) Server.Receive(p);
            }
            Server.Tick();
            if (Server.State.Phase == MatchPhase.Fighting) { AheadCount++; for (int i = 0; i < 2; i++) AheadSum[i] += Clients[i].TicksAhead; }
            for (int i = 0; i < 2; i++)
            {
                if (_ticks % NetProtocol.SnapshotEvery == 0)
                {
                    var snap = Server.Snapshot(i);
                    Biggest = Math.Max(Biggest, snap.Length);
                    Bytes += snap.Length;
                    Down[i].Send(snap, Now);
                }
                if (Frozen[i] > 0) { Frozen[i]--; continue; }
                byte[] p;
                while ((p = Down[i].Receive(Now)) != null) if (!Cut[i]) Clients[i].Receive(p);
                var view = Clients[i].View;
                Clients[i].Tick(Clients[i].Playing ? Drivers[i](view) : InputCmd.Idle);
                Seen[i].AddRange(view.Events);
                if (Clients[i].Playing) Up[i].Send(Clients[i].Outgoing(), Now);
            }
        }

        public void Run(double seconds) { for (int i = 0; i < seconds / SimConstants.Dt; i++) Tick(); }

        public void UseBots(BotDifficulty d = BotDifficulty.Hard)
        {
            var a = new BotBrain(0, d, 7);
            var b = new BotBrain(0, d, 9); // each client sees itself as robot 0
            Drivers = new Func<MatchState, InputCmd>[] { s => a.Think(s), s => b.Think(s) };
        }
    }

    [TestFixture]
    public class NetTests
    {
        [Test]
        public void State_crosses_the_wire_exactly()
        {
            var spec = new LoadoutSpec { Robot = "brawler_bolt", AddOns = { "chainsaw_t0", "shield_front_t0" } };
            var foe = new LoadoutSpec { Robot = "jugg_anvil", AddOns = { "flamer_t0" } };
            var s = Simulation.CreateMatch(Arenas.ScrapYard, spec.ToLoadout(out _), foe.ToLoadout(out _), 3);
            var a = new BotBrain(0, BotDifficulty.Hard, 1);
            var b = new BotBrain(1, BotDifficulty.Hard, 2);
            for (int i = 0; i < 1000 && !s.IsOver; i++) Simulation.Step(s, a.Think(s), b.Think(s));
            // Trait state the bots may not have set off yet
            s.Robots[1].ExposedTimer = 0.7f; s.Robots[1].UnbalanceTimer = 1.2f; s.Robots[1].WallSlamTimer = 0.2f; s.Robots[1].WallSlamDamage = 11f;
            s.Robots[0].AddOnWeapons[0].BiteTime = 0.4f;
            s.Robots[0].SinceHit[1] = 0.3f; s.Robots[0].Combo = 3; s.Robots[0].ComboTimer = 0.5f;

            var w = new ByteWriter();
            NetProtocol.WriteState(w, s);
            var copy = Simulation.CreateMatch(Arenas.ScrapYard, spec.ToLoadout(out _), foe.ToLoadout(out _), 99);
            var r = new ByteReader(w.ToArray());
            NetProtocol.ReadState(r, copy);
            Assert.That(r.Ok);
            var again = new ByteWriter();
            NetProtocol.WriteState(again, copy);
            Assert.That(again.ToArray(), Is.EqualTo(w.ToArray()));
            // and it plays on identically
            for (int i = 0; i < 200 && !s.IsOver; i++)
            {
                Simulation.Step(s, new InputCmd(1, 0, InputButtons.Primary), new InputCmd(0, -1, InputButtons.Secondary));
                Simulation.Step(copy, new InputCmd(1, 0, InputButtons.Primary), new InputCmd(0, -1, InputButtons.Secondary));
            }
            Assert.That(copy.Robots[0].Pos, Is.EqualTo(s.Robots[0].Pos));
            Assert.That(copy.Robots[1].Health, Is.EqualTo(s.Robots[1].Health));
        }

        [Test]
        public void A_robot_driven_into_the_Cage_pit_online_ends_the_match_on_both_phones()
        {
            // The pit's knockout is an event the duel had never sent before the Cage: a client that refused it threw away
            // every snapshot after it (the server repeats events until they are taken) and the match froze on the phones
            int cage = Arenas.All.ToList().IndexOf(Arenas.Cage);
            var rig = new NetRig(oneWay: 0.03, arena: cage);
            rig.Drivers[0] = s =>
            {
                var to = -s.Robots[0].Pos;
                return to.Length > 0.05f ? new InputCmd(to.Normalized.X, to.Normalized.Y, InputButtons.None) : InputCmd.Idle;
            };
            rig.Run(SimConstants.CountdownSeconds + 0.5);
            rig.Server.State.FightTime = Arenas.PitOpensAt - 4f; // skip ahead to just before the pit opens
            for (int i = 0; i < SimConstants.TickRate * 15 && !(rig.Clients[0].View.IsOver && rig.Clients[1].View.IsOver); i++) rig.Tick();
            Assert.That(rig.Server.State.IsOver, "the server saw the robot fall");
            Assert.That(rig.Server.State.Robots[0].Fell);
            for (int c = 0; c < 2; c++)
            {
                Assert.That(rig.Clients[c].View.IsOver, $"client {c} saw the end");
                Assert.That(rig.Seen[c].Any(e => e.Type == SimEventType.Eliminated), $"client {c} heard the fall");
            }
            Assert.That(rig.Clients[0].View.Winner, Is.EqualTo(1), "the player who fell lost");
            Assert.That(rig.Clients[0].View.Loser, Is.EqualTo(0));
            Assert.That(rig.Clients[0].View.Robots[0].Fell, "the phone knows it fell (the results say so)");
            Assert.That(rig.Clients[1].View.Robots[1].Fell, "and so does the other phone, mirrored");
            Assert.That(rig.Clients[1].View.Winner, Is.EqualTo(0), "seen from the other side: robot 0 is that player, who won");
        }

        [Test]
        public void Every_kind_of_event_crosses_the_wire()
        {
            foreach (SimEventType t in Enum.GetValues(typeof(SimEventType)))
            {
                var e = new SimEvent { Type = t, Robot = 1, Other = 0, Amount = 2.5f, Position = new Vec2(1f, -2f), Weapon = WeaponType.SawDisc, Zone = HitZone.Rear, Absorbed = 1f };
                var w = new ByteWriter();
                NetProtocol.WriteEvent(w, e);
                var r = new ByteReader(w.ToArray());
                var back = NetProtocol.ReadEvent(r);
                Assert.That(r.Ok, t.ToString());
                Assert.That(back.Type, Is.EqualTo(t));
                Assert.That(back.Robot, Is.EqualTo(1));
                Assert.That(back.Other, Is.EqualTo(0));
                Assert.That(back.Zone, Is.EqualTo(HitZone.Rear));
            }
        }

        [Test]
        public void Garbage_never_breaks_either_end()
        {
            var rig = new NetRig();
            rig.Run(1);
            var rnd = new Random(4);
            var good = rig.Server.Snapshot(0);
            var input = rig.Clients[0].Outgoing();
            for (int i = 0; i < 20000; i++)
            {
                byte[] p;
                if (i % 3 == 0) { p = new byte[rnd.Next(0, 400)]; rnd.NextBytes(p); }
                else
                {
                    // a real packet, cut short or with bytes flipped
                    var src = i % 3 == 1 ? good : input;
                    p = src.Take(rnd.Next(0, src.Length + 1)).ToArray();
                    for (int k = 0; k < 3 && p.Length > 0; k++) p[rnd.Next(p.Length)] = (byte)rnd.Next(256);
                }
                Assert.DoesNotThrow(() =>
                {
                    rig.Server.Receive(p);
                    NetProtocol.ReadHello(p, out _);
                });
                // the client is checked on a throwaway: a corrupted snapshot that still parses may legitimately move it
                var victim = new NetMatchClient(1, new LoadoutSpec());
                victim.Receive(rig.Server.Welcome(0));
                Assert.DoesNotThrow(() => { victim.Receive(p); victim.Tick(InputCmd.Idle); });
            }
            Assert.That(rig.Server.IsOver, Is.False);
        }

        [Test]
        public void On_a_perfect_connection_prediction_needs_no_correction()
        {
            var rig = new NetRig();
            rig.Drivers[0] = s => new InputCmd(MathF.Sin(s.Tick * 0.05f), MathF.Cos(s.Tick * 0.03f) * 0.3f, s.Tick % 100 == 0 ? InputButtons.Boost : 0);
            rig.Run(12);
            Assert.That(rig.Clients[0].Snapshots, Is.GreaterThan(200));
            Assert.That(rig.Clients[0].WorstCorrection, Is.LessThan(0.02f));
        }

        [Test]
        public void The_players_robot_answers_on_the_same_tick_however_long_the_ping()
        {
            var rig = new NetRig(oneWay: 0.1);
            rig.Run(5); // countdown over
            var before = rig.Clients[0].View.Robots[0].Pos;
            rig.Drivers[0] = _ => new InputCmd(0, 1, 0);
            rig.Run(0.06);
            Assert.That((rig.Clients[0].View.Robots[0].Pos - before).Length, Is.GreaterThan(0.001f));
        }

        [TestCase(0.025, 0.0f, TestName = "Ping 50 ms")]
        [TestCase(0.05, 0.0f, TestName = "Ping 100 ms")]
        [TestCase(0.075, 0.0f, TestName = "Ping 150 ms")]
        [TestCase(0.1, 0.05f, TestName = "Ping 200 ms with 5% loss")]
        public void A_whole_fight_agrees_on_every_screen(double oneWay, float loss)
        {
            var rig = new NetRig(oneWay, jitter: 0.015, loss: loss, repeat: loss / 2);
            rig.UseBots();
            for (int i = 0; i < 220 * SimConstants.TickRate && !rig.Server.IsOver; i++) rig.Tick();
            Assert.That(rig.Server.IsOver, "the fight finished");
            rig.Run(3); // let the last snapshots and events arrive

            var truth = rig.Server.State;
            for (int i = 0; i < 2; i++)
            {
                var c = rig.Clients[i];
                Assert.That(c.View.IsOver, "client " + i + " knows it is over");
                int winner = truth.Winner < 0 || i == 0 ? truth.Winner : 1 - truth.Winner;
                Assert.That(c.View.Winner, Is.EqualTo(winner));
                Assert.That(c.View.Robots[0].Health, Is.EqualTo(truth.Robots[i].Health));
                Assert.That(c.View.Robots[1].Health, Is.EqualTo(truth.Robots[1 - i].Health));
                Assert.That(rig.Seen[i].Count(e => e.Type == SimEventType.MatchEnd), Is.EqualTo(1));
                double mean = c.TotalCorrection / Math.Max(1, c.Snapshots);
                TestContext.Progress.WriteLine($"   ping {oneWay * 2000:0} ms loss {loss:P0} client {i}: mean correction {mean * 100:0.0} cm, " +
                    $"worst {c.WorstCorrection:0.00} m, over 1 cm in {100.0 * c.Corrections / c.Snapshots:0}% of snapshots, runs {rig.AheadSum[i] / rig.AheadCount * 20:0} ms ahead of its last snapshot");
                Assert.That(rig.AheadSum[i] / rig.AheadCount * 0.02, Is.LessThan(oneWay * 2 + 0.25), "not running further ahead than the connection needs");
                Assert.That(mean, Is.LessThan(0.25), "mean correction in metres");
            }
            double missed = 100.0 * rig.Server.MissedInputs / rig.Server.NeededInputs;
            double kbs = rig.Bytes / 2.0 / rig.Now / 1024;
            TestContext.Progress.WriteLine($"   inputs late or lost {missed:0.0}%, biggest snapshot {rig.Biggest} bytes, {kbs:0.0} KB/s down per player");
            Assert.That(missed, Is.LessThan(4.0));
            Assert.That(rig.Biggest, Is.LessThan(NetProtocol.MaxPacket));
        }

        struct Verdicts
        {
            public int Judged, Agreed, Hits, Unfair;
            public double Error;
            public double AgreePercent => 100.0 * Agreed / Math.Max(1, Judged);
        }

        /// <summary>
        /// Plays AI fights and compares, on every tick a weapon could matter, what the attacker's screen showed with what the
        /// server judged. Unfair: the server says in reach, but on the target's own screen the attacker was out of reach.
        /// </summary>
        static Verdicts Compare(double oneWay, float maxRewind)
        {
            var v = new Verdicts();
            for (uint seed = 1; seed <= 4; seed++)
            {
                var rig = new NetRig(oneWay, jitter: 0.01, loss: 0.02f, seed: seed * 37);
                rig.Server.MaxRewind = maxRewind;
                rig.UseBots();
                var screens = new[] { new Dictionary<int, (RobotSim me, RobotSim foe)>(), new Dictionary<int, (RobotSim me, RobotSim foe)>() };
                for (int n = 0; n < 60 * SimConstants.TickRate && !rig.Server.IsOver; n++)
                {
                    // At the start of a tick: the robots as the weapons will be judged, and the pictures the inputs answered
                    var now = rig.Server.State.Clone();
                    rig.Tick();
                    for (int i = 0; i < 2; i++)
                    {
                        var view = rig.Clients[i].View;
                        screens[i][view.Tick + 1] = (view.Robots[0].Clone(), view.Robots[1].Clone());
                    }
                    if (now.Phase != MatchPhase.Fighting) continue;
                    for (int i = 0; i < 2; i++)
                    {
                        if (!screens[i].TryGetValue(now.Tick + 1, out var screen)) continue;
                        var me = now.Robots[i];
                        var foe = now.Robots[1 - i];
                        var w = me.Primary?.Def;
                        if (w == null || (foe.Pos - me.Pos).Length > me.Radius + foe.Radius + w.Range * 2f + 1f) continue;
                        var seen = rig.Server.Seen(i) ?? Pose.Of(foe);
                        var at = seen.Pos;
                        bool judged = Simulation.InReach(me, foe, seen, w);
                        v.Judged++;
                        if (judged == Simulation.InReach(screen.me, screen.foe, w)) v.Agreed++;
                        v.Error += (at - screen.foe.Pos).Length;
                        if (!judged) continue;
                        v.Hits++;
                        if (screens[1 - i].TryGetValue(now.Tick + 1, out var target) && !Simulation.InReach(target.foe, target.me, w)) v.Unfair++;
                    }
                }
            }
            return v;
        }

        [TestCase(0.025, TestName = "Lag compensation, ping 50 ms")]
        [TestCase(0.05, TestName = "Lag compensation, ping 100 ms")]
        [TestCase(0.075, TestName = "Lag compensation, ping 150 ms")]
        public void Hits_are_judged_closer_to_what_the_attacker_saw(double oneWay)
        {
            Verdicts off = default, on = default;
            foreach (float ticks in new[] { 0f, NetProtocol.RewindSeconds * SimConstants.TickRate, 12.5f, 25f })
            {
                var v = Compare(oneWay, ticks);
                if (ticks == 0f) off = v;
                if (ticks == NetProtocol.RewindSeconds * SimConstants.TickRate) on = v;
                TestContext.Progress.WriteLine($"   ping {oneWay * 2000:0} ms, rewind up to {ticks * 20:0} ms: agrees with the attacker's screen {v.AgreePercent:0.0}%, " +
                    $"opponent {v.Error / v.Judged * 100:0} cm off, target saw itself out of reach in {100.0 * v.Unfair / Math.Max(1, v.Hits):0.0}% of hits ({v.Judged} ticks)");
            }
            Assert.That(on.AgreePercent, Is.GreaterThan(off.AgreePercent));
            Assert.That(on.Error / on.Judged, Is.LessThan(off.Error / off.Judged));
        }

        /// <summary>A server with one player whose input packets the test writes itself; the other seat stands still.</summary>
        static void SendInput(NetMatchServer server, int lookBackQuarterTicks, InputCmd cmd)
        {
            var w = new ByteWriter();
            w.U8((int)PacketType.Input); w.U64(1); w.U32(0); w.U32((uint)(server.State.Tick + 1)); w.U8(lookBackQuarterTicks); w.U8(1);
            NetProtocol.WriteCmd(w, cmd);
            server.Receive(w.ToArray());
        }

        [TestCase(0, 0f)]
        [TestCase(10, 2.5f)]
        [TestCase(30, 7.5f)]
        [TestCase(255, 7.5f, TestName = "A claim beyond the limit is cut to the limit")]
        public void The_server_rewinds_exactly_as_far_as_allowed(int claim, float ticks)
        {
            var server = new NetMatchServer(0, new LoadoutSpec(), new LoadoutSpec { Robot = "jugg_anvil" }, 1, 2, 3);
            for (int i = 0; i < 4 * SimConstants.TickRate; i++) { SendInput(server, claim, InputCmd.Idle); server.Tick(); }
            Assert.That(server.State.Phase, Is.EqualTo(MatchPhase.Fighting));
            // The opponent slides sideways at a steady 5 cm a tick
            var foe = server.State.Robots[1];
            for (int i = 0; i < 20; i++)
            {
                foe.Vel = Vec2.Zero;
                foe.Knock = new Vec2(2.5f, 0f);
                SendInput(server, claim, InputCmd.Idle);
                server.Tick();
            }
            var start = foe.Pos;
            foe.Vel = Vec2.Zero;
            foe.Knock = new Vec2(2.5f, 0f);
            SendInput(server, claim, InputCmd.Idle);
            server.Tick();
            Assert.That(start.X - server.Seen(0).Value.Pos.X, Is.EqualTo(ticks * 0.05f).Within(0.002f));
        }

        [Test]
        public void An_ai_sees_the_present()
        {
            var server = new NetMatchServer(0, new LoadoutSpec(), new LoadoutSpec { Robot = "jugg_anvil" }, 1, 0, 3);
            for (int i = 0; i < 300; i++) { SendInput(server, 20, InputCmd.Idle); server.Tick(); }
            Assert.That(server.Seen(1), Is.Null);
            Assert.That(server.Seen(0), Is.Not.Null);
        }

        [Test]
        public void A_hit_that_landed_on_the_attackers_screen_lands_although_the_target_has_moved()
        {
            var spec = new LoadoutSpec();
            MatchState Fresh()
            {
                var s = Simulation.CreateMatch(Arenas.ScrapYard, spec.ToLoadout(out _), new LoadoutSpec { Robot = "jugg_anvil" }.ToLoadout(out _), 3);
                s.Phase = MatchPhase.Fighting;
                s.PhaseTimer = 100f;
                s.Robots[0].Pos = new Vec2(0f, -6f);
                s.Robots[0].Heading = 0f;
                s.Robots[1].Pos = new Vec2(6f, 6f); // long gone
                return s;
            }
            var near = new Pose(new Vec2(0f, -6f + 2.2f), 0f); // where the attacker saw it: just ahead, its back turned
            var present = Fresh();
            var rewound = Fresh();
            float full = rewound.Robots[1].Health;
            HitZone zone = HitZone.Front;
            for (int i = 0; i < 60; i++)
            {
                Simulation.Step(present, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle);
                Simulation.Step(rewound, new InputCmd(0, 0, InputButtons.Primary), InputCmd.Idle, near, null);
                foreach (var e in rewound.Events) if (e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit) zone = e.Zone;
            }
            Assert.That(present.Robots[1].Health, Is.EqualTo(full));
            Assert.That(rewound.Robots[1].Health, Is.LessThan(full));
            Assert.That(zone, Is.EqualTo(HitZone.Rear), "the zone is the one the attacker saw");
        }

        [Test]
        public void One_shot_presses_survive_a_bad_connection()
        {
            // The AI always taps in the Final Blow, so a "Missed" means the press was lost on the way
            var ratings = new List<string>();
            int missed = 0, fights = 0;
            for (uint seed = 1; seed <= 12; seed++)
            {
                var rig = new NetRig(0.06, 0.012, loss: 0.05f, seed: seed * 101);
                rig.UseBots();
                for (int i = 0; i < 220 * SimConstants.TickRate && !rig.Server.IsOver; i++) rig.Tick();
                if (rig.Server.State.Reason != WinReason.Destroyed) continue;
                fights++;
                ratings.Add(rig.Server.State.FinalBlow.ToString());
                if (rig.Server.State.FinalBlow == Economy.FinalBlowRating.Missed) missed++;
            }
            TestContext.Progress.WriteLine("   final blows: " + string.Join(", ", ratings));
            Assert.That(fights, Is.GreaterThan(5));
            Assert.That(missed, Is.EqualTo(0));
        }

        [Test]
        public void A_hitch_on_the_phone_is_caught_up_quickly()
        {
            var rig = new NetRig(0.06, 0.012, loss: 0.02f);
            rig.UseBots();
            rig.Run(6);
            int worst = 0;
            for (int hitch = 0; hitch < 8 && !rig.Server.IsOver; hitch++)
            {
                rig.Frozen[0] = rig.Frozen[1] = 8; // 160 ms, as long as the longest hit-stop
                rig.Run(0.5);
                int before = rig.Server.MissedInputs;
                rig.Run(1.0);
                worst = Math.Max(worst, rig.Server.MissedInputs - before);
            }
            TestContext.Progress.WriteLine($"   worst: {worst} of 100 inputs still late from half a second after a 160 ms hitch");
            Assert.That(worst, Is.LessThanOrEqualTo(5));
        }

        [Test]
        public void Every_event_arrives_once_and_in_order_over_a_terrible_connection()
        {
            var rig = new NetRig(0.08, 0.06, loss: 0.2f, repeat: 0.2f);
            rig.UseBots();
            var sent = new List<SimEvent>();
            for (int i = 0; i < 30 * SimConstants.TickRate && !rig.Server.IsOver; i++)
            {
                rig.Tick();
                sent.AddRange(rig.Server.State.Events.Where(e => !(e.Robot == 0 && (e.Type == SimEventType.WeaponSwing || e.Type == SimEventType.Boost))));
                if (rig.Server.IsOver) break;
            }
            rig.Drivers = new Func<MatchState, InputCmd>[] { _ => InputCmd.Idle, _ => InputCmd.Idle };
            int count = sent.Count;
            for (int i = 0; i < 100; i++) { rig.Tick(); }
            var got = rig.Seen[0].Where(e => !(e.Robot == 0 && (e.Type == SimEventType.WeaponSwing || e.Type == SimEventType.Boost))).ToList();
            Assert.That(count, Is.GreaterThan(20));
            Assert.That(got.Count, Is.GreaterThanOrEqualTo(count));
            for (int i = 0; i < count; i++)
            {
                Assert.That(got[i].Type, Is.EqualTo(sent[i].Type), "event " + i);
                Assert.That(got[i].Amount, Is.EqualTo(sent[i].Amount), "event " + i);
            }
        }

        [Test]
        public void The_second_player_sees_themselves_as_robot_zero()
        {
            var rig = new NetRig(0.03);
            rig.Run(4);
            var v = rig.Clients[1].View;
            Assert.That(v.Robots[0].Def.Id, Is.EqualTo("jugg_anvil"));
            Assert.That(v.Robots[1].Def.Id, Is.EqualTo("brawler_bolt"));
            Assert.That((v.Robots[0].Pos - rig.Server.State.Robots[1].Pos).Length, Is.LessThan(0.05f));
        }

        [Test]
        public void A_short_dropout_resumes_the_match()
        {
            var rig = new NetRig(0.04);
            rig.Run(5);
            rig.Cut[0] = true;
            rig.Run(10);
            Assert.That(rig.Server.IsOver, Is.False);
            rig.Cut[0] = false;
            rig.Drivers[0] = _ => new InputCmd(0, 1, 0);
            var before = rig.Server.State.Robots[0].Pos;
            rig.Run(4);
            Assert.That(rig.Server.IsOver, Is.False);
            Assert.That((rig.Server.State.Robots[0].Pos - before).Length, Is.GreaterThan(1f), "the player is driving again");
        }

        [Test]
        public void A_restarted_app_rejoins_and_hears_new_events()
        {
            var rig = new NetRig(0.03);
            rig.UseBots();
            rig.Run(12);
            Assert.That(rig.Server.IsOver, Is.False);
            var again = new NetMatchClient(NetRig.TokenA, rig.Clients[0].Mine);
            again.Receive(rig.Server.Welcome(0));
            rig.Clients[0] = again;
            rig.Seen[0].Clear();
            rig.Run(8);
            Assert.That(again.Playing);
            Assert.That(rig.Seen[0].Any(e => e.Type == SimEventType.WeaponHit || e.Type == SimEventType.ContinuousHit || e.Type == SimEventType.Collision));
            Assert.That((again.View.Robots[0].Pos - rig.Server.State.Robots[0].Pos).Length, Is.LessThan(2f));
        }

        [Test]
        public void Each_player_sees_how_long_the_other_has_been_gone()
        {
            var rig = new NetRig(0.04);
            rig.Run(5);
            Assert.That(rig.Clients[0].FoeSilence, Is.LessThan(0.5f));
            rig.Cut[1] = true;
            rig.Run(6);
            Assert.That(rig.Clients[0].FoeSilence, Is.EqualTo(6f).Within(0.3f));
            Assert.That(rig.Clients[1].Silence, Is.EqualTo(6 * SimConstants.TickRate).Within(15), "and the one who dropped knows it too");
            rig.Cut[1] = false;
            rig.Run(1);
            Assert.That(rig.Clients[0].FoeSilence, Is.LessThan(0.5f));
            Assert.That(rig.Clients[1].Silence, Is.LessThan(10));
        }

        [Test]
        public void A_player_back_too_late_is_told_and_never_queued_again()
        {
            var rig = new NetRig();
            rig.Run(3);
            var c = rig.Clients[0];
            c.Receive(NetProtocol.Simple(PacketType.Reject, 999, NetProtocol.MatchOver));
            Assert.That(c.Gone, Is.False, "somebody else's news");
            c.Receive(NetProtocol.Simple(PacketType.Reject, NetRig.TokenA, NetProtocol.MatchOver));
            Assert.That(c.Gone);

            var lobby = new NetLobby();
            var late = new NetMatchClient(5, new LoadoutSpec(), RoomMode.Rejoin);
            Assert.That(NetProtocol.ReadHello(late.Outgoing(), out var hello));
            late.Receive(lobby.Hello(hello, null, 0));
            Assert.That(late.Rejected, Is.EqualTo(NetProtocol.MatchOver));
            Assert.That(lobby.Count, Is.EqualTo(0));
        }

        [Test]
        public void Staying_away_or_leaving_forfeits()
        {
            var rig = new NetRig();
            rig.Run(5);
            rig.Cut[1] = true;
            rig.Run(NetProtocol.ReconnectSeconds + 1);
            Assert.That(rig.Server.State.Reason, Is.EqualTo(WinReason.Forfeit));
            Assert.That(rig.Server.State.Winner, Is.EqualTo(0));

            var second = new NetRig();
            second.Run(5);
            second.Server.Receive(second.Clients[0].Goodbye());
            second.Run(0.1);
            Assert.That(second.Server.State.Winner, Is.EqualTo(1));
            Assert.That(second.Server.State.Reason, Is.EqualTo(WinReason.Forfeit));
        }

        [Test]
        public void Strangers_and_absurd_inputs_are_ignored()
        {
            var rig = new NetRig();
            rig.Run(4);
            byte[] Input(ulong token, uint tick, int x, int y)
            {
                var w = new ByteWriter();
                w.U8((int)PacketType.Input); w.U64(token); w.U32(0); w.U32(tick); w.U8(0); w.U8(1);
                w.U8(x); w.U8(y); w.U8(0xFF);
                return w.ToArray();
            }
            rig.Cut[0] = rig.Cut[1] = true;
            rig.Run(1); // robots coast to a stop
            var before = rig.Server.State.Robots[0].Pos;
            for (int i = 1; i < 50; i++) rig.Server.Receive(Input(999, (uint)(rig.Server.State.Tick + i), 127, 0));          // wrong token
            for (int i = 1; i < 50; i++) rig.Server.Receive(Input(NetRig.TokenA, (uint)(rig.Server.State.Tick + 500 + i), 127, 0)); // far future
            rig.Run(1);
            Assert.That((rig.Server.State.Robots[0].Pos - before).Length, Is.LessThan(0.01f));

            var c = NetProtocol.ReadCmd(new ByteReader(new byte[] { 127, 127, 0xFF }));
            Assert.That(new Vec2(c.MoveX, c.MoveY).Length, Is.LessThanOrEqualTo(1.0001f), "a stick cannot leave its circle");
            Assert.That((int)c.Buttons, Is.LessThanOrEqualTo(0x0F));
        }

        // ---- private rooms

        static (NetMatchClient client, Func<double, byte[]> say) Guest(NetLobby lobby, ulong token, RoomMode mode, string code, string name = "Ann")
        {
            var c = new NetMatchClient(token, new LoadoutSpec(), mode, code, name);
            byte[] Say(double now)
            {
                byte[] p = null;
                for (int i = 0; i < 60 && p == null; i++) p = c.Outgoing();
                Assert.That(NetProtocol.ReadHello(p, out var h), "the hello is well formed");
                var answer = lobby.Hello(h, token, now);
                c.Receive(answer);
                return answer;
            }
            return (c, Say);
        }

        [Test]
        public void Two_friends_share_a_code_ready_up_and_fight()
        {
            var lobby = new NetLobby();
            var (ann, annSays) = Guest(lobby, 1, RoomMode.Create, "ABC234", "Ann");
            annSays(0);
            Assert.That(ann.Room.Code, Is.EqualTo("ABC234"));
            Assert.That(ann.Room.FoeHere, Is.False);
            var (bob, bobSays) = Guest(lobby, 2, RoomMode.Join, " abc-234 ", "Bob_7");
            bobSays(0.1);
            annSays(0.2);
            Assert.That(bob.Room.FoeName, Is.EqualTo("Ann"));
            Assert.That(ann.Room.FoeName, Is.EqualTo("Bob_7"));
            Assert.That(ann.Room.FoeRobot, Is.EqualTo("brawler_bolt"));
            Assert.That(lobby.Next(0.3), Is.Null, "nobody is ready");
            ann.SetReady(true);
            annSays(0.4);
            bobSays(0.5);
            Assert.That(bob.Room.FoeReady);
            Assert.That(lobby.Next(0.6), Is.Null, "one is ready");
            bob.SetReady(true);
            bobSays(0.7);
            var pair = lobby.Next(0.8);
            Assert.That(pair, Is.Not.Null);
            Assert.That(new[] { pair.Value.a.Token, pair.Value.b.Token }, Is.EquivalentTo(new ulong[] { 1, 2 }));
            Assert.That(lobby.Count, Is.EqualTo(0));
            // and again: a rematch needs no new code, whoever gets back first
            var (bob2, bob2Says) = Guest(lobby, 4, RoomMode.Return, "ABC234", "Bob_7");
            bob2Says(60);
            var (ann2, ann2Says) = Guest(lobby, 3, RoomMode.Return, "ABC234", "Ann");
            ann2Says(60.1);
            Assert.That(ann2.Room.FoeName, Is.EqualTo("Bob_7"));
        }

        [Test]
        public void Wrong_full_and_taken_rooms_are_refused()
        {
            var lobby = new NetLobby(4);
            var (lost, lostSays) = Guest(lobby, 1, RoomMode.Join, "ABC234");
            lostSays(0);
            Assert.That(lost.Rejected, Is.EqualTo("room_missing"));
            var (bad, badSays) = Guest(lobby, 2, RoomMode.Create, "O0I1!!");
            badSays(0);
            Assert.That(bad.Rejected, Is.EqualTo("room_missing"));
            Guest(lobby, 3, RoomMode.Create, "ABC234").say(0);
            var (taken, takenSays) = Guest(lobby, 4, RoomMode.Create, "ABC234");
            takenSays(0);
            Assert.That(taken.Rejected, Is.EqualTo("room_taken"));
            Guest(lobby, 5, RoomMode.Join, "ABC234").say(0);
            var (third, thirdSays) = Guest(lobby, 6, RoomMode.Join, "ABC234");
            thirdSays(0);
            Assert.That(third.Rejected, Is.EqualTo("room_full"));
            Guest(lobby, 7, RoomMode.Create, "DEF567").say(0);
            Guest(lobby, 8, RoomMode.Anyone, "").say(0);
            var (late, lateSays) = Guest(lobby, 9, RoomMode.Anyone, "");
            lateSays(0);
            Assert.That(late.Rejected, Is.EqualTo("server_full"));
        }

        [Test]
        public void Leaving_a_room_frees_the_seat_and_takes_back_the_other_players_ready()
        {
            var lobby = new NetLobby();
            var (ann, annSays) = Guest(lobby, 1, RoomMode.Create, "ABC234");
            annSays(0);
            Guest(lobby, 2, RoomMode.Join, "ABC234", "Bob").say(0.1);
            ann.SetReady(true);
            annSays(0.2);
            Assert.That(lobby.Leave(2));
            annSays(0.3);
            Assert.That(ann.Ready, Is.False);
            annSays(0.4); // the correction reaches the server
            var (cat, catSays) = Guest(lobby, 3, RoomMode.Join, "ABC234", "Cat");
            cat.SetReady(true);
            catSays(0.5);
            Assert.That(lobby.Next(0.6), Is.Null, "Ann was ready for Bob, not for Cat");
            // gone quiet counts as gone
            annSays(4);
            Assert.That(lobby.Next(4.1), Is.Null);
            annSays(4.2);
            Assert.That(ann.Room.FoeHere, Is.False);
        }

        [Test]
        public void Strangers_are_paired_in_order_and_never_with_a_room()
        {
            var lobby = new NetLobby();
            Guest(lobby, 1, RoomMode.Create, "ABC234").say(0);
            Guest(lobby, 2, RoomMode.Anyone, "").say(0);
            Assert.That(lobby.Next(1), Is.Null);
            Guest(lobby, 3, RoomMode.Anyone, "").say(1);
            var pair = lobby.Next(1);
            Assert.That(pair.Value.a.Token, Is.EqualTo(2));
            Assert.That(pair.Value.b.Token, Is.EqualTo(3));
            Guest(lobby, 5, RoomMode.Anyone, "").say(1);
            Assert.That(lobby.Next(2, botAfter: 2), Is.Null);
            var bot = lobby.Next(3.5, botAfter: 2);
            Assert.That(bot.Value.a.Token, Is.EqualTo(5));
            Assert.That(bot.Value.b, Is.Null);
            Assert.That(lobby.Count, Is.EqualTo(0), "the silent room is gone too");
        }

        [Test]
        public void A_name_from_the_network_is_shown_only_if_it_is_a_valid_name()
        {
            var lobby = new NetLobby();
            Guest(lobby, 1, RoomMode.Create, "ABC234", "<b>x</b>").say(0);
            var (bob, bobSays) = Guest(lobby, 2, RoomMode.Join, "ABC234", "Bob");
            bobSays(0);
            Assert.That(bob.Room.FoeName, Is.EqualTo(""));
        }

        [Test]
        public void Waiting_replies_show_the_server_is_alive()
        {
            var c = new NetMatchClient(7, new LoadoutSpec());
            c.Receive(NetProtocol.Simple(PacketType.Wait));
            c.Receive(NetProtocol.Simple(PacketType.Wait));
            Assert.That(c.Waiting);
            Assert.That(c.WaitReplies, Is.EqualTo(2));
            Assert.That(c.Playing, Is.False);
        }

        [Test]
        public void Loadouts_that_do_not_exist_or_do_not_fit_are_refused()
        {
            Assert.That(new LoadoutSpec { Robot = "nope" }.ToLoadout(out _), Is.Null);
            Assert.That(new LoadoutSpec { AddOns = { "laser_t9" } }.ToLoadout(out _), Is.Null);
            Assert.That(new LoadoutSpec { AddOns = { "blade_t0", "blade_t0" } }.ToLoadout(out string twice), Is.Null);
            Assert.That(twice, Is.Not.Null);
            var l = new LoadoutSpec { Level = 250, Condition = 50f }.ToLoadout(out _);
            Assert.That(l.RobotLevel, Is.EqualTo(Progression.Upgrades.MaxLevel(GameData.Robot("brawler_bolt").Tier)));
            Assert.That(l.Condition, Is.EqualTo(1f));
        }

        [Test]
        public void Both_players_see_both_paint_jobs()
        {
            var paint = new Progression.Customisation { SecondaryColor = 0xC9A227FF, AccentColor = 0xE06A1BFF, FinishId = "matte", PatternId = "flames", NumberPlate = "007" };
            paint.DecalIds = new[] { "skull", "", "snow" };
            var a = new LoadoutSpec { Paint = paint };
            var server = new NetMatchServer(0, a, new LoadoutSpec { Robot = "jugg_anvil" }, 1, 2, 3);
            var mine = new NetMatchClient(1, a);
            var theirs = new NetMatchClient(2, new LoadoutSpec { Robot = "jugg_anvil" });
            mine.Receive(server.Welcome(0));
            theirs.Receive(server.Welcome(1));
            string key = Progression.Cosmetics.Key(paint);
            Assert.That(Progression.Cosmetics.Key(mine.Mine.Paint), Is.EqualTo(key));
            Assert.That(Progression.Cosmetics.Key(theirs.Theirs.Paint), Is.EqualTo(key));
            Assert.That(Progression.Cosmetics.Key(theirs.Mine.Paint), Is.EqualTo(Progression.Cosmetics.Key(null)));

            Assert.That(NetProtocol.ReadHello(NetProtocol.Hello(new Hello { Token = 9, Loadout = a }), out var h));
            Assert.That(Progression.Cosmetics.Key(h.Loadout.Paint), Is.EqualTo(key));
        }

        [Test]
        public void Paint_that_does_not_exist_is_replaced_or_refused()
        {
            var bad = new Progression.Customisation { SecondaryColor = 0xE51E14FF, PatternId = "rude", FinishId = null, NumberPlate = "A1", DecalIds = new[] { "nope" } };
            Assert.That(Progression.Cosmetics.Key(bad), Is.EqualTo(Progression.Cosmetics.Key(new Progression.Customisation())));
            Assert.That(Progression.Cosmetics.Clean(null).DecalIds, Is.EqualTo(new[] { "", "", "" }));
            // an unknown pattern, and a number too long for its digits
            foreach (var bytes in new[] { new byte[] { 0, 0, 0, 200, 0, 0, 0, 0, 0, 0 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 1, 99, 0 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 3, 0xFF, 0xFF } })
            {
                var r = new ByteReader(bytes);
                Progression.Cosmetics.Read(r);
                Assert.That(r.Ok, Is.False);
            }
            var rnd = new Random(8);
            var poses = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 200; i++)
            {
                var c = Progression.Cosmetics.Random(rnd.Next);
                Assert.That(Progression.Cosmetics.Key(Progression.Cosmetics.Clean(c)), Is.EqualTo(Progression.Cosmetics.Key(c)));
                // and the victory pose crosses the wire with the paint
                var w = new ByteWriter();
                Progression.Cosmetics.Write(w, c);
                var back = Progression.Cosmetics.Read(new ByteReader(w.ToArray()));
                Assert.That(back.PoseId, Is.EqualTo(c.PoseId));
                poses.Add(c.PoseId);
            }
            Assert.That(poses, Is.EquivalentTo(Progression.Cosmetics.Poses), "bots strike every pose");
            Assert.That(Progression.Cosmetics.Clean(new Progression.Customisation { PoseId = "moonwalk" }).PoseId, Is.EqualTo("salute"));
            var unknownPose = new ByteReader(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 9 });
            Progression.Cosmetics.Read(unknownPose);
            Assert.That(unknownPose.Ok, Is.False, "a pose that does not exist");
        }

        [Test]
        public void A_bot_can_take_the_second_seat()
        {
            var spec = new LoadoutSpec();
            var server = new NetMatchServer(0, spec, new LoadoutSpec { Robot = "jugg_anvil" }, 5, 0, 3, BotDifficulty.Hard);
            var client = new NetMatchClient(5, spec);
            client.Receive(server.Welcome(0));
            for (int i = 0; i < 20 * SimConstants.TickRate; i++)
            {
                server.Tick();
                client.Receive(server.Snapshot(0));
                client.Tick(InputCmd.Idle);
                server.Receive(client.Outgoing());
            }
            Assert.That(client.View.Robots[0].Health, Is.LessThan(client.View.Robots[0].MaxHealth), "the bot attacks");
        }
    }
}
