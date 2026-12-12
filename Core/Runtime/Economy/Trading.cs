using System;
using System.Collections.Generic;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;

namespace IronClash.Core.Economy
{
    public enum ItemKind { Part, AddOn, Robot }

    /// <summary>
    /// What items are worth in coins: the parts garage sells at this, the market suggests it and keeps asking prices
    /// within a band around it (so the market cannot be used to pass coins between accounts).
    /// </summary>
    public static class ItemValue
    {
        /// <summary>A new Common part of each area, level 0.</summary>
        internal static readonly long[] PartBase = { 500, 350, 400, 300 };

        public static long Part(PartDef d, int level, float wear) =>
            (long)MathF.Round(PartBase[(int)d.Slot] * (1f + 0.9f * (int)d.Tier) * (1f + 0.12f * level) * (1f - 0.65f * Math.Clamp(wear, 0f, 1f)));

        public static long Part(PartInstance p) => Part(p.Def, p.Level, p.Wear);

        public static long AddOn(AddOnDef d, int level) =>
            (long)MathF.Round(ShopCatalogue.AddOnPrice(d) * (1f + 1.2f * (int)d.Tier) * (1f + 0.12f * level));

        /// <summary>A robot with the parts in it: worn or missing parts and a damaged body bring the price down.</summary>
        public static long Robot(RobotInstance r, Func<string, PartInstance> part)
        {
            float body = ShopCatalogue.RobotPrice(r.Def) * (1f + 0.1f * r.Level) * (0.45f + 0.55f * Math.Clamp(r.Condition, 0f, 1f));
            long parts = 0;
            for (int i = 0; i < PartDef.Count; i++)
            {
                var p = AreaRepair.PartIn(r, (PartSlot)i, part);
                long stock = Part(PartCatalogue.Stock(r.Def, (PartSlot)i), 0, 0f);
                parts += (p != null ? Part(p) : 0) - stock;
            }
            return Math.Max(50, (long)MathF.Round(body) + parts);
        }
    }

    /// <summary>One thing on offer in the parts garage or on the market.</summary>
    [Serializable]
    public sealed class Offer
    {
        public string Id;
        public ItemKind Kind;
        public string DefId;
        public int Level;
        public float Wear;
        public uint Colour = 0x8A9099FF;
        public long Price;
        /// <summary>The usual price, when this one is reduced (the daily deal).</summary>
        public long FullPrice;
    }

    /// <summary>
    /// The parts garage: a few items at a time, a new stock every <see cref="RefreshHours"/> hours, the same for every
    /// player, so finding a part means coming back. Each day, at a time nobody knows in advance, one high-value item is
    /// on sale cheap for <see cref="DealHours"/> hours. Times are the server's clock (Unix seconds, UTC days).
    /// </summary>
    public static class PartsGarage
    {
        public const int Slots = 6;
        public static int RefreshHours { get; internal set; } = 6;
        public static int DealHours { get; internal set; } = 4;
        public static float DealDiscount { get; internal set; } = 0.45f;

        public static long Period(long nowUnix) => nowUnix / (RefreshHours * 3600L);
        public static long NextRefresh(long nowUnix) => (Period(nowUnix) + 1) * RefreshHours * 3600L;

        static DetRandom Rng(long key, uint salt) => new DetRandom((uint)(key * 2654435761L) ^ salt * 0x9E3779B9u ^ 0x5bd1e995u);

        /// <summary>The stock for a period. Offer ids name the period and the shelf, so each can be bought once.</summary>
        public static List<Offer> Stock(long period)
        {
            var rng = Rng(period, 7u);
            var list = new List<Offer>();
            var parts = PartCatalogue.All;
            var addOns = new List<AddOnDef>();
            foreach (var t in new[] { Tier.Common, Tier.Uncommon }) addOns.AddRange(GameData.AllAddOns(t));
            for (int shelf = 0; shelf < Slots; shelf++)
            {
                var o = new Offer { Id = $"g{period}_{shelf}" };
                if (shelf < 4 || rng.NextFloat() < 0.5f)
                {
                    float roll = rng.NextFloat();
                    var tier = roll < 0.45f ? Tier.Common : roll < 0.8f ? Tier.Uncommon : roll < 0.97f ? Tier.Rare : Tier.Epic;
                    var pool = new List<PartDef>();
                    foreach (var p in parts) if (p.Tier == tier) pool.Add(p);
                    var d = pool[rng.Range(0, pool.Count)];
                    o.Kind = ItemKind.Part; o.DefId = d.Id; o.Level = rng.Range(0, 3);
                    o.Colour = Paint(ref rng);
                    o.Price = ItemValue.Part(d, o.Level, 0f);
                }
                else
                {
                    var d = addOns[rng.Range(0, addOns.Count)];
                    o.Kind = ItemKind.AddOn; o.DefId = d.Id; o.Level = rng.Range(0, 2);
                    o.Price = ItemValue.AddOn(d, o.Level);
                }
                o.FullPrice = o.Price;
                list.Add(o);
            }
            return list;
        }

        public static List<Offer> StockAt(long nowUnix) => Stock(Period(nowUnix));

        /// <summary>When a day's deal starts (Unix seconds): a different hour every day.</summary>
        public static long DealStart(long day) => day * 86400L + Rng(day, 31u).Range(0, 24 - DealHours) * 3600L;

        /// <summary>The day's deal: an Epic part, a Rare or Epic add-on, or a Rare or Epic robot, well under its value.</summary>
        public static Offer Deal(long day)
        {
            var rng = Rng(day, 53u);
            var o = new Offer { Id = $"deal{day}" };
            float roll = rng.NextFloat();
            if (roll < 0.5f)
            {
                var pool = new List<PartDef>();
                foreach (var p in PartCatalogue.All) if (p.Tier == Tier.Epic) pool.Add(p);
                var d = pool[rng.Range(0, pool.Count)];
                o.Kind = ItemKind.Part; o.DefId = d.Id; o.Level = rng.Range(2, 5); o.Colour = Paint(ref rng);
                o.FullPrice = ItemValue.Part(d, o.Level, 0f);
            }
            else if (roll < 0.85f)
            {
                var pool = new List<AddOnDef>(GameData.AllAddOns(Tier.Rare));
                pool.AddRange(GameData.AllAddOns(Tier.Epic));
                var d = pool[rng.Range(0, pool.Count)];
                o.Kind = ItemKind.AddOn; o.DefId = d.Id; o.Level = rng.Range(0, 3);
                o.FullPrice = ItemValue.AddOn(d, o.Level);
            }
            else
            {
                var pool = new List<RobotDef>();
                foreach (var r in GameData.Robots) if (r.Tier >= Tier.Rare) pool.Add(r);
                var d = pool[rng.Range(0, pool.Count)];
                o.Kind = ItemKind.Robot; o.DefId = d.Id;
                o.FullPrice = ShopCatalogue.RobotPrice(d);
            }
            o.Price = (long)MathF.Round(o.FullPrice * (1f - DealDiscount));
            return o;
        }

        /// <summary>The deal on sale now, or null between deals.</summary>
        public static Offer DealAt(long nowUnix)
        {
            long day = nowUnix / 86400L;
            long start = DealStart(day);
            return nowUnix >= start && nowUnix < start + DealHours * 3600L ? Deal(day) : null;
        }

        /// <summary>Paint colours parts come in.</summary>
        internal static readonly uint[] Paints = { 0x8A9099FF, 0xC0392BFF, 0x2E86DEFF, 0xF1C40FFF, 0x27AE60FF, 0xE67E22FF, 0x1C1F24FF, 0xD9D9D9FF, 0x8E44ADFF };

        static uint Paint(ref DetRandom rng) => Paints[rng.Range(0, Paints.Length)];
    }

    /// <summary>One item on the community market.</summary>
    [Serializable]
    public sealed class Listing
    {
        public string Id;
        public string SellerId;
        public string SellerName;
        public ItemKind Kind;
        public PartInstance Part;
        public AddOnInstance AddOn;
        public RobotInstance Robot;
        /// <summary>A robot is sold with the parts in it.</summary>
        public List<PartInstance> RobotParts = new List<PartInstance>();
        public long Price;
        public long ListedUnix;

        public PartInstance RobotPart(string id) => RobotParts.Find(p => p.InstanceId == id);
    }

    /// <summary>
    /// The community market's rules (players sell parts, add-ons and robots to each other for coins, new or used, worn
    /// or not). It runs on the server: the item leaves the seller's inventory when listed and the coins move only when
    /// someone buys it. Coins only, never Special Cash: nothing bought with real money changes hands between players.
    /// </summary>
    public static class Market
    {
        /// <summary>The market keeps this share of every sale.</summary>
        public static float Fee { get; internal set; } = 0.1f;
        public static int MaxListings { get; internal set; } = 8;
        public static int ListingHours { get; internal set; } = 72;
        /// <summary>Asking prices must stay within these shares of the item's value.</summary>
        public const float MinPriceShare = 0.25f, MaxPriceShare = 4f;

        /// <summary>New: never fought and not worn. Everything else is used.</summary>
        public static bool IsNew(Listing l) => l.Kind switch
        {
            ItemKind.Part => !l.Part.Used && l.Part.Wear <= 0.005f,
            ItemKind.AddOn => !l.AddOn.Used,
            _ => !l.Robot.Used && l.Robot.Condition >= 0.999f && l.RobotParts.TrueForAll(p => !p.Used && p.Wear <= 0.005f),
        };

        public static long Value(Listing l) => l.Kind switch
        {
            ItemKind.Part => ItemValue.Part(l.Part),
            ItemKind.AddOn => ItemValue.AddOn(l.AddOn.Def, l.AddOn.Level),
            _ => ItemValue.Robot(l.Robot, l.RobotPart),
        };

        public static long MinPrice(long value) => Math.Max(10, (long)MathF.Floor(value * MinPriceShare));
        public static long MaxPrice(long value) => Math.Max(MinPrice(value), (long)MathF.Ceiling(value * MaxPriceShare));

        public static long Payout(long price) => price - (long)MathF.Ceiling(price * Fee);

        public static bool Expired(Listing l, long nowUnix) => nowUnix >= l.ListedUnix + ListingHours * 3600L;

        public enum Check { Ok, BadPrice, TooManyListings, Fitted, Locked, Starter, Selected, InRepair, LastRobot, NotOwned, NoRoom, NotEnoughCoins, OwnListing, Gone }

        /// <summary>Whether an asking price is allowed for the item.</summary>
        public static Check PriceCheck(Listing l, long price) =>
            price >= MinPrice(Value(l)) && price <= MaxPrice(Value(l)) ? Check.Ok : Check.BadPrice;

        /// <summary>What a buyer needs: coins, and room for it (a robot needs no inventory room; its parts go in it).</summary>
        public static Check CanBuy(Listing l, string buyerId, long coins, int freeSlots)
        {
            if (l.SellerId == buyerId) return Check.OwnListing;
            if (coins < l.Price) return Check.NotEnoughCoins;
            if (l.Kind != ItemKind.Robot && freeSlots < 1) return Check.NoRoom;
            return Check.Ok;
        }

        /// <summary>
        /// Robots fit any part made for them; parts and add-ons list the robots they fit. For a weapon add-on that is
        /// every robot strong enough to carry its class.
        /// </summary>
        public static List<RobotDef> FitsOn(ItemKind kind, string defId)
        {
            var list = new List<RobotDef>();
            if (kind == ItemKind.Part) return PartCatalogue.ById(defId).Compatible();
            if (kind == ItemKind.AddOn)
            {
                var d = GameData.AddOnById(defId);
                foreach (var r in GameData.Robots) if (r.CanMount(d)) list.Add(r);
                return list;
            }
            list.Add(GameData.Robot(defId));
            return list;
        }
    }

    /// <summary>
    /// DEVELOPMENT STAND-IN for other players until the online market exists (Phase 5): what other players have on
    /// sale (a fresh batch every few hours, worn and new, fairly priced or not), and buyers for the player's own
    /// listings (a fair price sells within hours, a greedy one may never sell). The server replaces all of this.
    /// </summary>
    public static class MarketStandIn
    {
        public const int BatchHours = 3, BatchSize = 18;

        static readonly string[] First = { "Rust", "Bolt", "Gear", "Spark", "Torque", "Piston", "Grind", "Weld", "Rivet", "Crank", "Sprocket", "Clamp", "Axle", "Scrap", "Flux" };
        static readonly string[] Last = { "Queen", "Baron", "Bucket", "Jaw", "Fist", "Wolf", "Head", "Smith", "Rider", "Hound", "Maker", "King", "Wrench", "Biter" };

        static DetRandom Rng(long key, uint salt) => new DetRandom((uint)(key * 2246822519L) ^ salt * 0x85EBCA6Bu ^ 0x27d4eb2fu);

        /// <summary>Other players' listings for the batch running at <paramref name="nowUnix"/>.</summary>
        public static List<Listing> Listings(long nowUnix)
        {
            long batch = nowUnix / (BatchHours * 3600L);
            var rng = Rng(batch, 3u);
            var list = new List<Listing>();
            var addOns = new List<AddOnDef>();
            foreach (var t in new[] { Tier.Common, Tier.Uncommon, Tier.Rare, Tier.Epic }) addOns.AddRange(GameData.AllAddOns(t));
            var robots = new List<RobotDef>(GameData.Robots);
            for (int i = 0; i < BatchSize; i++)
            {
                var l = new Listing
                {
                    Id = $"m{batch}_{i}", SellerId = $"npc{rng.Range(0, 100000)}",
                    SellerName = $"{First[rng.Range(0, First.Length)]}{Last[rng.Range(0, Last.Length)]}#{rng.Range(1000, 10000)}",
                    ListedUnix = batch * BatchHours * 3600L - rng.Range(0, 48) * 3600L,
                };
                bool used = rng.NextFloat() < 0.6f;
                float roll = rng.NextFloat();
                if (roll < 0.6f)
                {
                    var d = PartCatalogue.All[rng.Range(0, PartCatalogue.All.Count)];
                    l.Kind = ItemKind.Part;
                    l.Part = new PartInstance { InstanceId = l.Id + "_p", DefId = d.Id, Level = rng.Range(0, 4), Wear = used ? rng.Range(0.05f, 0.95f) : 0f, Used = used, Colour = PartsGarage.Paints[rng.Range(0, PartsGarage.Paints.Length)] };
                }
                else if (roll < 0.88f)
                {
                    var d = addOns[rng.Range(0, addOns.Count)];
                    l.Kind = ItemKind.AddOn;
                    l.AddOn = new AddOnInstance { InstanceId = l.Id + "_a", DefId = d.Id, Level = rng.Range(0, 4), Used = used };
                }
                else
                {
                    var d = robots[rng.Range(0, robots.Count)];
                    l.Kind = ItemKind.Robot;
                    l.Robot = new RobotInstance { InstanceId = l.Id + "_r", DefId = d.Id, Level = rng.Range(0, 4), Condition = used ? rng.Range(0.3f, 1f) : 1f, Used = used };
                    for (int s = 0; s < PartDef.Count; s++)
                    {
                        var p = new PartInstance { InstanceId = $"{l.Id}_p{s}", DefId = PartCatalogue.Stock(d, (PartSlot)s).Id, Wear = used ? rng.Range(0f, 0.8f) : 0f, Used = used };
                        l.RobotParts.Add(p);
                        l.Robot.PartIds[s] = p.InstanceId;
                    }
                }
                l.Price = (long)MathF.Round(Market.Value(l) * rng.Range(0.7f, 1.5f));
                l.Price = Math.Clamp(l.Price, Market.MinPrice(Market.Value(l)), Market.MaxPrice(Market.Value(l)));
                list.Add(l);
            }
            return list;
        }

        /// <summary>
        /// Whether someone has bought the player's listing by <paramref name="nowUnix"/>. At its value it sells in about
        /// four hours on average; every 10% above that roughly doubles the wait, and cheaper sells faster.
        /// </summary>
        public static bool SoldBy(Listing l, long nowUnix, out long soldUnix)
        {
            soldUnix = 0;
            float ratio = (float)l.Price / Math.Max(1, Market.Value(l));
            float meanHours = 4f * MathF.Pow(2f, (ratio - 1f) * 10f);
            long hours = (Math.Min(nowUnix, l.ListedUnix + Market.ListingHours * 3600L) - l.ListedUnix) / 3600L;
            uint seed = 2166136261u;
            foreach (char c in l.Id) seed = (seed ^ c) * 16777619u;
            for (long h = 0; h < hours; h++)
            {
                var rng = Rng(h, seed);
                if (rng.NextFloat() < 1f - MathF.Exp(-1f / meanHours)) { soldUnix = l.ListedUnix + (h + 1) * 3600L; return true; }
            }
            return false;
        }
    }
}
