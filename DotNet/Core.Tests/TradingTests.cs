using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Parts, area repairs, the inventory limit, the parts garage and the community market.</summary>
    [TestFixture]
    public class TradingTests
    {
        [SetUp, TearDown]
        public void BuiltIn() => Tuning.Reset();

        static (RobotInstance robot, Dictionary<string, PartInstance> parts) Robot(string id, float condition = 1f, float wear = 0f, bool starter = false)
        {
            var def = GameData.Robot(id);
            var r = new RobotInstance { InstanceId = "r_" + id, DefId = id, Condition = condition, IsStarter = starter };
            var parts = new Dictionary<string, PartInstance>();
            for (int i = 0; i < PartDef.Count; i++)
            {
                var p = new PartInstance { InstanceId = $"p{i}_{id}", DefId = PartCatalogue.Stock(def, (PartSlot)i).Id, Wear = wear };
                parts[p.InstanceId] = p;
                r.PartIds[i] = p.InstanceId;
            }
            return (r, parts);
        }

        static Func<string, PartInstance> Lookup(Dictionary<string, PartInstance> d) => id => id != null && d.TryGetValue(id, out var p) ? p : null;

        [Test]
        public void Every_robot_has_one_stock_part_for_each_area_and_parts_list_what_they_fit()
        {
            foreach (var r in GameData.Robots)
                for (int i = 0; i < PartDef.Count; i++)
                {
                    var stock = PartCatalogue.Stock(r, (PartSlot)i);
                    Assert.That(stock.Fits(r), $"{r.Id} {(PartSlot)i}");
                    Assert.That(PartCatalogue.All.Count(p => p.Slot == (PartSlot)i && p.Tier == Tier.Common && p.Fits(r)), Is.EqualTo(1), $"{r.Id} {(PartSlot)i}");
                }
            Assert.That(PartCatalogue.ById("track_drive_t1").Compatible().Select(r => r.Id), Is.EquivalentTo(new[] { "brawler_riveter", "jugg_anvil", "jugg_bulwark" }));
            Assert.That(PartCatalogue.ById("wedge_hydraulics_t0").Compatible().Select(r => r.Id), Is.EquivalentTo(new[] { "jugg_bulwark", "vanguard_ironcrusher" }));
            Assert.That(PartCatalogue.ById("track_drive_t0").Fits(GameData.Robot("striker_dart")), Is.False, "a torque drive does not go on standard wheels");
            Assert.That(PartCatalogue.ById("sprint_gearbox_t1").Fits(GameData.Robot("jugg_anvil")), Is.False, "nor a gearbox on heavy tyres");
            Assert.That(GameData.Robots.Any(r => r.Drive == DriveType.Treads), Is.False, "no robot runs on treads since the owner's models");
        }

        [Test]
        public void Each_area_repairs_at_its_own_price_and_time()
        {
            var (r, parts) = Robot("jugg_anvil", condition: 0.5f, wear: 0.6f);
            var p = Lookup(parts);
            long weapon = AreaRepair.AreaCost(r, RepairArea.Weapon, p), drive = AreaRepair.AreaCost(r, RepairArea.Drive, p);
            long power = AreaRepair.AreaCost(r, RepairArea.Power, p), armour = AreaRepair.AreaCost(r, RepairArea.Armour, p);
            Assert.That(weapon, Is.GreaterThan(power));
            Assert.That(power, Is.GreaterThan(drive));
            Assert.That(drive, Is.GreaterThan(armour));
            Assert.That(AreaRepair.AreaSeconds(r, RepairArea.Weapon, p), Is.GreaterThan(AreaRepair.AreaSeconds(r, RepairArea.Armour, p)));
            Assert.That(AreaRepair.Needed(r, p), Is.EqualTo(AreaRepair.All));
            int two = AreaRepair.Bit(RepairArea.Drive) | AreaRepair.Bit(RepairArea.Armour);
            Assert.That(AreaRepair.Cost(r, two, p), Is.EqualTo(drive + armour));
            Assert.That(AreaRepair.Seconds(r, two, p), Is.EqualTo(AreaRepair.AreaSeconds(r, RepairArea.Drive, p) + AreaRepair.AreaSeconds(r, RepairArea.Armour, p)));
        }

        [Test]
        public void A_workshop_job_fixes_only_the_areas_chosen()
        {
            var (r, parts) = Robot("jugg_anvil", condition: 0.5f, wear: 0.6f);
            var p = Lookup(parts);
            var wallet = new Wallet();
            wallet.Apply(Transaction.Grant("g", Currency.Coins, 100000, "test"));
            var shop = new Workshop();
            int areas = AreaRepair.Bit(RepairArea.Drive) | AreaRepair.Bit(RepairArea.Body);
            long cost = AreaRepair.Cost(r, areas, p);
            Assert.That(shop.StartRepair(r, areas, p, wallet, 1000, "tx"), Is.EqualTo(WorkshopResult.Ok));
            Assert.That(wallet.Get(Currency.Coins), Is.EqualTo(100000 - cost));
            int secs = shop.Jobs[0].DurationSeconds;
            Assert.That(shop.CollectFinished(new[] { r }, 1000 + secs - 1, p), Is.Zero);
            Assert.That(shop.CollectFinished(new[] { r }, 1000 + secs, p), Is.EqualTo(1));
            Assert.That(r.Condition, Is.EqualTo(1f));
            Assert.That(parts[r.PartIds[(int)PartSlot.Drive]].Wear, Is.Zero);
            Assert.That(parts[r.PartIds[(int)PartSlot.Weapon]].Wear, Is.EqualTo(0.6f), "not chosen, not repaired");
            Assert.That(shop.StartRepair(r, AreaRepair.Bit(RepairArea.Drive), p, wallet, 5000, "tx2"), Is.EqualTo(WorkshopResult.NothingToRepair));
        }

        [Test]
        public void The_starter_robot_is_repaired_free_and_fast_in_every_area()
        {
            var (r, parts) = Robot("brawler_bolt", condition: 0.2f, wear: 1f, starter: true);
            Assert.That(AreaRepair.Cost(r, AreaRepair.All, Lookup(parts)), Is.Zero);
            Assert.That(AreaRepair.Seconds(r, AreaRepair.All, Lookup(parts)), Is.LessThanOrEqualTo(Repair.StarterMaxSeconds));
        }

        [Test]
        public void Parts_go_only_into_robots_they_fit_and_a_robot_needs_all_four_to_fight()
        {
            var (dart, dartParts) = Robot("striker_dart");
            var track = new PartInstance { InstanceId = "t", DefId = "track_drive_t2" };
            Assert.That(PartFitting.CanInstall(dart, track, false, new[] { dart }), Is.EqualTo(PartFitting.Check.DoesNotFit));
            var gearbox = new PartInstance { InstanceId = "g", DefId = "sprint_gearbox_t2" };
            Assert.That(PartFitting.CanInstall(dart, gearbox, false, new[] { dart }), Is.EqualTo(PartFitting.Check.Ok));
            Assert.That(PartFitting.CanInstall(dart, gearbox, true, new[] { dart }), Is.EqualTo(PartFitting.Check.InRepair));
            Assert.That(PartFitting.CanInstall(dart, dartParts[dart.PartIds[1]], false, new[] { dart }), Is.EqualTo(PartFitting.Check.Fitted));
            Assert.That(PartFitting.Complete(dart));
            dart.PartIds[(int)PartSlot.Power] = null;
            Assert.That(PartFitting.Complete(dart), Is.False);
            Assert.That(PartFitting.CanRemove(dart, PartSlot.Power, false), Is.EqualTo(PartFitting.Check.Empty));
            Assert.That(PartFitting.WearAfterMatch(0.2f, 0.6f), Is.EqualTo(0.4f).Within(1e-5f), "half the fight's wear stays");
        }

        [Test]
        public void The_inventory_counts_loose_items_and_grows_with_special_cash()
        {
            var (r, parts) = Robot("brawler_bolt");
            var addOns = new List<AddOnInstance> { new AddOnInstance { InstanceId = "a1", DefId = "hammer_t0" }, new AddOnInstance { InstanceId = "a2", DefId = "flamer_t0" } };
            r.AddOnIds[0] = "a1";
            var loose = parts.Values.ToList();
            loose.Add(new PartInstance { InstanceId = "x", DefId = "capacitor_t2" });
            Assert.That(InventoryLimit.Used(addOns, loose, new[] { r }), Is.EqualTo(2), "the unfitted add-on and the loose part");
            Assert.That(InventoryLimit.Capacity(0), Is.EqualTo(InventoryLimit.BaseSlots));
            Assert.That(InventoryLimit.Capacity(2), Is.EqualTo(InventoryLimit.BaseSlots + 2 * InventoryLimit.SlotsPerUpgrade));
            Assert.That(InventoryLimit.UpgradeCost(1), Is.GreaterThan(InventoryLimit.UpgradeCost(0)));
            Assert.That(InventoryLimit.UpgradeCost(InventoryLimit.MaxUpgrades), Is.EqualTo(-1));
        }

        [Test]
        public void The_parts_garage_shows_a_few_items_that_change_every_few_hours()
        {
            long now = 1_800_000_000;
            var a = PartsGarage.StockAt(now);
            Assert.That(a.Count, Is.EqualTo(PartsGarage.Slots));
            Assert.That(PartsGarage.StockAt(now + 60).Select(o => o.Id), Is.EqualTo(a.Select(o => o.Id)), "the same stock all period, for everyone");
            var next = PartsGarage.StockAt(PartsGarage.NextRefresh(now));
            Assert.That(next.Select(o => o.Id).Intersect(a.Select(o => o.Id)), Is.Empty);
            Assert.That(next.Select(o => o.DefId + o.Level), Is.Not.EqualTo(a.Select(o => o.DefId + o.Level)));
            Assert.That(a.All(o => o.Price > 0 && o.Kind != ItemKind.Robot));
        }

        [Test]
        public void One_cheap_high_value_deal_a_day_at_an_unannounced_hour()
        {
            var starts = new HashSet<long>();
            for (long day = 20000; day < 20030; day++)
            {
                long start = PartsGarage.DealStart(day);
                starts.Add((start - day * 86400) / 3600);
                Assert.That(PartsGarage.DealAt(start - 1), Is.Null);
                var deal = PartsGarage.DealAt(start + 60);
                Assert.That(deal, Is.Not.Null);
                Assert.That(PartsGarage.DealAt(start + PartsGarage.DealHours * 3600), Is.Null, "gone after its hours");
                Assert.That(deal.Price, Is.LessThan(deal.FullPrice * 0.7f));
                bool valuable = deal.Kind == ItemKind.Robot ? GameData.Robot(deal.DefId).Tier >= Tier.Rare
                    : deal.Kind == ItemKind.Part ? PartCatalogue.ById(deal.DefId).Tier == Tier.Epic : GameData.AddOnById(deal.DefId).Tier >= Tier.Rare;
                Assert.That(valuable, deal.DefId);
            }
            Assert.That(starts.Count, Is.GreaterThan(5), "a different hour on different days");
        }

        [Test]
        public void Worn_parts_are_worth_less_and_asking_prices_stay_near_the_value()
        {
            var d = PartCatalogue.ById("heavy_plating_t2");
            Assert.That(ItemValue.Part(d, 0, 0.8f), Is.LessThan(ItemValue.Part(d, 0, 0f) / 2));
            Assert.That(ItemValue.Part(d, 3, 0f), Is.GreaterThan(ItemValue.Part(d, 0, 0f)));
            var l = new Listing { Kind = ItemKind.Part, Part = new PartInstance { InstanceId = "p", DefId = d.Id, Wear = 0.5f, Used = true } };
            long v = Market.Value(l);
            Assert.That(Market.PriceCheck(l, v), Is.EqualTo(Market.Check.Ok));
            Assert.That(Market.PriceCheck(l, v * 5), Is.EqualTo(Market.Check.BadPrice));
            Assert.That(Market.PriceCheck(l, 1), Is.EqualTo(Market.Check.BadPrice));
            Assert.That(Market.IsNew(l), Is.False);
            Assert.That(Market.Payout(1000), Is.EqualTo(900));
        }

        [Test]
        public void A_robot_listing_is_used_once_it_has_fought_and_worth_less_damaged()
        {
            var (r, parts) = Robot("jugg_bulwark");
            var l = new Listing { Kind = ItemKind.Robot, Robot = r, RobotParts = parts.Values.ToList() };
            Assert.That(Market.IsNew(l));
            long fresh = Market.Value(l);
            r.Condition = 0.4f;
            parts.Values.First().Wear = 0.7f;
            Assert.That(Market.IsNew(l), Is.False);
            Assert.That(Market.Value(l), Is.LessThan(fresh));
            Assert.That(Market.CanBuy(l, "me", 1_000_000, 0), Is.EqualTo(Market.Check.Ok), "a robot needs no inventory room");
            var part = new Listing { Kind = ItemKind.Part, SellerId = "x", Price = 100, Part = parts.Values.First() };
            Assert.That(Market.CanBuy(part, "me", 1000, 0), Is.EqualTo(Market.Check.NoRoom));
            Assert.That(Market.CanBuy(part, "x", 1000, 5), Is.EqualTo(Market.Check.OwnListing));
            Assert.That(Market.CanBuy(part, "me", 50, 5), Is.EqualTo(Market.Check.NotEnoughCoins));
        }

        [Test]
        public void Compatibility_lists_the_robots_an_item_fits()
        {
            Assert.That(Market.FitsOn(ItemKind.AddOn, "hammer_t0").All(r => r.Stats.WeaponCapacity == WeaponClass.Heavy));
            Assert.That(Market.FitsOn(ItemKind.AddOn, "flamer_t0").Count, Is.EqualTo(GameData.Robots.Count));
            Assert.That(Market.FitsOn(ItemKind.AddOn, "shocker_t0").Any(r => r.Id == "brawler_bolt"), Is.False, "no model of it for Bolt");
            Assert.That(Market.FitsOn(ItemKind.Part, "hammer_actuator_t1").Single().Id, Is.EqualTo("jugg_anvil"));
        }

        [Test]
        public void The_stand_in_market_has_new_and_used_items_and_fair_prices_sell()
        {
            long now = 1_800_000_000;
            var list = MarketStandIn.Listings(now);
            Assert.That(list.Count, Is.EqualTo(MarketStandIn.BatchSize));
            Assert.That(list.Any(Market.IsNew) && list.Any(l => !Market.IsNew(l)));
            Assert.That(list.Select(l => l.Kind).Distinct().Count(), Is.GreaterThanOrEqualTo(2));
            Assert.That(list.All(l => Market.PriceCheck(l, l.Price) == Market.Check.Ok));
            Assert.That(MarketStandIn.Listings(now + 60).Select(l => l.Id), Is.EqualTo(list.Select(l => l.Id)));

            int fairSold = 0, greedySold = 0;
            for (int i = 0; i < 200; i++)
            {
                var part = new PartInstance { InstanceId = "p" + i, DefId = "cell_bank_t1" };
                var fair = new Listing { Id = "fair" + i, Kind = ItemKind.Part, Part = part, ListedUnix = now };
                fair.Price = Market.Value(fair);
                var greedy = new Listing { Id = "greedy" + i, Kind = ItemKind.Part, Part = part, ListedUnix = now, Price = Market.Value(fair) * 3 };
                if (MarketStandIn.SoldBy(fair, now + 24 * 3600, out _)) fairSold++;
                if (MarketStandIn.SoldBy(greedy, now + 24 * 3600, out _)) greedySold++;
            }
            Assert.That(fairSold, Is.GreaterThan(150), "a fair price sells within a day");
            Assert.That(greedySold, Is.LessThan(20));
        }
    }
}
