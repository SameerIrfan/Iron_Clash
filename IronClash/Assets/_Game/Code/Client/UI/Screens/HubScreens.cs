using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Numerics;
using IronClash.Core.Progression;
using IronClash.Core.Social;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IronClash.Client.UI.Screens
{
    /// <summary>Small helpers the hub screens share.</summary>
    static class Hub
    {
        public static string CurrencyIcon(Currency c) => "Currency_" + c switch
        {
            Currency.Coins => "coins",
            Currency.SpecialCash => "special-cash",
            Currency.MetalScraps => "metal-scraps",
            Currency.PowerCells => "power-cells",
            Currency.GearComponents => "gear-components",
            _ => "weapon-cores",
        };

        public static string CurrencyName(Currency c) => L.T("currency." + c.ToString().ToLowerInvariant());

        public static string Time(int seconds) => seconds >= 3600 ? $"{seconds / 3600}h {seconds % 3600 / 60:00}m" : $"{seconds / 60}:{seconds % 60:00}";

        public static Text Title(RectTransform parent, string key, params object[] args)
        {
            var t = UiKit.Label("Title", parent, key, 50, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(60f, -125f), new Vector2(1200f, 70f), args);
            t.fontStyle = FontStyle.Bold;
            return t;
        }

        public static void Tabs(RectTransform parent, string[] keys, int selected, Action<int> pick, Vector2 at)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                int idx = i;
                var img = UiKit.Img("Tab" + i, parent, i == selected ? "Slice_tab-selected" : "Slice_tab", new Vector2(0f, 1f), at + new Vector2(i * 300f, 0f), new Vector2(285f, 84f), raycast: true);
                img.gameObject.AddComponent<Button>().onClick.AddListener(() => pick(idx));
                var l = UiKit.Label("Text", img.rectTransform, keys[i], 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(285f, 84f));
                l.color = i == selected ? UiKit.Hazard : UiKit.TextColour;
            }
        }

        /// <summary>A clickable card from the kit's tab art.</summary>
        public static Image Card(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool selected, Action onClick)
        {
            var img = UiKit.Img(name, parent, selected ? "Slice_tab-selected" : "Slice_tab", anchor, pos, size, raycast: onClick != null);
            if (onClick != null) img.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            return img;
        }

        public static Text Small(RectTransform parent, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box, Color colour, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UiKit.Label("T", parent, null, size, align, anchor, pos, box);
            t.text = text;
            t.color = colour;
            return t;
        }

        public static void Clear(RectTransform root)
        {
            foreach (Transform c in root) Object.Destroy(c.gameObject);
        }
    }

    // ------------------------------------------------------------------------------------------ Workshop

    /// <summary>
    /// Repairs (GDD 7, MVP-Specs section 6): every damaged robot, its repair cost and time, the running repairs with a
    /// countdown, Special Cash speed-ups and the free starter bay. Rewarded-ad speed-ups arrive with ads (Phase 8).
    /// </summary>
    public sealed class WorkshopScreen : UiScreen
    {
        public override string Background => "Bg_garage";
        float _refresh;

        public override void Build()
        {
            Hub.Clear(Root);
            LocalPlayer.CollectRepairs();
            Hub.Title(Root, "nav.workshop");
            var note = UiKit.Label("Bays", Root, "workshop.bays", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -200f), new Vector2(1700f, 40f), LocalPlayer.Data.WorkshopSlots);
            note.color = UiKit.Muted;

            var robots = LocalPlayer.Data.Robots.Where(r => r.Condition < 0.999f || LocalPlayer.InRepair(r)).ToList();
            if (robots.Count == 0)
            {
                var p = UiKit.Panel("Empty", Root, Centre, new Vector2(0f, -40f), new Vector2(1000f, 300f)).rectTransform;
                UiKit.Label("Text", p, "workshop.all_good", 32, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(900f, 240f));
                return;
            }
            for (int i = 0; i < robots.Count && i < 6; i++) Row(robots[i], i);
        }

        void Row(RobotInstance r, int i)
        {
            var p = UiKit.Panel("Row" + i, Root, TopLeft, new Vector2(60f + (i % 2) * 910f, -260f - (i / 2) * 280f), new Vector2(880f, 260f)).rectTransform;
            UiKit.Img("Pic", p, Art.Robot(r.Def, "red"), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(200f, 190f));
            var n = UiKit.Label("Name", p, null, 34, TextAnchor.MiddleLeft, TopLeft, new Vector2(230f, -22f), new Vector2(620f, 46f));
            n.text = r.Def.Name;
            n.fontStyle = FontStyle.Bold;
            var state = IronClash.Core.Progression.Condition.StateOf(r.Condition);
            var c = UiKit.Label("Cond", p, "workshop.condition", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(230f, -70f), new Vector2(620f, 36f),
                Mathf.RoundToInt(r.Condition * 100f), L.T("condition." + state.ToString().ToLowerInvariant()));
            c.color = state == ConditionState.Critical ? new Color(1f, 0.45f, 0.38f) : UiKit.Muted;

            var job = LocalPlayer.RepairOf(r);
            if (job == null)
            {
                long cost = Repair.CoinCost(r);
                int secs = Repair.DurationSeconds(r);
                var info = UiKit.Label("Info", p, r.IsStarter ? "workshop.starter_free" : "workshop.repair_info", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(230f, -110f), new Vector2(620f, 34f), cost.ToString("N0"), Hub.Time(secs));
                info.color = UiKit.Muted;
                UiKit.MakeButton("Repair", p, "workshop.repair", () => Start(r), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(300f, 76f), "Icon_wrench", primary: true);
            }
            else
            {
                int left = job.RemainingSeconds(LocalPlayer.Now);
                var t = UiKit.Label("Time", p, "workshop.time_left", 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(230f, -110f), new Vector2(620f, 40f), Hub.Time(left));
                t.color = UiKit.Hazard;
                long cash = Repair.SpeedUpCashCost(left);
                var b = UiKit.MakeButton("SpeedUp", p, null, () => SpeedUp(r), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(320f, 76f), "Currency_special-cash");
                b.GetComponentInChildren<Text>().text = L.T("workshop.speed_up", cash);
                var ad = UiKit.MakeButton("Ad", p, "workshop.watch_ad", null, new Vector2(1f, 0f), new Vector2(-360f, 16f), new Vector2(260f, 76f));
                UiKit.SetEnabled(ad, false);
            }
        }

        void Start(RobotInstance r)
        {
            var result = LocalPlayer.StartRepair(r);
            Router.Toast(L.T("workshop.result." + result.ToString().ToLowerInvariant()));
            Build();
        }

        void SpeedUp(RobotInstance r)
        {
            Router.Toast(LocalPlayer.SpeedUp(r) ? L.T("workshop.repaired", r.Def.Name) : L.T("workshop.need_cash"));
            Build();
        }

        public override void Tick()
        {
            _refresh -= Time.deltaTime;
            if (_refresh > 0f || LocalPlayer.Data.Repairs.Count == 0) return;
            _refresh = 1f;
            Build(); // countdowns, and robots finishing
        }
    }

    // ------------------------------------------------------------------------------------------ Inventory

    public sealed class InventoryScreen : UiScreen
    {
        public override string Background => "Bg_garage";
        static int _tab;
        static readonly string[] TabKeys = { "inventory.robots", "inventory.addons", "inventory.materials" };

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.inventory");
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; Build(); }, new Vector2(60f, -200f));
            if (_tab == 0) Robots();
            else if (_tab == 1) AddOns();
            else Materials();
        }

        void Robots()
        {
            var list = LocalPlayer.Data.Robots;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                bool sel = r.InstanceId == LocalPlayer.SelectedRobot.InstanceId;
                var card = Hub.Card(Root, "R" + i, TopLeft, new Vector2(60f + (i % 4) * 450f, -310f - (i / 4) * 330f), new Vector2(430f, 310f), sel, () =>
                {
                    LocalPlayer.Select(r);
                    Router.Push(new GarageScreen());
                }).rectTransform;
                UiKit.Img("Pic", card, Art.Robot(r.Def, "red"), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(240f, 210f));
                UiKit.Img("Tier", card, Art.Rarity(r.Def.Tier), TopLeft, new Vector2(12f, -12f), new Vector2(70f, 70f));
                Hub.Small(card, r.Def.Name, 28, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(410f, 40f), sel ? UiKit.Hazard : UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, L.T("inventory.robot_line", r.Level + 1, Mathf.RoundToInt(r.Condition * 100f)), 22, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(410f, 34f), UiKit.Muted);
            }
        }

        void AddOns()
        {
            // One card per item and tier, with how many copies you own
            var groups = LocalPlayer.Data.AddOns.GroupBy(a => a.DefId).OrderBy(g => g.Key).ToList();
            for (int i = 0; i < groups.Count && i < 16; i++)
            {
                var g = groups[i];
                var d = g.First().Def;
                var card = Hub.Card(Root, "A" + i, TopLeft, new Vector2(60f + (i % 6) * 300f, -310f - (i / 6) * 290f), new Vector2(285f, 270f), false, () => Detail(d)).rectTransform;
                string pic = Art.AddOn(d);
                if (pic != null) UiKit.Img("Pic", card, pic, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(160f, 150f));
                else Hub.Small(card, L.T("garage.kind_shield"), 30, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(260f, 60f), new Color(0.62f, 0.78f, 1f));
                UiKit.Img("Tier", card, Art.Rarity(d.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(56f, 56f));
                Hub.Small(card, d.Name, 24, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(270f, 36f), UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, L.T("inventory.owned", g.Count(), Art.TierName(d.Tier)), 20, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(270f, 30f), UiKit.Muted);
            }
        }

        void Detail(AddOnDef d)
        {
            string text = d.Kind == AddOnKind.Weapon
                ? L.T("inventory.weapon_detail", d.Name, Art.TierName(d.Tier), d.Weapon.Damage.ToString("0"), d.Weapon.Mode == DamageMode.Burst ? L.T("inventory.per_hit") : L.T("inventory.per_second"), d.Weapon.Range.ToString("0.0"))
                : L.T("inventory.shield_detail", d.Name, Art.TierName(d.Tier), d.Shield.Absorb.ToString("P0"), d.Shield.Health.ToString("N0"));
            Router.Toast(text);
        }

        void Materials()
        {
            var all = (Currency[])Enum.GetValues(typeof(Currency));
            for (int i = 0; i < all.Length; i++)
            {
                var c = all[i];
                var card = Hub.Card(Root, "M" + i, TopLeft, new Vector2(60f + (i % 3) * 600f, -310f - (i / 3) * 290f), new Vector2(580f, 270f), false, null).rectTransform;
                UiKit.Img("Icon", card, Hub.CurrencyIcon(c), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(170f, 170f));
                Hub.Small(card, Hub.CurrencyName(c), 30, TopLeft, new Vector2(210f, -30f), new Vector2(360f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                Hub.Small(card, LocalPlayer.Balance(c).ToString("N0"), 44, TopLeft, new Vector2(210f, -80f), new Vector2(360f, 60f), UiKit.Hazard, TextAnchor.MiddleLeft);
                Hub.Small(card, L.T("currency." + c.ToString().ToLowerInvariant() + ".use"), 20, TopLeft, new Vector2(210f, -150f), new Vector2(350f, 90f), UiKit.Muted, TextAnchor.UpperLeft);
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Crafting

    /// <summary>Fusion (MVP-Specs section 9): two identical add-ons and the cost in, one of the next tier out, after a confirmation.</summary>
    public sealed class CraftingScreen : UiScreen
    {
        public override string Background => "Bg_garage";
        static string _selected;

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.crafting");
            var data = LocalPlayer.Data;
            // Stacks of identical items with at least two copies that are not fitted
            var fusable = data.AddOns.GroupBy(a => a.DefId)
                .Select(g => (def: g.Key, free: g.Where(a => !data.Robots.Any(r => r.AddOnIds != null && r.AddOnIds.Contains(a.InstanceId))).ToList()))
                .Where(x => x.free.Count >= 2 && GameData.AddOnById(x.def).Tier < Tier.Mythic).ToList();
            if (fusable.Count == 0)
            {
                var p = UiKit.Panel("Empty", Root, Centre, new Vector2(0f, -40f), new Vector2(1100f, 360f)).rectTransform;
                UiKit.Label("Text", p, "crafting.none", 30, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 40f), new Vector2(1000f, 200f));
                UiKit.MakeButton("Shop", p, "nav.shop", () => Router.Push(new ShopScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(320f, 90f), "Icon_shop");
                return;
            }
            if (_selected == null || !fusable.Any(f => f.def == _selected)) _selected = fusable[0].def;
            for (int i = 0; i < fusable.Count && i < 8; i++)
            {
                var f = fusable[i];
                var d = GameData.AddOnById(f.def);
                var card = Hub.Card(Root, "F" + i, TopLeft, new Vector2(60f, -210f - i * 104f), new Vector2(560f, 96f), f.def == _selected, () => { _selected = f.def; Build(); }).rectTransform;
                UiKit.Img("Tier", card, Art.Rarity(d.Tier), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(70f, 70f));
                Hub.Small(card, L.T("crafting.stack", d.Name, f.free.Count), 26, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(440f, 80f), UiKit.TextColour, TextAnchor.MiddleLeft);
            }

            var pick = fusable.First(f => f.def == _selected);
            var from = GameData.AddOnById(pick.def);
            var to = GameData.AddOnById(Fusion.ResultId(pick.def));
            var cost = Fusion.Cost(from.Tier);
            var panel = UiKit.Panel("Recipe", Root, TopRight, new Vector2(-60f, -210f), new Vector2(1120f, 700f)).rectTransform;
            Hub.Small(panel, L.T("crafting.in"), 26, TopLeft, new Vector2(50f, -40f), new Vector2(500f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Item(panel, from, new Vector2(50f, -90f), 2);
            Hub.Small(panel, "→", 120, TopLeft, new Vector2(430f, -150f), new Vector2(200f, 160f), UiKit.Hazard);
            Hub.Small(panel, L.T("crafting.out"), 26, TopLeft, new Vector2(660f, -40f), new Vector2(400f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Item(panel, to, new Vector2(660f, -90f), 1);
            string costLine = string.Join("   ", cost.Select(c => $"{c.Value:N0} {Hub.CurrencyName(c.Key)}"));
            Hub.Small(panel, L.T("crafting.cost", costLine), 28, TopLeft, new Vector2(50f, -430f), new Vector2(1020f, 50f), UiKit.TextColour, TextAnchor.MiddleLeft);
            string gain = from.Kind == AddOnKind.Weapon
                ? L.T("crafting.gain_weapon", from.Weapon.Damage.ToString("0"), to.Weapon.Damage.ToString("0"))
                : L.T("crafting.gain_shield", from.Shield.Health.ToString("N0"), to.Shield.Health.ToString("N0"));
            Hub.Small(panel, gain, 26, TopLeft, new Vector2(50f, -480f), new Vector2(1020f, 50f), UiKit.Hazard, TextAnchor.MiddleLeft);
            UiKit.MakeButton("Fuse", panel, "crafting.fuse", () => Confirm(pick.free[0], pick.free[1], from, to), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(460f, 110f), "Icon_upgrade", primary: true);
        }

        static void Item(RectTransform parent, AddOnDef d, Vector2 pos, int count)
        {
            var card = UiKit.Img("Item", parent, "Slice_tab", TopLeft, pos, new Vector2(360f, 300f)).rectTransform;
            string pic = Art.AddOn(d);
            if (pic != null) UiKit.Img("Pic", card, pic, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(190f, 180f));
            UiKit.Img("Tier", card, Art.Rarity(d.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(64f, 64f));
            Hub.Small(card, (count > 1 ? count + " × " : "") + d.Name, 26, new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(340f, 40f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            Hub.Small(card, Art.TierName(d.Tier), 22, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(340f, 34f), UiKit.Hazard);
        }

        void Confirm(AddOnInstance a, AddOnInstance b, AddOnDef from, AddOnDef to)
        {
            Router.Confirm(L.T("crafting.confirm", from.Name, Art.TierName(from.Tier), Art.TierName(to.Tier)), "crafting.fuse", () =>
            {
                var made = LocalPlayer.Fuse(a, b, out string reason);
                Router.Toast(made != null ? L.T("crafting.made", made.Def.Name, Art.TierName(made.Def.Tier)) : reason);
                Build();
            });
        }
    }

    // ------------------------------------------------------------------------------------------ Shop

    /// <summary>
    /// Shop (GDD 17): today's featured offers (rotating daily), add-on copies, materials and Special Cash packs.
    /// Real-money packs need Google Play Billing (Phase 8), so they show but cannot be bought yet.
    /// </summary>
    public sealed class ShopScreen : UiScreen
    {
        public override string Background => "Bg_shop";
        static int _tab;
        static readonly string[] TabKeys = { "shop.featured", "shop.addons", "shop.materials", "shop.cash" };

        sealed class Offer
        {
            public string NameKey, Name, Picture;
            public Currency Price;
            public long Cost;
            public Action Give;
            public bool RealMoney;
            public string Badge;
        }

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.shop");
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; Build(); }, new Vector2(60f, -200f));
            var offers = _tab switch { 0 => Featured(), 1 => AddOnOffers(), 2 => MaterialOffers(), _ => CashOffers() };
            for (int i = 0; i < offers.Count; i++) Card(offers[i], i);
            if (_tab == 0)
                Hub.Small(Root, L.T("shop.rotates"), 24, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 40f), UiKit.Muted);
        }

        static long AddOnPrice(AddOnDef d) => d.Kind == AddOnKind.Shield ? 500 : d.Weapon.Class == WeaponClass.Heavy ? 800 : 600;

        static Offer AddOnOffer(AddOnDef d, float discount = 0f) => new Offer
        {
            Name = d.Name, Picture = Art.AddOn(d), Price = Currency.Coins,
            Cost = (long)Mathf.Round(AddOnPrice(d) * (1f - discount)),
            Give = () => LocalPlayer.GiveAddOn(d.Id),
            Badge = discount > 0f ? L.T("shop.off", Mathf.RoundToInt(discount * 100f)) : null,
        };

        /// <summary>Three offers picked by the UTC day, so everyone sees the same ones and they change daily.</summary>
        static List<Offer> Featured()
        {
            var rng = new DetRandom((uint)(DailyRewards.Day(LocalPlayer.Now) * 2654435761u + 17));
            var pool = GameData.AllAddOns().ToList();
            var list = new List<Offer>();
            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int k = (int)(rng.NextFloat() * pool.Count);
                list.Add(AddOnOffer(pool[k], 0.25f));
                pool.RemoveAt(k);
            }
            return list;
        }

        static List<Offer> AddOnOffers() => GameData.AllAddOns().Select(d => AddOnOffer(d)).ToList();

        static List<Offer> MaterialOffers() => new List<Offer>
        {
            Material(Currency.MetalScraps, 20, 300),
            Material(Currency.PowerCells, 5, 400),
            Material(Currency.GearComponents, 3, 600),
            Material(Currency.WeaponCores, 1, 800),
        };

        static Offer Material(Currency c, long amount, long coins) => new Offer
        {
            Name = $"{amount} {Hub.CurrencyName(c)}", Picture = Hub.CurrencyIcon(c), Price = Currency.Coins, Cost = coins,
            Give = () => LocalPlayer.Grant(c, amount),
        };

        static List<Offer> CashOffers() => new List<Offer>
        {
            new Offer { Name = "80 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true },
            new Offer { Name = "450 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true, Badge = L.T("shop.popular") },
            new Offer { Name = "1,000 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true },
        };

        void Card(Offer o, int i)
        {
            var card = UiKit.Panel("Offer" + i, Root, TopLeft, new Vector2(60f + (i % 4) * 450f, -310f - (i / 4) * 360f), new Vector2(430f, 340f)).rectTransform;
            if (o.Picture != null) UiKit.Img("Pic", card, o.Picture, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(180f, 160f));
            else Hub.Small(card, L.T("garage.kind_shield"), 30, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(400f, 60f), new Color(0.62f, 0.78f, 1f));
            if (o.Badge != null) Hub.Small(card, o.Badge, 22, TopRight, new Vector2(-16f, -14f), new Vector2(160f, 34f), UiKit.Hazard, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            Hub.Small(card, o.Name, 26, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(410f, 40f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            if (o.RealMoney)
            {
                var b = UiKit.MakeButton("Buy", card, "shop.billing_pending", null, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(390f, 84f));
                UiKit.SetEnabled(b, false);
                return;
            }
            var buy = UiKit.MakeButton("Buy", card, null, () => Buy(o), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 84f), Hub.CurrencyIcon(o.Price), primary: true);
            buy.GetComponentInChildren<Text>().text = o.Cost.ToString("N0");
        }

        void Buy(Offer o)
        {
            Router.Confirm(L.T("shop.confirm", o.Name, o.Cost.ToString("N0"), Hub.CurrencyName(o.Price)), "shop.buy", () =>
            {
                bool ok = LocalPlayer.Buy(o.Price, o.Cost, o.Give);
                Router.Toast(ok ? L.T("shop.bought", o.Name) : L.T("shop.cannot_afford"));
                Build();
            });
        }
    }

    // ------------------------------------------------------------------------------------------ Daily rewards

    /// <summary>The 7-day login calendar and the free daily spin, with its odds shown (GDD 14). Rewarded ads arrive in Phase 8.</summary>
    public sealed class DailyRewardsScreen : UiScreen
    {
        public override string Background => "Bg_title";
        int _spinTarget = -1;
        float _spinAge;
        Image[] _segments;

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.daily");
            var login = LocalPlayer.Data.Login;
            long now = LocalPlayer.Now;
            bool canClaim = DailyRewards.CanClaim(login, now);
            int next = DailyRewards.NextDay(login, now);

            // Calendar
            for (int i = 0; i < DailyRewards.Calendar.Count; i++)
            {
                var r = DailyRewards.Calendar[i];
                int day = i + 1;
                bool claimed = canClaim ? day < next : day <= next;
                bool today = canClaim && day == next;
                var card = Hub.Card(Root, "Day" + day, TopLeft, new Vector2(60f + i * 258f, -210f), new Vector2(244f, 300f), today, null).rectTransform;
                Hub.Small(card, L.T("daily.day", day), 24, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(230f, 34f), today ? UiKit.Hazard : UiKit.Muted);
                UiKit.Img("Icon", card, Hub.CurrencyIcon(r.Currency), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(130f, 130f)).color = claimed ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                Hub.Small(card, "×" + r.Amount, 32, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(230f, 44f), UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, claimed ? L.T("daily.claimed") : today ? L.T("daily.today") : "", 20, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(230f, 30f), claimed ? UiKit.Muted : UiKit.Hazard);
            }
            var claim = UiKit.MakeButton("Claim", Root, canClaim ? "daily.claim" : "daily.come_back", Claim, TopLeft, new Vector2(60f, -530f), new Vector2(460f, 110f), "Icon_trophy", primary: canClaim);
            if (!canClaim) UiKit.SetEnabled(claim, false);

            // Spin: the eight segments with their odds, a highlight runs and lands on the result
            var spin = UiKit.Panel("Spin", Root, TopRight, new Vector2(-60f, -530f), new Vector2(1180f, 470f)).rectTransform;
            Hub.Small(spin, L.T("daily.spin_title"), 32, TopLeft, new Vector2(40f, -24f), new Vector2(700f, 46f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            _segments = new Image[DailyRewards.Spin.Count];
            for (int i = 0; i < DailyRewards.Spin.Count; i++)
            {
                var (reward, weight) = DailyRewards.Spin[i];
                var seg = UiKit.Img("Seg" + i, spin, "Slice_tab", TopLeft, new Vector2(40f + (i % 4) * 278f, -90f - (i / 4) * 150f), new Vector2(262f, 140f));
                _segments[i] = seg;
                UiKit.Img("Icon", seg.rectTransform, Hub.CurrencyIcon(reward.Currency), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(96f, 96f));
                Hub.Small(seg.rectTransform, "×" + reward.Amount, 28, new Vector2(0f, 0.5f), new Vector2(116f, 16f), new Vector2(140f, 40f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                Hub.Small(seg.rectTransform, L.T("daily.odds", weight), 22, new Vector2(0f, 0.5f), new Vector2(116f, -22f), new Vector2(140f, 34f), UiKit.Muted, TextAnchor.MiddleLeft);
            }
            bool canSpin = DailyRewards.CanSpin(login, now);
            var sb = UiKit.MakeButton("SpinBtn", spin, canSpin ? "daily.spin" : "daily.spin_used", Spin, new Vector2(0f, 0f), new Vector2(40f, 26f), new Vector2(420f, 90f), primary: canSpin);
            if (!canSpin) UiKit.SetEnabled(sb, false);
            var ad = UiKit.MakeButton("Ad", spin, "daily.extra_spin_ad", null, new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(420f, 90f));
            UiKit.SetEnabled(ad, false);
        }

        void Claim()
        {
            if (LocalPlayer.ClaimLogin(out var r)) Router.Toast(L.T("daily.got", r.Amount, Hub.CurrencyName(r.Currency)));
            Build();
        }

        void Spin()
        {
            if (!LocalPlayer.FreeSpin(out int seg)) return;
            _spinTarget = seg;
            _spinAge = 0f;
        }

        public override void Tick()
        {
            if (_spinTarget < 0 || _segments == null) return;
            _spinAge += Time.deltaTime;
            // The highlight steps round, slowing down, for 2.4 s, then stops on the result
            const float duration = 2.4f;
            int n = _segments.Length;
            float t = Mathf.Clamp01(_spinAge / duration);
            int steps = 3 * n + _spinTarget;
            int at = Mathf.FloorToInt((1f - (1f - t) * (1f - t)) * steps) % n;
            for (int i = 0; i < n; i++) _segments[i].sprite = UiKit.LoadSprite(i == at ? "Slice_tab-selected" : "Slice_tab");
            if (t >= 1f)
            {
                var r = DailyRewards.Spin[_spinTarget].reward;
                Router.Toast(L.T("daily.got", r.Amount, Hub.CurrencyName(r.Currency)));
                _spinTarget = -1;
                Build();
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Friends

    /// <summary>
    /// Friends (owner requirement): your tag to share, add by tag, Facebook friends, and play with a friend by room code.
    /// The rules are built and tested in Core; sending and receiving waits for the live accounts and servers (Phase 5).
    /// </summary>
    public sealed class FriendsScreen : UiScreen
    {
        public override string Background => "Bg_title";
        InputField _input;

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.friends");
            var you = UiKit.Panel("You", Root, TopLeft, new Vector2(60f, -210f), new Vector2(820f, 300f)).rectTransform;
            Hub.Small(you, L.T("friends.your_tag"), 26, TopLeft, new Vector2(40f, -30f), new Vector2(740f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Hub.Small(you, LocalPlayer.Tag, 54, TopLeft, new Vector2(40f, -80f), new Vector2(740f, 80f), UiKit.Hazard, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(you, L.T("friends.share"), 22, TopLeft, new Vector2(40f, -180f), new Vector2(740f, 80f), UiKit.Muted, TextAnchor.UpperLeft);

            var add = UiKit.Panel("Add", Root, TopLeft, new Vector2(60f, -530f), new Vector2(820f, 330f)).rectTransform;
            Hub.Small(add, L.T("friends.add_title"), 30, TopLeft, new Vector2(40f, -30f), new Vector2(740f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            var box = UiKit.Img("Field", add, "Slice_tab-selected", TopLeft, new Vector2(40f, -90f), new Vector2(740f, 96f), raycast: true);
            _input = box.gameObject.AddComponent<InputField>();
            var text = UiKit.Label("Text", box.rectTransform, null, 34, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(690f, 80f));
            var ph = UiKit.Label("Placeholder", box.rectTransform, "friends.tag_placeholder", 30, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(690f, 80f));
            ph.color = UiKit.Muted;
            _input.textComponent = text;
            _input.placeholder = ph;
            _input.characterLimit = PlayerTag.MaxNameLength + 5;
            UiKit.MakeButton("Send", add, "friends.send", Send, TopLeft, new Vector2(40f, -210f), new Vector2(360f, 90f), "Icon_friends", primary: true);
            var fb = UiKit.MakeButton("Facebook", add, "friends.facebook", null, TopLeft, new Vector2(420f, -210f), new Vector2(360f, 90f));
            UiKit.SetEnabled(fb, false);

            var list = UiKit.Panel("List", Root, TopRight, new Vector2(-60f, -210f), new Vector2(940f, 650f)).rectTransform;
            Hub.Small(list, L.T("friends.list_title", 0), 30, TopLeft, new Vector2(40f, -30f), new Vector2(860f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(list, L.T("friends.empty"), 26, Centre, new Vector2(0f, 40f), new Vector2(820f, 220f), UiKit.Muted);
            UiKit.MakeButton("Room", list, "friends.room_code", RoomCode, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(520f, 100f), "Icon_play");
        }

        void Send()
        {
            if (!PlayerTag.TryParse(_input.text, out var tag)) { Router.Toast(L.T("friends.bad_tag")); return; }
            Router.Toast(L.T("friends.pending_accounts", $"{tag.Name}#{tag.Discriminator:0000}"));
        }

        void RoomCode()
        {
            var rng = new DetRandom((uint)UnityEngine.Random.Range(1, int.MaxValue));
            Router.Toast(L.T("friends.room_pending", IronClash.Core.Social.RoomCode.Generate(ref rng)));
        }
    }

    // ------------------------------------------------------------------------------------------ Profile

    /// <summary>Profile (GDD 16): level and XP, battle record, collection and achievements, and linked accounts.</summary>
    public sealed class ProfileScreen : UiScreen
    {
        public override string Background => "Bg_title";

        public override void Build()
        {
            Hub.Clear(Root);
            var d = LocalPlayer.Data;
            var card = UiKit.Panel("Card", Root, TopLeft, new Vector2(60f, -130f), new Vector2(820f, 820f)).rectTransform;
            UiKit.Img("Avatar", card, "Avatar_avatar-red-spinner", new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(200f, 200f));
            UiKit.Img("Frame", card, "Avatar_avatar-frame", new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(200f, 200f));
            Hub.Small(card, LocalPlayer.Tag, 44, TopLeft, new Vector2(270f, -60f), new Vector2(520f, 60f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(card, L.T("profile.level_progress", d.Level, d.Xp, LocalPlayer.XpForNext(d.Level)), 26, TopLeft, new Vector2(270f, -130f), new Vector2(520f, 40f), UiKit.Hazard, TextAnchor.MiddleLeft);
            // XP bar from the energy bar art
            var bar = UiKit.Img("XpBar", card, null, TopLeft, new Vector2(270f, -185f), new Vector2(500f, 22f));
            bar.color = new Color(0f, 0f, 0f, 0.5f);
            var fill = UiKit.Img("XpFill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(500f * d.Xp / Mathf.Max(1, LocalPlayer.XpForNext(d.Level)), 22f));
            fill.color = UiKit.Hazard;

            int played = Mathf.Max(1, d.Matches);
            var stats = new (string, string)[]
            {
                (L.T("profile.matches"), d.Matches.ToString("N0")),
                (L.T("profile.wins"), d.Wins.ToString("N0")),
                (L.T("profile.losses"), d.Losses.ToString("N0")),
                (L.T("profile.draws"), d.Draws.ToString("N0")),
                (L.T("profile.win_rate"), d.Matches == 0 ? "–" : (d.Wins / (float)played).ToString("P0")),
                (L.T("profile.perfect"), d.PerfectFinishes.ToString("N0")),
                (L.T("profile.robots"), $"{d.Robots.Count} / {GameData.Robots.Count}"),
                (L.T("profile.addons"), d.AddOns.Count.ToString("N0")),
            };
            for (int i = 0; i < stats.Length; i++)
            {
                Hub.Small(card, stats[i].Item1, 26, TopLeft, new Vector2(40f, -280f - i * 58f), new Vector2(420f, 50f), UiKit.Muted, TextAnchor.MiddleLeft);
                Hub.Small(card, stats[i].Item2, 30, TopLeft, new Vector2(460f, -280f - i * 58f), new Vector2(320f, 50f), UiKit.TextColour, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            }

            var ach = UiKit.Panel("Achievements", Root, TopRight, new Vector2(-60f, -130f), new Vector2(940f, 600f)).rectTransform;
            Hub.Small(ach, L.T("profile.achievements"), 32, TopLeft, new Vector2(40f, -30f), new Vector2(860f, 46f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            var list = new (string key, bool done)[]
            {
                ("ach.first_fight", d.TutorialDone),
                ("ach.first_win", d.Wins >= 1),
                ("ach.ten_wins", d.Wins >= 10),
                ("ach.perfect", d.PerfectFinishes >= 1),
                ("ach.level5", d.Level >= 5),
                ("ach.full_roster", d.Robots.Count >= GameData.Robots.Count),
            };
            for (int i = 0; i < list.Length; i++)
            {
                var row = UiKit.Img("A" + i, ach, list[i].done ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(40f, -100f - i * 80f), new Vector2(860f, 70f)).rectTransform;
                UiKit.Img("Icon", row, "Icon_trophy", new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(56f, 56f)).color = list[i].done ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                Hub.Small(row, L.T(list[i].key), 26, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(620f, 60f), list[i].done ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleLeft);
                Hub.Small(row, list[i].done ? L.T("ach.done") : "", 22, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(160f, 60f), UiKit.Hazard, TextAnchor.MiddleRight);
            }
            var links = UiKit.Panel("Links", Root, TopRight, new Vector2(-60f, -750f), new Vector2(940f, 200f)).rectTransform;
            Hub.Small(links, L.T("profile.linked"), 28, TopLeft, new Vector2(40f, -26f), new Vector2(860f, 40f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(links, L.T("profile.linked_none"), 24, TopLeft, new Vector2(40f, -80f), new Vector2(860f, 90f), UiKit.Muted, TextAnchor.UpperLeft);
        }
    }
}
