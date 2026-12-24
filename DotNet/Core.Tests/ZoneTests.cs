using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Directional damage, shields and add-on weapons (MVP-Specs section 4b).</summary>
    [TestFixture]
    public class ZoneTests
    {
        static readonly InputCmd Hammer = new InputCmd(0, 0, InputButtons.Primary);

        static RobotLoadout HammerBot(string robot = "brawler_bolt") => TestMatches.Loadout(robot, WeaponType.SledgeHammer);

        static RobotLoadout Target(string robot, params AddOnDef[] addOns) => new RobotLoadout
        {
            Robot = GameData.Robot(robot),
            Primary = GameData.Weapon(WeaponType.SledgeHammer),
            AddOns = addOns.ToList(),
        };

        /// <summary>Robot 0 faces robot 1 from 0.1 m; robot 1 is turned so robot 0 strikes the given zone.</summary>
        static float HammerHitOn(HitZone zone, RobotLoadout target, out MatchState state)
        {
            var s = TestMatches.Fighting(HammerBot(), target);
            TestMatches.FaceOff(s, 0.1f);
            var t = s.Robots[1];
            // FaceOff turns robot 1 toward robot 0 (front). Turn it away for side and rear hits.
            t.Heading = zone == HitZone.Front ? FMath.Pi : zone == HitZone.Side ? FMath.Pi * 0.5f : 0f;
            TestMatches.Place(s, 0.1f);
            Assert.That(Simulation.ZoneOf(t, s.Robots[0].Pos), Is.EqualTo(zone));
            float before = t.Health;
            TestMatches.Run(s, 30, Hammer, InputCmd.Idle);
            state = s;
            return before - t.Health;
        }

        [Test]
        public void Zone_is_judged_from_the_target_heading()
        {
            var s = TestMatches.Fighting(HammerBot(), HammerBot());
            var t = s.Robots[1];
            t.Pos = Vec2.Zero;
            t.Heading = 0f; // facing +Y
            Assert.That(Simulation.ZoneOf(t, new Vec2(0f, 3f)), Is.EqualTo(HitZone.Front));
            Assert.That(Simulation.ZoneOf(t, new Vec2(3f, 0f)), Is.EqualTo(HitZone.Side));
            Assert.That(Simulation.ZoneOf(t, new Vec2(-3f, 0f)), Is.EqualTo(HitZone.Side));
            Assert.That(Simulation.ZoneOf(t, new Vec2(0f, -3f)), Is.EqualTo(HitZone.Rear));
            // Edges: 45 degrees off the nose is still front; 150 degrees round is rear
            Assert.That(Simulation.ZoneOf(t, new Vec2(2f, 2f)), Is.EqualTo(HitZone.Front));
            Assert.That(Simulation.ZoneOf(t, Vec2.FromHeading(150f * FMath.Deg2Rad) * 3f), Is.EqualTo(HitZone.Rear));
        }

        [Test]
        public void Rear_hits_hurt_more_than_side_hits_which_hurt_more_than_front_hits()
        {
            float front = HammerHitOn(HitZone.Front, Target("jugg_anvil"), out var s);
            float side = HammerHitOn(HitZone.Side, Target("jugg_anvil"), out _);
            float rear = HammerHitOn(HitZone.Rear, Target("jugg_anvil"), out _);
            var z = GameData.Robot("jugg_anvil").Zones;
            float armour = s.Robots[1].Stats.Armour;
            float raw = GameData.Weapon(WeaponType.SledgeHammer).Damage * 100f / (100f + armour);
            Assert.That(front, Is.EqualTo(raw * z.Front).Within(0.5f));
            Assert.That(side, Is.EqualTo(raw * z.Side).Within(0.5f));
            Assert.That(rear, Is.EqualTo(raw * z.Rear).Within(0.5f));
            Assert.That(rear, Is.GreaterThan(side));
            Assert.That(side, Is.GreaterThan(front));
        }

        [Test]
        public void Wedge_robots_take_less_from_the_front()
        {
            Assert.That(GameData.Robot("vanguard_ironcrusher").Zones.Front, Is.LessThan(GameData.Robot("jugg_anvil").Zones.Front));
            Assert.That(GameData.Robot("jugg_bulwark").Zones.Front, Is.LessThan(1f));
        }

        [Test]
        public void Front_shield_soaks_front_hits_but_not_rear_hits()
        {
            var shield = AddOnDef.Of(GameData.Shield(ShieldType.FrontShield));
            float frontBare = HammerHitOn(HitZone.Front, Target("jugg_anvil"), out _);
            float frontShielded = HammerHitOn(HitZone.Front, Target("jugg_anvil", shield), out var s1);
            float rearShielded = HammerHitOn(HitZone.Rear, Target("jugg_anvil", shield), out var s2);

            Assert.That(frontShielded, Is.EqualTo(frontBare * (1f - shield.Shield.Absorb)).Within(0.5f), "the shield takes its share of a front hit");
            Assert.That(s1.Robots[1].Shields[0].Health, Is.LessThan(shield.Shield.Health), "the shield took damage");
            Assert.That(s2.Robots[1].Shields[0].Health, Is.EqualTo(shield.Shield.Health), "a rear hit never touches a front shield");
            Assert.That(rearShielded, Is.GreaterThan(frontShielded * 2f), "hit from behind, a shielded robot takes far more");
        }

        [Test]
        public void Shield_breaks_after_soaking_its_health_and_then_stops_protecting()
        {
            var shield = AddOnDef.Of(GameData.Shield(ShieldType.FrontShield));
            var s = TestMatches.Fighting(HammerBot(), Target("jugg_anvil", shield));
            var t = s.Robots[1];
            bool broke = false;
            for (int swing = 0; swing < 30 && !broke; swing++)
            {
                TestMatches.FaceOff(s, 0.1f);
                TestMatches.Run(s, 1, Hammer, InputCmd.Idle);
                broke |= s.Events.Any(e => e.Type == SimEventType.ShieldBroken && e.Robot == 1);
                TestMatches.Run(s, 95, InputCmd.Idle, InputCmd.Idle); // wind-up and cooldown
                broke |= t.Shields[0].Broken;
            }
            Assert.That(broke, Is.True, "a front shield breaks under repeated hammer blows");
            Assert.That(t.ShieldFor(HitZone.Front), Is.Null);

            // Once broken, a front hit lands in full again
            TestMatches.FaceOff(s, 0.1f);
            float before = t.Health;
            TestMatches.Run(s, 30, Hammer, InputCmd.Idle);
            float raw = GameData.Weapon(WeaponType.SledgeHammer).Damage * 100f / (100f + t.Stats.Armour) * t.Def.Zones.Front;
            Assert.That(before - t.Health, Is.EqualTo(raw).Within(0.5f));
        }

        [Test]
        public void Wrap_armour_covers_both_sides_and_the_rear_but_not_the_front()
        {
            var wrap = AddOnDef.Of(GameData.Shield(ShieldType.WrapArmour));
            Assert.That(HammerHitOn(HitZone.Side, Target("jugg_anvil", wrap), out var s), Is.LessThan(HammerHitOn(HitZone.Side, Target("jugg_anvil"), out _)));
            Assert.That(HammerHitOn(HitZone.Rear, Target("jugg_anvil", wrap), out _), Is.LessThan(HammerHitOn(HitZone.Rear, Target("jugg_anvil"), out _)));
            Assert.That(HammerHitOn(HitZone.Front, Target("jugg_anvil", wrap), out _), Is.EqualTo(HammerHitOn(HitZone.Front, Target("jugg_anvil"), out _)).Within(0.01f));
            var t = s.Robots[1];
            Assert.That(t.ShieldFor(HitZone.Side), Is.Not.Null);
            Assert.That(t.ShieldFor(HitZone.Rear), Is.Not.Null);
            Assert.That(t.ShieldFor(HitZone.Front), Is.Null);
        }

        [Test]
        public void Shields_cost_top_speed()
        {
            var plain = Simulation.CreateMatch(Arenas.ScrapYard, Target("brawler_bolt"), Target("brawler_bolt"), 1);
            var heavy = Simulation.CreateMatch(Arenas.ScrapYard,
                Target("brawler_bolt", AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)), AddOnDef.Of(GameData.Shield(ShieldType.WrapArmour))),
                Target("brawler_bolt"), 1);
            float penalty = GameData.Shield(ShieldType.FrontShield).SpeedPenalty + GameData.Shield(ShieldType.WrapArmour).SpeedPenalty;
            Assert.That(heavy.Robots[0].Stats.Speed, Is.EqualTo(plain.Robots[0].Stats.Speed * (1f - penalty)).Within(0.001f));
        }

        [Test]
        public void Addon_weapons_fire_on_the_secondary_button_and_the_base_weapon_on_primary()
        {
            var loadout = RobotLoadout.For(GameData.Robot("brawler_bolt"), AddOnDef.Of(GameData.Weapon(WeaponType.Chainsaw)));
            Assert.That(loadout.Primary.Type, Is.EqualTo(WeaponType.ShockClaws), "Bolt's base weapon");
            var s = TestMatches.Fighting(loadout, Target("jugg_anvil"));
            TestMatches.FaceOff(s, 0.1f);
            float before = s.Robots[1].Health;
            TestMatches.Run(s, 25, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
            Assert.That(s.Robots[1].Health, Is.LessThan(before), "chainsaw add-on cuts");
            Assert.That(s.Robots[0].Primary.Cooldown, Is.EqualTo(0f), "the base weapon did not fire");
            Assert.That(s.Robots[0].AddOnWeapons[0].Firing || s.Robots[0].DamageDealt > 0f, Is.True);
        }

        [Test]
        public void Two_addon_weapons_both_fire_on_secondary()
        {
            var loadout = RobotLoadout.For(GameData.Robot("jugg_bulwark"),
                AddOnDef.Of(GameData.Weapon(WeaponType.Chainsaw)), AddOnDef.Of(GameData.Weapon(WeaponType.SpinningBlade)));
            var s = TestMatches.Fighting(loadout, Target("jugg_anvil"));
            TestMatches.FaceOff(s, 0.1f);
            var hits = new HashSet<WeaponType>();
            for (int i = 0; i < 25; i++)
            {
                Simulation.Step(s, new InputCmd(0, 0, InputButtons.Secondary), InputCmd.Idle);
                foreach (var e in s.Events)
                    if (e.Type == SimEventType.ContinuousHit && e.Robot == 0) hits.Add(e.Weapon);
            }
            Assert.That(hits, Does.Contain(WeaponType.Chainsaw));
            Assert.That(hits, Does.Contain(WeaponType.SpinningBlade));
        }

        [Test]
        public void Hit_events_report_zone_and_shield_soak()
        {
            var shield = AddOnDef.Of(GameData.Shield(ShieldType.FrontShield));
            var s = TestMatches.Fighting(HammerBot(), Target("jugg_anvil", shield));
            TestMatches.FaceOff(s, 0.1f);
            SimEvent? hit = null;
            for (int i = 0; i < 30 && hit == null; i++)
            {
                Simulation.Step(s, Hammer, InputCmd.Idle);
                foreach (var e in s.Events)
                    if (e.Type == SimEventType.WeaponHit) hit = e;
            }
            Assert.That(hit.HasValue, Is.True);
            Assert.That(hit.Value.Zone, Is.EqualTo(HitZone.Front));
            Assert.That(hit.Value.Absorbed, Is.GreaterThan(0f));
        }

        [Test]
        public void Every_robot_fights_with_its_standard_loadout()
        {
            foreach (var r in GameData.Robots)
            {
                var a = RobotLoadout.For(r, AddOnDef.Of(GameData.Shield(ShieldType.FrontShield)));
                var b = RobotLoadout.For(GameData.Robots[0]);
                var s = Simulation.CreateMatch(Arenas.ScrapYard, a, b, 7);
                var bot0 = new BotBrain(0, BotDifficulty.Hard, 1);
                var bot1 = new BotBrain(1, BotDifficulty.Hard, 2);
                for (int t = 0; t < 60 * SimConstants.TickRate && !s.IsOver; t++)
                    Simulation.Step(s, bot0.Think(s), bot1.Think(s));
                Assert.That(s.Robots[0].DamageDealt + s.Robots[1].DamageDealt, Is.GreaterThan(0f), r.Id);
                Assert.That(float.IsNaN(s.Robots[0].Health), Is.False, r.Id);
            }
        }
    }
}
