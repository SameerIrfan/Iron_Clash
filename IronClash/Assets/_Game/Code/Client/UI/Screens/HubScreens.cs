using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Matchmaking;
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

        /// <summary>The currency's name for an amount: "1 Weapon Core", "3 Weapon Cores" (a language without a singular key keeps the plural).</summary>
        public static string CurrencyName(Currency c, long amount)
        {
            string one = "currency." + c.ToString().ToLowerInvariant() + ".one";
            return amount == 1 && L.Has(one) ? L.T(one) : CurrencyName(c);
        }

        /// <summary>What a daily mission asks, in words: "Deal 5,000 damage", "Win with Anvil".</summary>
        public static string MissionText(Mission m) => L.T("mission." + m.Kind.ToString().ToLowerInvariant(), m.Goal.ToString("N0"),
            GameData.Robots.FirstOrDefault(r => r.Id == m.RobotId)?.Name ?? "", Mathf.RoundToInt(DailyMissions.CleanWinHealth * 100f));

        /// <summary>What a weekly mission asks, in words: "Win 6 Gauntlet rounds", "Win with 3 different robots".</summary>
        public static string WeeklyText(WeeklyMission m) => L.T("weekly." + m.Kind.ToString().ToLowerInvariant(), m.Goal.ToString("N0"),
            Mathf.RoundToInt(DailyMissions.CleanWinHealth * 100f), WeeklyMissions.PodiumPlace);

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
                UiKit.Clickable(img, () => pick(idx));
                var l = UiKit.Label("Text", img.rectTransform, keys[i], 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(285f, 84f));
                l.color = i == selected ? UiKit.Hazard : UiKit.TextColour;
            }
        }

        /// <summary>A clickable card from the kit's tab art.</summary>
        public static Image Card(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, bool selected, Action onClick)
        {
            var img = UiKit.Img(name, parent, selected ? "Slice_tab-selected" : "Slice_tab", anchor, pos, size, raycast: onClick != null);
            if (onClick != null) UiKit.Clickable(img, onClick);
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
    /// countdown, Special Cash and ad speed-ups and the free starter bay.
    /// </summary>
    public sealed class WorkshopScreen : UiScreen
    {
        public override string Background => "Bg_workshop";
        float _refresh, _scroll;
        readonly List<(RobotInstance robot, Text time, Text price)> _running = new List<(RobotInstance, Text, Text)>();

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            _running.Clear();
            LocalPlayer.CollectRepairs();
            Hub.Title(Root, "nav.workshop");
            var note = UiKit.Label("Bays", Root, "workshop.bays", 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -200f), new Vector2(1700f, 40f), LocalPlayer.Data.WorkshopSlots);
            note.color = UiKit.Muted;

            var robots = LocalPlayer.Data.Robots.Where(r => AreaRepair.Needed(r, LocalPlayer.Part) != 0 || LocalPlayer.InRepair(r)).ToList();
            if (robots.Count == 0)
            {
                var p = UiKit.Panel("Empty", Root, Centre, new Vector2(0f, -40f), new Vector2(1000f, 300f)).rectTransform;
                UiKit.Label("Text", p, "workshop.all_good", 32, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(900f, 240f));
                return;
            }
            var list = UiKit.Scroll("List", Root, 40f, 250f, 1840f, 10f, (robots.Count + 1) / 2 * 400f, _scroll, y => _scroll = y);
            for (int i = 0; i < robots.Count; i++) Row(list, robots[i], i);
            GuideCard.Add(this, 820f);
        }

        void Row(RectTransform list, RobotInstance r, int i)
        {
            var p = UiKit.Panel("Row" + i, list, TopLeft, new Vector2(20f + (i % 2) * 910f, -10f - (i / 2) * 400f), new Vector2(880f, 380f)).rectTransform;
            UiKit.Img("Pic", p, Art.Robot(r.Def, "red"), TopLeft, new Vector2(16f, -20f), new Vector2(200f, 190f));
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
                int needed = AreaRepair.Needed(r, LocalPlayer.Part);
                if (!Picked.TryGetValue(r.InstanceId, out int areas)) areas = needed;
                areas &= needed;
                Picked[r.InstanceId] = areas;
                // One chip per area that needs work: its damage, price and time. Tap to leave it out of this repair.
                int chip = 0;
                for (int a = 0; a < AreaRepair.AreaCount; a++)
                {
                    var area = (RepairArea)a;
                    if ((needed & AreaRepair.Bit(area)) == 0) continue;
                    bool on = (areas & AreaRepair.Bit(area)) != 0;
                    float damage = area == RepairArea.Body ? 1f - r.Condition : LocalPlayer.PartIn(r, (PartSlot)(a - 1)).Wear;
                    var card = Hub.Card(p, "Area" + a, TopLeft, new Vector2(230f + chip * 128f, -110f), new Vector2(122f, 150f), on, () =>
                    {
                        Picked[r.InstanceId] = Picked[r.InstanceId] ^ AreaRepair.Bit(area);
                        Build();
                    }).rectTransform;
                    chip++;
                    var top = new Vector2(0.5f, 1f);
                    Hub.Small(card, L.T("repair_area." + area.ToString().ToLowerInvariant()), 18, top, new Vector2(0f, -8f), new Vector2(118f, 28f), on ? UiKit.Hazard : UiKit.Muted).fontStyle = FontStyle.Bold;
                    var hurt = Hub.Small(card, Mathf.RoundToInt(damage * 100f) + "%", 26, top, new Vector2(0f, -38f), new Vector2(118f, 34f), Items.WearColour(damage));
                    Art.IconBefore(hurt, area == RepairArea.Body ? "Icon_robots" : Items.AreaIcon((PartSlot)(a - 1)), 32f);
                    long c1 = AreaRepair.AreaCost(r, area, LocalPlayer.Part);
                    Hub.Small(card, c1 == 0 ? L.T("workshop.free") : c1.ToString("N0"), 19, top, new Vector2(0f, -76f), new Vector2(118f, 30f), UiKit.TextColour);
                    Hub.Small(card, Hub.Time(AreaRepair.AreaSeconds(r, area, LocalPlayer.Part)), 18, top, new Vector2(0f, -108f), new Vector2(118f, 30f), UiKit.Muted);
                }
                long cost = AreaRepair.Cost(r, areas, LocalPlayer.Part);
                int secs = AreaRepair.Seconds(r, areas, LocalPlayer.Part);
                var info = UiKit.Label("Info", p, areas == 0 ? "workshop.pick_areas" : r.IsStarter ? "workshop.starter_free" : "workshop.repair_info", 22, TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(20f, 40f), new Vector2(520f, 60f), cost.ToString("N0"), Hub.Time(secs));
                info.color = UiKit.Muted;
                var go = UiKit.MakeButton("Repair", p, "workshop.repair", () => Start(r, Picked[r.InstanceId]), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(300f, 76f), "Icon_wrench", primary: true);
                if (areas == 0) UiKit.SetEnabled(go, false);
                if (r.InstanceId == LocalPlayer.SelectedRobot.InstanceId) GuideMark.Add(go.transform, FirstStep.Repair);
            }
            else
            {
                int left = job.RemainingSeconds(LocalPlayer.Now);
                UiKit.Img("Clock", p, "Icon_repair-clock", TopLeft, new Vector2(230f, -106f), new Vector2(48f, 48f)).preserveAspect = true;
                var t = UiKit.Label("Time", p, "workshop.time_left", 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(288f, -110f), new Vector2(562f, 40f), Hub.Time(left));
                var what = Hub.Small(p, L.T("workshop.working_on", string.Join(", ", Enumerable.Range(0, AreaRepair.AreaCount).Where(a => (job.Areas & (1 << a)) != 0).Select(a => L.T("repair_area." + ((RepairArea)a).ToString().ToLowerInvariant())))),
                    22, TopLeft, new Vector2(230f, -156f), new Vector2(620f, 60f), UiKit.Muted, TextAnchor.UpperLeft);
                what.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.color = UiKit.Hazard;
                long cash = Repair.SpeedUpCashCost(left);
                var b = UiKit.MakeButton("SpeedUp", p, null, () => SpeedUp(r), new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(320f, 76f), "Icon_speed-up");
                var price = b.GetComponentInChildren<Text>();
                price.text = L.T("workshop.speed_up", cash);
                // What it costs in: the Special Cash note at the end of the button, with the words kept clear of it
                var words = price.rectTransform;
                words.offsetMax = new Vector2(words.offsetMax.x - 50f, words.offsetMax.y);
                price.resizeTextForBestFit = true;
                price.resizeTextMinSize = 18;
                price.resizeTextMaxSize = price.fontSize;
                UiKit.Img("Cash", b.GetComponent<RectTransform>(), "Currency_special-cash", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(40f, 40f)).preserveAspect = true;
                _running.Add((r, t, price));
                if (left >= AdRules.ShortestRepair)
                {
                    int cut = Repair.AdSpeedUpSeconds(job.DurationSeconds);
                    AdButton.Make(p, AdPrize.Repair, () => cut >= LocalPlayer.RepairOf(r)?.RemainingSeconds(LocalPlayer.Now) ? L.T("workshop.ad_finish") : L.T("workshop.ad_cut", cut / 60),
                        () => WatchAd(r), new Vector2(1f, 0f), new Vector2(-352f, 16f), new Vector2(320f, 76f));
                }
            }
        }

        /// <summary>The areas the player picked per robot (kept while the game runs; all areas that need work by default).</summary>
        static readonly Dictionary<string, int> Picked = new Dictionary<string, int>();

        void Start(RobotInstance r, int areas)
        {
            var result = LocalPlayer.StartRepair(r, areas);
            if (result == WorkshopResult.Ok) Picked.Remove(r.InstanceId);
            Router.Toast(L.T("workshop.result." + result.ToString().ToLowerInvariant()));
            Build();
        }

        void WatchAd(RobotInstance r) => Ads.Watch(AdPrize.Repair, () =>
        {
            int cut = LocalPlayer.AdRepair(r);
            return cut == 0 ? null : LocalPlayer.InRepair(r) ? L.T("workshop.ad_cut_done", cut / 60) : L.T("workshop.repaired", r.Def.Name);
        }, () => { if (Router.Current == this) Build(); });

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
            foreach (var (robot, time, price) in _running)
            {
                var job = LocalPlayer.RepairOf(robot);
                int left = job == null ? 0 : job.RemainingSeconds(LocalPlayer.Now);
                if (left <= 0) { Build(); return; } // finished
                time.text = L.T("workshop.time_left", Hub.Time(left));
                price.text = L.T("workshop.speed_up", Repair.SpeedUpCashCost(left));
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Inventory

    public sealed class InventoryScreen : UiScreen
    {
        public override string Background => "Bg_workshop";
        static int _tab;
        static readonly string[] TabKeys = { "inventory.robots", "inventory.parts", "inventory.addons", "inventory.materials" };
        GameObject _modal;

        /// <summary>The tab to open on next time (0 robots, 1 parts, 2 add-ons, 3 materials).</summary>
        public static void ShowTab(int tab) => _tab = tab;

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.inventory");
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; Build(); }, new Vector2(60f, -200f));
            Room();
            if (_tab == 0) Robots();
            else if (_tab == 1) Parts();
            else if (_tab == 2) AddOns();
            else Materials();
        }

        /// <summary>How full the inventory is, and buying more room with Special Cash.</summary>
        void Room()
        {
            int used = LocalPlayer.InventoryUsed, cap = LocalPlayer.InventoryCapacity;
            // On its own plate, clear of the button and of whatever the background shows behind it
            var plate = UiKit.Img("RoomPlate", Root, "Slice_tab", TopRight, new Vector2(-394f, -196f), new Vector2(264f, 76f)).rectTransform;
            var t = Hub.Small(plate, L.T("inventory.room", used, cap), 24, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(240f, 34f), used >= cap ? new Color(1f, 0.45f, 0.38f) : UiKit.TextColour, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            var bar = UiKit.Img("RoomBar", plate, null, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(228f, 12f));
            bar.color = new Color(0.12f, 0.13f, 0.15f);
            var fill = UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(228f * Mathf.Clamp01((float)used / cap), 12f));
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.color = used >= cap ? new Color(1f, 0.45f, 0.38f) : used >= cap * 0.85f ? UiKit.Hazard : new Color(0.55f, 0.85f, 0.45f);
            long cost = InventoryLimit.UpgradeCost(LocalPlayer.Data.InventoryUpgrades);
            var b = UiKit.MakeButton("MoreRoom", Root, null, () =>
            {
                Router.Confirm(L.T("inventory.upgrade_confirm", InventoryLimit.SlotsPerUpgrade, cost), "shop.buy", () =>
                {
                    string err = LocalPlayer.UpgradeInventory();
                    Router.Toast(err ?? L.T("inventory.upgraded", LocalPlayer.InventoryCapacity));
                    Build();
                });
            }, TopRight, new Vector2(-60f, -196f), new Vector2(320f, 76f), cost < 0 ? null : "Currency_special-cash");
            b.GetComponentInChildren<Text>().text = cost < 0 ? L.T("inventory.max_room") : L.T("inventory.more_room", InventoryLimit.SlotsPerUpgrade, cost);
            if (cost < 0) UiKit.SetEnabled(b, false);
        }

        /// <summary>Every part owned: loose ones first, then the ones fitted to robots.</summary>
        void Parts()
        {
            var data = LocalPlayer.Data;
            var parts = data.Parts.OrderBy(p => PartFitting.FittedTo(p.InstanceId, data.Robots) != null).ThenBy(p => p.Def.Slot).ThenByDescending(p => p.Def.Tier).ToList();
            var list = UiKit.Scroll("List", Root, 50f, 300f, 1830f, 10f, (parts.Count + 5) / 6 * 290f);
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var on = PartFitting.FittedTo(p.InstanceId, data.Robots);
                var card = Hub.Card(list, "P" + i, TopLeft, new Vector2(10f + (i % 6) * 300f, -10f - (i / 6) * 290f), new Vector2(285f, 270f), false, () =>
                {
                    if (_modal != null) Object.Destroy(_modal);
                    _modal = Items.Detail(Root, ItemKind.Part, p.DefId, p.Level, p.Wear, p.Colour, p.Used, null, panel =>
                    {
                        if (on != null)
                            UiKit.MakeButton("Robot", panel, null, () => { Object.Destroy(_modal); Router.Push(new PartsScreen(on)); }, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(420f, 90f), "Icon_robots", primary: true)
                                .GetComponentInChildren<Text>().text = L.T("inventory.open_robot", on.Def.Name);
                        else
                            UiKit.MakeButton("Sell", panel, "inventory.sell", () => { Object.Destroy(_modal); MarketScreen.ShowTab(2); Router.Push(new MarketScreen()); }, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 90f), "Icon_shop");
                    });
                }).rectTransform;
                Items.PartPicture(card, p.Def, p.Colour, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(130f, 130f));
                UiKit.Img("Tier", card, Art.Rarity(p.Def.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(56f, 56f));
                Hub.Small(card, p.Def.Name, 22, new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(270f, 34f), UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, L.T("detail.level") + " " + (p.Level + 1) + "  ·  " + Items.WearText(p.Wear), 18, new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(270f, 30f), Items.WearColour(p.Wear));
                Hub.Small(card, on != null ? L.T("inventory.fitted_to", on.Def.Name) : L.T("inventory.loose"), 18, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(270f, 30f), on != null ? UiKit.Muted : UiKit.Hazard);
            }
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
            var list = UiKit.Scroll("List", Root, 50f, 300f, 1830f, 10f, (groups.Count + 5) / 6 * 290f);
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                var d = g.First().Def;
                var card = Hub.Card(list, "A" + i, TopLeft, new Vector2(10f + (i % 6) * 300f, -10f - (i / 6) * 290f), new Vector2(285f, 270f), false, () => Detail(d)).rectTransform;
                string pic = Art.AddOn(d);
                if (pic != null) UiKit.Img("Pic", card, pic, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(160f, 150f));
                else Hub.Small(card, L.T("garage.kind_shield"), 30, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(260f, 60f), new Color(0.62f, 0.78f, 1f));
                UiKit.Img("Tier", card, Art.Rarity(d.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(56f, 56f));
                if (d.Kind == AddOnKind.Weapon && Art.TraitIcon(d.Weapon) != null)
                    UiKit.Img("Trait", card, Art.TraitIcon(d.Weapon), TopRight, new Vector2(-10f, -10f), new Vector2(56f, 56f)).preserveAspect = true;
                Hub.Small(card, d.Name, 24, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(270f, 36f), UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, L.T(d.Tier >= Tier.Mythic ? "inventory.owned_max" : "inventory.owned", g.Count(), Art.TierName(d.Tier)), 20, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(270f, 30f), UiKit.Muted);
            }
        }

        void Detail(AddOnDef d)
        {
            string text = d.Kind == AddOnKind.Weapon
                ? L.T("inventory.weapon_detail", d.Name, Art.TierName(d.Tier), d.Weapon.Damage.ToString("0"), d.Weapon.Mode == DamageMode.Burst ? L.T("inventory.per_hit") : L.T("inventory.per_second"), d.Weapon.Range.ToString("0.0#"), Mathf.RoundToInt(IronClash.Core.Combat.SimConstants.AddOnWeaponDamage * 100f),
                    WeaponTraits.Rule(d.Weapon, IronClash.Core.Combat.SimConstants.AddOnWeaponDamage))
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
        public override string Background => "Bg_workshop";
        const Tier Top = Tier.Mythic;
        string _selected;
        float _scroll;

        /// <summary>One kind of add-on at one tier: the copies that are not fitted to a robot, and what can be done with them.</summary>
        sealed class Stack
        {
            public AddOnDef Def;
            public List<AddOnInstance> Free;
            public bool Max => Def.Tier >= Top;
            public bool Ready => !Max && Free.Count >= 2;
            /// <summary>Ready to fuse first, then what still needs a copy, then what is finished.</summary>
            public int Order => Ready ? 0 : Max ? 2 : 1;
        }

        /// <summary>Back from the screen above it: what was bought there may have made a pair, which is then the one shown.</summary>
        public override void OnShown()
        {
            if (!Stacks().Any(x => x.Def.Id == _selected && x.Ready)) _selected = null;
            Build();
        }

        /// <summary>Opens an add-on's recipe (for autoplay's screen tour).</summary>
        public void ShowItem(string defId) { _selected = defId; Build(); }

        static List<Stack> Stacks()
        {
            var data = LocalPlayer.Data;
            return data.AddOns.GroupBy(a => a.DefId)
                .Select(g => new Stack { Def = GameData.AddOnById(g.Key), Free = g.Where(a => !data.Robots.Any(r => r.AddOnIds != null && r.AddOnIds.Contains(a.InstanceId))).ToList() })
                .OrderBy(x => x.Order).ThenBy(x => x.Def.Name).ThenBy(x => x.Def.Tier).ToList();
        }

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.crafting");
            // Everything owned is listed, so that what is finished (the highest tier) can be seen to be
            var stacks = Stacks();
            if (stacks.Count == 0)
            {
                var p = UiKit.Panel("Empty", Root, Centre, new Vector2(0f, -40f), new Vector2(1100f, 360f)).rectTransform;
                UiKit.Label("Text", p, "crafting.none", 30, TextAnchor.MiddleCenter, Centre, new Vector2(0f, 40f), new Vector2(1000f, 200f));
                UiKit.MakeButton("Shop", p, "nav.shop", () => Router.Push(new ShopScreen()), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(320f, 90f), "Icon_shop");
                return;
            }
            var pick = stacks.FirstOrDefault(x => x.Def.Id == _selected) ?? stacks[0];
            _selected = pick.Def.Id;
            var list = UiKit.Scroll("List", Root, 50f, 200f, 600f, 10f, stacks.Count * 112f + 10f, _scroll, y => _scroll = y);
            for (int i = 0; i < stacks.Count; i++)
            {
                var x = stacks[i];
                var card = Hub.Card(list, "F" + i, TopLeft, new Vector2(10f, -10f - i * 112f), new Vector2(560f, 104f), x == pick, () => { _selected = x.Def.Id; Build(); }).rectTransform;
                UiKit.Img("Tier", card, Art.Rarity(x.Def.Tier), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(70f, 70f));
                Hub.Small(card, x.Def.Name, 26, TopLeft, new Vector2(106f, -14f), new Vector2(430f, 38f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                string state = x.Max ? L.T("crafting.state_max") : x.Ready ? L.T("crafting.state_ready", x.Free.Count) : L.T("crafting.state_need", 2 - x.Free.Count);
                Hub.Small(card, Art.TierName(x.Def.Tier) + "  ·  " + state, 22, TopLeft, new Vector2(106f, -54f), new Vector2(430f, 34f), x.Max ? MaxColour : x.Ready ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleLeft);
            }

            var from = pick.Def;
            var panel = UiKit.Panel("Recipe", Root, TopRight, new Vector2(-60f, -200f), new Vector2(1120f, 850f)).rectTransform;
            Ladder(panel, from.Tier);
            if (pick.Max)
            {
                Item(panel, from, new Vector2(50f, -290f), 1);
                Hub.Small(panel, L.T("crafting.max_title"), 40, TopLeft, new Vector2(450f, -300f), new Vector2(620f, 60f), MaxColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                Hub.Small(panel, L.T("crafting.max_text", from.Name, Art.TierName(Top)), 28, TopLeft, new Vector2(450f, -370f), new Vector2(620f, 120f), UiKit.TextColour, TextAnchor.UpperLeft);
                Hub.Small(panel, from.Kind == AddOnKind.Weapon ? L.T("crafting.max_weapon", from.Weapon.Damage.ToString("0")) : L.T("crafting.max_shield", from.Shield.Health.ToString("N0")),
                    26, TopLeft, new Vector2(450f, -520f), new Vector2(620f, 50f), UiKit.Hazard, TextAnchor.MiddleLeft);
                return;
            }
            var to = GameData.AddOnById(Fusion.ResultId(from.Id));
            var cost = Fusion.Cost(from.Tier);
            Hub.Small(panel, L.T("crafting.in"), 26, TopLeft, new Vector2(50f, -222f), new Vector2(500f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Item(panel, from, new Vector2(50f, -266f), 2);
            Hub.Small(panel, "→", 120, TopLeft, new Vector2(460f, -330f), new Vector2(200f, 160f), UiKit.Hazard);
            Hub.Small(panel, L.T("crafting.out"), 26, TopLeft, new Vector2(710f, -222f), new Vector2(360f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Item(panel, to, new Vector2(710f, -266f), 1);
            string costLine = string.Join("   ", cost.Select(c => $"{c.Value:N0} {Hub.CurrencyName(c.Key, c.Value)}"));
            Hub.Small(panel, L.T("crafting.cost", costLine), 28, TopLeft, new Vector2(50f, -586f), new Vector2(1020f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft);
            string gain = from.Kind == AddOnKind.Weapon
                ? L.T("crafting.gain_weapon", from.Weapon.Damage.ToString("0"), to.Weapon.Damage.ToString("0"))
                : L.T("crafting.gain_shield", from.Shield.Health.ToString("N0"), to.Shield.Health.ToString("N0"));
            Hub.Small(panel, gain, 26, TopLeft, new Vector2(50f, -632f), new Vector2(1020f, 44f), UiKit.Hazard, TextAnchor.MiddleLeft);
            if (pick.Ready)
            {
                UiKit.MakeButton("Fuse", panel, "crafting.fuse", () => Confirm(pick.Free[0], pick.Free[1], from, to), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(460f, 110f), "Icon_upgrade", primary: true);
                return;
            }
            // One copy short: say what is missing, and where the first tier is sold
            var need = Hub.Small(panel, L.T("crafting.need", Art.TierName(from.Tier), from.Name, pick.Free.Count), 26, new Vector2(0f, 0f), new Vector2(50f, 36f), new Vector2(660f, 110f), UiKit.Muted, TextAnchor.MiddleLeft);
            need.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.MakeButton("Shop", panel, "nav.shop", () => Router.Push(new ShopScreen()), new Vector2(1f, 0f), new Vector2(-50f, 42f), new Vector2(320f, 96f), "Icon_shop");
        }

        static readonly Color MaxColour = new Color(1f, 0.45f, 0.72f); // the Mythic badge's pink

        /// <summary>Every tier from the lowest to the highest: where this add-on is, where the next fusion takes it, and which is the last.</summary>
        static void Ladder(RectTransform panel, Tier at)
        {
            Hub.Small(panel, L.T("crafting.ladder"), 24, TopLeft, new Vector2(50f, -26f), new Vector2(1020f, 34f), UiKit.Muted, TextAnchor.MiddleLeft);
            int count = (int)Top + 1;
            const float step = 172f, left = 44f;
            for (int i = 0; i < count; i++)
            {
                var t = (Tier)i;
                bool here = t == at, next = i == (int)at + 1;
                var box = UiKit.Rect("Tier" + i, panel, TopLeft, new Vector2(left + i * step, -62f), new Vector2(step, 146f));
                if (here)
                {
                    var plate = UiKit.Img("Here", box, "Slice_tab-selected", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(128f, 152f));
                    plate.raycastTarget = false;
                }
                var badge = UiKit.Img("Badge", box, Art.Rarity(t), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(66f, 66f));
                bool ahead = i > (int)at + 1;
                if (ahead) badge.color = new Color(1f, 1f, 1f, 0.5f);
                Hub.Small(box, Art.TierName(t), 22, new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(step, 30f), here ? UiKit.Hazard : ahead ? UiKit.Muted : UiKit.TextColour).fontStyle = FontStyle.Bold;
                string tag = t == Top ? L.T("crafting.ladder_max") : here ? L.T("crafting.ladder_here") : next ? L.T("crafting.ladder_next") : null;
                if (tag != null) Hub.Small(box, tag, 20, new Vector2(0.5f, 1f), new Vector2(0f, -102f), new Vector2(step, 28f), t == Top ? MaxColour : here ? UiKit.Hazard : UiKit.TextColour);
            }
            // Over the boxes, so that the highlighted one does not cover the arrow leading to it
            for (int i = 0; i < count - 1; i++)
                Hub.Small(panel, "→", 34, TopLeft, new Vector2(left + (i + 1) * step - 21f, -82f), new Vector2(42f, 46f), i < (int)at ? UiKit.TextColour : i == (int)at ? UiKit.Hazard : UiKit.Muted);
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
                Router.Toast(made == null ? reason : L.T(made.Def.Tier >= Top ? "crafting.made_max" : "crafting.made", made.Def.Name, Art.TierName(made.Def.Tier)));
                if (made != null) _selected = made.DefId; // what was made, with its place on the ladder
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
        static readonly string[] TabKeys = { "shop.featured", "shop.robots", "shop.addons", "shop.materials", "shop.cash" };
        public const int RobotsTab = 1;

        /// <summary>The robot whose details are open (robots tab), or null.</summary>
        string _detail;
        GameObject _detailPanel;

        public ShopScreen(int tab = 0, string robotDetail = null) { _tab = tab; _detail = robotDetail; }

        sealed class Offer
        {
            public string Name, Picture;
            public Currency Price;
            public long Cost;
            public Action Give;
            public bool RealMoney, Owned;
            /// <summary>Takes a place in the inventory (add-ons): refused when it is full.</summary>
            public bool NeedsRoom;
            public string Badge;
            /// <summary>A robot offer: its def id (the card opens its details).</summary>
            public string RobotId;
        }

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.shop");
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; Build(); }, new Vector2(60f, -200f));
            var offers = _tab switch { 0 => Featured(), RobotsTab => RobotOffers(), 2 => AddOnOffers(), 3 => MaterialOffers(), _ => CashOffers() };
            for (int i = 0; i < offers.Count; i++) Card(offers[i], i);
            if (_tab == 0 && Ads.Available) SuppliesCard(offers.Count);
            if (_tab == 0)
                Hub.Small(Root, L.T("shop.rotates"), 24, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 40f), UiKit.Muted);
            if (_tab == RobotsTab)
                Hub.Small(Root, L.T("shop.robots_hint"), 24, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1400f, 40f), UiKit.TextColour);
            _detailPanel = null;
            if (_tab == RobotsTab && _detail != null && GameData.Robots.Any(r => r.Id == _detail)) ShowDetail(_detail);
        }

        /// <summary>Opens a robot's details (for autoplay's screen tour).</summary>
        public void ShowRobot(string id) { _tab = RobotsTab; _detail = id; Build(); }

        /// <summary>
        /// A robot's details before buying: its numbers beside the selected robot's (new at level 1 against yours as it is),
        /// what it fights with and how far it upgrades, and a free test drive.
        /// </summary>
        void ShowDetail(string id)
        {
            if (_detailPanel != null) Object.Destroy(_detailPanel);
            var def = GameData.Robot(id);
            var mine = LocalPlayer.SelectedRobot;
            var dim = UiKit.Img("Detail", Root, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            _detailPanel = dim.gameObject;
            void Close() { _detail = null; Object.Destroy(_detailPanel); _detailPanel = null; }
            UiKit.Clickable(dim, Close, press: false);
            var p = UiKit.Panel("Panel", dim.rectTransform, Centre, new Vector2(0f, -20f), new Vector2(1500f, 840f)).rectTransform;
            p.GetComponent<Image>().raycastTarget = true; // taps on the panel stay on it
            var title = Hub.Small(p, def.Name, 46, TopLeft, new Vector2(50f, -30f), new Vector2(900f, 64f), UiKit.TextColour, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Hub.Small(p, Art.TierName(def.Tier) + "  ·  " + L.T("archetype." + def.Archetype.ToString().ToLowerInvariant()), 26, TopLeft, new Vector2(50f, -94f),
                new Vector2(900f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.IconButton("Close", p, "Icon_close", Close, TopRight, new Vector2(-30f, -24f), new Vector2(90f, 90f));
            var pic = UiKit.Img("Pic", p, Art.Robot(def, "red"), TopLeft, new Vector2(40f, -150f), new Vector2(480f, 440f));
            pic.preserveAspect = true;

            // The numbers, side by side
            var a = Upgrades.EffectiveStats(def, 0);
            var b = Upgrades.EffectiveStats(mine.Def, mine.Level);
            float x0 = 560f, x1 = 860f, x2 = 1170f;
            Hub.Small(p, L.T("shop.compare.new", 1), 24, TopLeft, new Vector2(x1, -150f), new Vector2(290f, 40f), UiKit.Hazard, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            Hub.Small(p, L.T("shop.compare.yours", mine.Def.Name, mine.Level + 1), 24, TopLeft, new Vector2(x2, -150f), new Vector2(290f, 40f), UiKit.Muted, TextAnchor.MiddleRight);
            var rows = new List<(string key, string theirs, string yours, float delta)>
            {
                ("stat.health", a.Health.ToString("N0"), b.Health.ToString("N0"), a.Health - b.Health),
                ("stat.armour", a.Armour.ToString("0"), b.Armour.ToString("0"), a.Armour - b.Armour),
                ("stat.speed", a.Speed.ToString("0.0") + " m/s", b.Speed.ToString("0.0") + " m/s", (a.Speed - b.Speed) * 10f),
                ("stat.strength", a.Strength.ToString("0"), b.Strength.ToString("0"), a.Strength - b.Strength),
                ("shop.compare.stability", a.Stability.ToString("0"), b.Stability.ToString("0"), a.Stability - b.Stability),
                ("shop.compare.carries", L.T("garage.class_" + a.WeaponCapacity.ToString().ToLowerInvariant()), L.T("garage.class_" + b.WeaponCapacity.ToString().ToLowerInvariant()),
                    (int)a.WeaponCapacity - (int)b.WeaponCapacity),
                ("shop.compare.weapon", GameData.BaseWeapon(def).Name, GameData.BaseWeapon(mine.Def).Name, 0f),
                ("shop.compare.max_level", (Upgrades.MaxLevel(def.Tier) + 1).ToString(), (Upgrades.MaxLevel(mine.Def.Tier) + 1).ToString(), Upgrades.MaxLevel(def.Tier) - Upgrades.MaxLevel(mine.Def.Tier)),
                ("shop.compare.power", PowerRating.Of(new RobotInstance { DefId = def.Id }).ToString("N0"), PowerRating.Of(mine).ToString("N0"),
                    PowerRating.Of(new RobotInstance { DefId = def.Id }) - PowerRating.Of(mine)),
            };
            var better = new Color(0.49f, 0.85f, 0.49f);
            var worse = new Color(1f, 0.45f, 0.38f);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = -200f - i * 48f;
                var r = rows[i];
                if (i % 2 == 0) UiKit.Img("Band" + i, p, null, TopLeft, new Vector2(x0 - 10f, y), new Vector2(x2 + 300f - x0, 46f)).color = new Color(1f, 1f, 1f, 0.04f);
                Hub.Small(p, L.T(r.key), 24, TopLeft, new Vector2(x0, y), new Vector2(300f, 46f), UiKit.Muted, TextAnchor.MiddleLeft);
                var t = Hub.Small(p, r.theirs, 26, TopLeft, new Vector2(x1, y), new Vector2(290f, 46f),
                    r.delta > 0.01f ? better : r.delta < -0.01f ? worse : UiKit.TextColour, TextAnchor.MiddleRight);
                t.fontStyle = FontStyle.Bold;
                Hub.Small(p, r.yours, 26, TopLeft, new Vector2(x2, y), new Vector2(290f, 46f), UiKit.TextColour, TextAnchor.MiddleRight);
            }
            Hub.Small(p, L.T("shop.compare.note"), 22, TopLeft, new Vector2(x0, -640f), new Vector2(900f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);

            // Try it, then buy it
            UiKit.MakeButton("TestDrive", p, "shop.test_drive", () => GameFlow.Instance.Versus(GameFlow.Instance.TestDriveSetup(def), IronClash.Core.Economy.MatchMode.Practice),
                new Vector2(0f, 0f), new Vector2(40f, 36f), new Vector2(460f, 110f), "Icon_play");
            Hub.Small(p, L.T("shop.test_drive_note"), 22, new Vector2(0f, 0f), new Vector2(520f, 36f), new Vector2(520f, 110f), UiKit.Muted, TextAnchor.MiddleLeft);
            var offer = RobotOffers().First(o => o.RobotId == id);
            if (offer.Owned)
            {
                var owned = UiKit.MakeButton("Buy", p, "shop.owned", null, new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(360f, 110f));
                UiKit.SetEnabled(owned, false);
            }
            else
            {
                var buy = UiKit.MakeButton("Buy", p, null, () => Buy(offer), new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(360f, 110f), Hub.CurrencyIcon(offer.Price), primary: true);
                buy.GetComponentInChildren<Text>().text = offer.Cost.ToString("N0");
            }
        }

        static Offer AddOnOffer(AddOnDef d, float discount = 0f) => new Offer
        {
            Name = d.Name, Picture = Art.AddOn(d), Price = Currency.Coins,
            Cost = (long)Mathf.Round(ShopCatalogue.AddOnPrice(d) * (1f - discount)),
            Give = () => LocalPlayer.GiveAddOn(d.Id),
            NeedsRoom = true,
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
                list.Add(AddOnOffer(pool[k], ShopCatalogue.FeaturedDiscount));
                pool.RemoveAt(k);
            }
            return list;
        }

        static List<Offer> AddOnOffers() => GameData.AllAddOns().Select(d => AddOnOffer(d)).ToList();

        /// <summary>Every robot, cheapest first, with the ones the player has marked.</summary>
        static List<Offer> RobotOffers() => GameData.Robots.OrderBy(ShopCatalogue.RobotPrice).Select(r => new Offer
        {
            Name = r.Name, Picture = Art.Robot(r, "red"), Price = Currency.Coins, Cost = ShopCatalogue.RobotPrice(r),
            Give = () => LocalPlayer.GiveRobot(r.Id), Badge = Art.TierName(r.Tier), Owned = LocalPlayer.Owns(r.Id), RobotId = r.Id,
        }).ToList();

        static List<Offer> MaterialOffers() => ShopCatalogue.Materials.Select(m => Material(m.material, m.amount, m.coins)).ToList();

        static Offer Material(Currency c, long amount, long coins) => new Offer
        {
            Name = $"{amount} {Hub.CurrencyName(c)}", Picture = Hub.CurrencyIcon(c), Price = Currency.Coins, Cost = coins,
            Give = () => LocalPlayer.Grant(c, amount, "shop"),
        };

        static List<Offer> CashOffers() => new List<Offer>
        {
            new Offer { Name = "80 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true },
            new Offer { Name = "450 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true, Badge = L.T("shop.popular") },
            new Offer { Name = "1,000 " + Hub.CurrencyName(Currency.SpecialCash), Picture = "Currency_special-cash", RealMoney = true },
        };

        /// <summary>The day's supplies, beside the featured offers: free for an ad, and always what the card shows.</summary>
        void SuppliesCard(int i)
        {
            var card = UiKit.Panel("Supplies", Root, TopLeft, new Vector2(60f + (i % 4) * 450f, -310f - (i / 4) * 360f), new Vector2(430f, 340f)).rectTransform;
            var r = LocalPlayer.NextSupplies;
            int left = LocalPlayer.AdsLeft(AdPrize.Supplies);
            UiKit.Img("Pic", card, Hub.CurrencyIcon(r.Currency), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(180f, 160f)).preserveAspect = true;
            if (left > 0) Hub.Small(card, L.T("shop.supplies_left", left), 22, TopRight, new Vector2(-34f, -22f), new Vector2(120f, 34f), UiKit.Hazard, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            Hub.Small(card, L.T("shop.supplies", r.Amount, Hub.CurrencyName(r.Currency, r.Amount)), 26, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(410f, 40f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            AdButton.Make(card, AdPrize.Supplies, () => L.T("shop.supplies_ad"), () => Ads.Watch(AdPrize.Supplies,
                () => LocalPlayer.AdSupplies(out var got) ? L.T("daily.got", got.Amount, Hub.CurrencyName(got.Currency, got.Amount)) : null,
                () => { if (Router.Current == this) Build(); }), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(390f, 84f));
        }

        void Card(Offer o, int i)
        {
            var card = UiKit.Panel("Offer" + i, Root, TopLeft, new Vector2(60f + (i % 4) * 450f, -310f - (i / 4) * 360f), new Vector2(430f, 340f)).rectTransform;
            if (o.RobotId != null)
            {
                // A robot: the card opens its details, numbers and test drive
                string id = o.RobotId;
                var bg = card.GetComponent<Image>();
                bg.raycastTarget = true;
                UiKit.Clickable(bg, () => { _detail = id; ShowDetail(id); });
                UiKit.IconButton("Info", card, "Icon_info", () => { _detail = id; ShowDetail(id); }, TopLeft, new Vector2(12f, -12f), new Vector2(64f, 64f));
            }
            if (o.Picture != null) UiKit.Img("Pic", card, o.Picture, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(180f, 160f));
            else Hub.Small(card, L.T("garage.kind_shield"), 30, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(400f, 60f), new Color(0.62f, 0.78f, 1f));
            if (o.Badge != null) Hub.Small(card, o.Badge, 22, TopRight, new Vector2(-34f, -22f), new Vector2(160f, 34f), UiKit.Hazard, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            Hub.Small(card, o.Name, 26, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(410f, 40f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            if (o.RealMoney || o.Owned)
            {
                var b = UiKit.MakeButton("Buy", card, o.Owned ? "shop.owned" : "shop.billing_pending", null, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(390f, 84f));
                UiKit.SetEnabled(b, false);
                return;
            }
            var buy = UiKit.MakeButton("Buy", card, null, () => Buy(o), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(300f, 84f), Hub.CurrencyIcon(o.Price), primary: true);
            buy.GetComponentInChildren<Text>().text = o.Cost.ToString("N0");
        }

        void Buy(Offer o)
        {
            if (o.NeedsRoom && LocalPlayer.FreeSlots <= 0) { Router.Toast(L.T("inventory.full")); return; }
            Router.Confirm(L.T("shop.confirm", o.Name, o.Cost.ToString("N0"), Hub.CurrencyName(o.Price)), "shop.buy", () =>
            {
                bool ok = LocalPlayer.Buy(o.Price, o.Cost, o.Give);
                Router.Toast(ok ? L.T("shop.bought", o.Name) : L.T("shop.cannot_afford"));
                Build();
            });
        }
    }

    // ------------------------------------------------------------------------------------------ Daily rewards

    /// <summary>The 7-day login calendar and the free daily spin, with its odds shown (GDD 14); more spins for ads.</summary>
    public sealed class DailyRewardsScreen : UiScreen
    {
        public override string Background => "Bg_crew";
        int _spinTarget = -1;
        float _spinAge;
        Image[] _segments;
        Text _newIn;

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
            var spin = UiKit.Panel("Spin", Root, TopRight, new Vector2(-60f, -530f), new Vector2(1180f, 500f)).rectTransform; // room for the buttons under the prizes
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
            AdButton.Make(spin, AdPrize.Spin, () => L.T("daily.ad_spin", LocalPlayer.AdsLeft(AdPrize.Spin)), AdSpin, new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(460f, 90f),
                () => _spinTarget >= 0 ? L.T("daily.spinning") : DailyRewards.CanSpin(LocalPlayer.Data.Login, LocalPlayer.Now) ? L.T("daily.free_first") : null);
            Missions();
        }

        /// <summary>Which missions the panel shows: today's, or this week's.</summary>
        static bool _weekly;
        /// <summary>The tab the panel was built with (the countdown follows it).</summary>
        bool _shownWeekly;
        public static void ShowWeekly(bool on) => _weekly = on;

        /// <summary>
        /// The missions under the calendar, today's or this week's (two tabs): what each asks, how far it has got and what it
        /// pays, the bonus for all three and when new ones come.
        /// </summary>
        void Missions()
        {
            var mp = UiKit.Panel("Missions", Root, TopLeft, new Vector2(60f, -660f), new Vector2(580f, 370f)).rectTransform;
            MissionTab(mp, "TabToday", "missions.tab_today", false, 20f);
            MissionTab(mp, "TabWeek", "weekly.title", true, 182f);
            _newIn = Hub.Small(mp, "", 20, TopRight, new Vector2(-26f, -18f), new Vector2(200f, 44f), UiKit.Muted, TextAnchor.MiddleRight);
            _shownWeekly = _weekly;
            if (_weekly) { WeeklyRows(mp); NewIn(); return; }
            var state = LocalPlayer.Missions;
            for (int i = 0; i < state.Today.Count; i++)
            {
                var m = state.Today[i];
                var row = UiKit.Img("Mission" + i, mp, m.Done ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(20f, -70f - i * 84f), new Vector2(540f, 78f)).rectTransform;
                Hub.Small(row, Hub.MissionText(m), 22, new Vector2(0f, 0.5f), new Vector2(18f, 13f), new Vector2(380f, 36f), UiKit.TextColour, TextAnchor.MiddleLeft);
                Hub.Small(row, m.Done ? L.T("ach.done") : $"{m.Progress:N0} / {m.Goal:N0}", 19, new Vector2(0f, 0.5f), new Vector2(18f, -18f), new Vector2(130f, 28f), m.Done ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleLeft);
                var bar = UiKit.Img("Bar", row, null, new Vector2(0f, 0.5f), new Vector2(156f, -18f), new Vector2(220f, 8f));
                bar.color = new Color(0f, 0f, 0f, 0.5f);
                UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(220f * m.Progress / Mathf.Max(1, m.Goal), 8f)).color = UiKit.Hazard;
                var reward = DailyMissions.RewardFor(m.Level);
                UiKit.Img("Pay", row, Hub.CurrencyIcon(reward.Currency), new Vector2(1f, 0.5f), new Vector2(-92f, 0f), new Vector2(52f, 52f)).color = m.Done ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                Hub.Small(row, "+" + reward.Amount.ToString("N0"), 24, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(76f, 40f), m.Done ? UiKit.Muted : UiKit.TextColour, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            }
            var all = DailyMissions.AllDoneReward;
            UiKit.Img("AllPay", mp, Hub.CurrencyIcon(all.Currency), TopLeft, new Vector2(24f, -322f), new Vector2(40f, 40f)).color = state.AllPaid ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
            Hub.Small(mp, state.AllPaid ? L.T("missions.all_done") : L.T("missions.all", all.Amount.ToString("N0"), Hub.CurrencyName(all.Currency, all.Amount)), 20, TopLeft,
                new Vector2(72f, -322f), new Vector2(490f, 40f), state.AllPaid ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleLeft);
            NewIn();
        }

        void MissionTab(RectTransform mp, string name, string key, bool weekly, float x)
        {
            bool on = _weekly == weekly;
            var tab = UiKit.Img(name, mp, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(x, -12f), new Vector2(156f, 54f), raycast: true);
            tab.pixelsPerUnitMultiplier = 1.6f;
            var t = Hub.Small(tab.rectTransform, L.T(key), 22, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(140f, 40f), on ? UiKit.Hazard : UiKit.TextColour);
            t.fontStyle = FontStyle.Bold;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 16;
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            // How many of the other tab's missions are done, so progress there is never out of sight
            if (!on)
            {
                int done = weekly ? LocalPlayer.Weekly.Missions.Count(m => m.Done) : LocalPlayer.Missions.Today.Count(m => m.Done);
                t.text += $" {done}/3";
            }
            UiKit.Clickable(tab, () => { _weekly = weekly; Build(); });
        }

        /// <summary>This week's three missions, in the same rows as today's.</summary>
        void WeeklyRows(RectTransform mp)
        {
            var state = LocalPlayer.Weekly;
            for (int i = 0; i < state.Missions.Count; i++)
            {
                var m = state.Missions[i];
                var row = UiKit.Img("Weekly" + i, mp, m.Done ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(20f, -70f - i * 84f), new Vector2(540f, 78f)).rectTransform;
                var what = Hub.Small(row, Hub.WeeklyText(m), 22, new Vector2(0f, 0.5f), new Vector2(18f, 13f), new Vector2(380f, 36f), UiKit.TextColour, TextAnchor.MiddleLeft);
                what.resizeTextForBestFit = true;
                what.resizeTextMinSize = 16;
                what.resizeTextMaxSize = what.fontSize;
                what.verticalOverflow = VerticalWrapMode.Truncate;
                Hub.Small(row, m.Done ? L.T("ach.done") : $"{m.Progress:N0} / {m.Goal:N0}", 19, new Vector2(0f, 0.5f), new Vector2(18f, -18f), new Vector2(130f, 28f), m.Done ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleLeft);
                var bar = UiKit.Img("Bar", row, null, new Vector2(0f, 0.5f), new Vector2(156f, -18f), new Vector2(220f, 8f));
                bar.color = new Color(0f, 0f, 0f, 0.5f);
                UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(220f * m.Progress / Mathf.Max(1, m.Goal), 8f)).color = UiKit.Hazard;
                var reward = WeeklyMissions.RewardFor(m.Tier);
                UiKit.Img("Pay", row, Hub.CurrencyIcon(reward.Currency), new Vector2(1f, 0.5f), new Vector2(-92f, 0f), new Vector2(52f, 52f)).color = m.Done ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                Hub.Small(row, "+" + reward.Amount.ToString("N0"), 24, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(76f, 40f), m.Done ? UiKit.Muted : UiKit.TextColour, TextAnchor.MiddleRight).fontStyle = FontStyle.Bold;
            }
            var all = WeeklyMissions.AllDoneReward;
            UiKit.Img("AllPay", mp, Hub.CurrencyIcon(all.Currency), TopLeft, new Vector2(24f, -322f), new Vector2(40f, 40f)).color = state.AllPaid ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
            Hub.Small(mp, state.AllPaid ? L.T("weekly.all_done") : L.T("weekly.all", all.Amount.ToString("N0"), Hub.CurrencyName(all.Currency, all.Amount)), 20, TopLeft,
                new Vector2(72f, -322f), new Vector2(490f, 40f), state.AllPaid ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleLeft);
        }

        void NewIn()
        {
            if (_shownWeekly)
            {
                long w = WeeklyMissions.SecondsLeft(LocalPlayer.Now);
                _newIn.text = L.T("weekly.new_in", w >= 86400 ? L.T("time.days_hours", w / 86400, w % 86400 / 3600) : Hub.Time((int)w));
                return;
            }
            long left = DailyMissions.SecondsLeft(LocalPlayer.Now);
            _newIn.text = L.T("missions.new_in", left / 3600, left / 60 % 60);
        }

        void Claim()
        {
            if (LocalPlayer.ClaimLogin(out var r)) Router.Toast(L.T("daily.got", r.Amount, Hub.CurrencyName(r.Currency, r.Amount)));
            Build();
        }

        /// <summary>The wheel starts once the ad is closed (Tick).</summary>
        void AdSpin() => Ads.Watch(AdPrize.Spin, () =>
        {
            if (LocalPlayer.AdSpin(out int seg)) { _spinTarget = seg; _spinAge = 0f; }
            return "";
        }, null);

        void Spin()
        {
            if (_spinTarget >= 0 || !LocalPlayer.FreeSpin(out int seg)) return;
            _spinTarget = seg;
            _spinAge = 0f;
        }

        public override void Tick()
        {
            if (_newIn != null) NewIn();
            if (_spinTarget < 0 || _segments == null || Ads.Busy) return;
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
                Router.Toast(L.T("daily.got", r.Amount, Hub.CurrencyName(r.Currency, r.Amount)));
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
        public override string Background => "Bg_crew";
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
            UiKit.MakeButton("Send", add, "friends.send", Send, TopLeft, new Vector2(40f, -210f), new Vector2(360f, 90f), "Icon_add-friend", primary: true);
            var fb = UiKit.MakeButton("Facebook", add, "friends.facebook", null, TopLeft, new Vector2(420f, -210f), new Vector2(360f, 90f));
            UiKit.SetEnabled(fb, false);

            var list = UiKit.Panel("List", Root, TopRight, new Vector2(-60f, -210f), new Vector2(940f, 650f)).rectTransform;
            Hub.Small(list, L.T("friends.list_title", 0), 30, TopLeft, new Vector2(40f, -30f), new Vector2(860f, 44f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(list, L.T("friends.empty"), 26, Centre, new Vector2(0f, 40f), new Vector2(820f, 220f), UiKit.Muted);
            UiKit.MakeButton("Room", list, "friends.room_code", RoomCode, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(520f, 100f), "Icon_invite");
        }

        void Send()
        {
            if (!PlayerTag.TryParse(_input.text, out var tag)) { Router.Toast(L.T("friends.bad_tag")); return; }
            Router.Toast(L.T("friends.pending_accounts", $"{tag.Name}#{tag.Discriminator:0000}"));
        }

        void RoomCode()
        {
            if (JoinScreen.Available) { Router.Push(new FriendlyScreen()); return; }
            var rng = new DetRandom((uint)UnityEngine.Random.Range(1, int.MaxValue));
            Router.Toast(L.T("friends.room_pending", IronClash.Core.Social.RoomCode.Generate(ref rng)));
        }
    }

    // ------------------------------------------------------------------------------------------ Profile

    /// <summary>Profile (GDD 16): level and XP, battle record, collection and achievements, and linked accounts.</summary>
    public sealed class ProfileScreen : UiScreen
    {
        public override string Background => "Bg_crew";

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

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

            // Damage by weapon and by side, over every fight
            UiKit.MakeButton("BattleStats", card, "profile.battle_stats", () => BattleStatsPanel.Show(Router, d.Battle, L.T("stats.title_all", d.Battle.Fights)),
                TopRight, new Vector2(-30f, -218f), new Vector2(300f, 56f), "Icon_info");
            int played = Mathf.Max(1, d.Matches);
            var stats = new (string, string)[]
            {
                (L.T("profile.matches"), d.Matches.ToString("N0")),
                (L.T("profile.wins"), d.Wins.ToString("N0")),
                (L.T("profile.losses"), d.Losses.ToString("N0")),
                (L.T("profile.draws"), d.Draws.ToString("N0")),
                (L.T("profile.win_rate"), d.Matches == 0 ? "–" : (d.Wins / (float)played).ToString("P0")),
                (L.T("profile.best_streak"), d.BestStreak.ToString("N0")),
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
            Hub.Small(ach, L.T("profile.ach_key"), 20, TopRight, new Vector2(-40f, -34f), new Vector2(460f, 36f), UiKit.Muted, TextAnchor.MiddleRight);
            var record = LocalPlayer.Record;
            var achList = UiKit.Scroll("List", ach, 30f, 85f, 880f, 15f, (Achievements.All.Count + 1) / 2 * 97f);
            for (int i = 0; i < Achievements.All.Count; i++)
            {
                var a = Achievements.All[i];
                bool done = a.Done(record);
                int goal = a.Goal(record);
                var row = UiKit.Img("A" + i, achList, done ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(10f + (i % 2) * 435f, -4f - (i / 2) * 97f), new Vector2(425f, 88f)).rectTransform;
                // Its badge (bronze easy, silver medium, gold hard), dark until it is earned
                var badge = UiKit.Img("Icon", row, Art.Achievement(a.Id), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(70f, 70f));
                badge.preserveAspect = true;
                badge.color = done ? Color.white : new Color(0.42f, 0.44f, 0.47f, 0.75f);
                Hub.Small(row, L.T("ach." + a.Id), 23, new Vector2(0f, 0.5f), new Vector2(86f, 0f), new Vector2(241f, 76f), done ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleLeft);
                Hub.Small(row, done ? L.T("ach.done") : $"{a.Progress(record)} / {goal}", 22, new Vector2(1f, 0.5f), new Vector2(-18f, 16f), new Vector2(90f, 36f), done ? UiKit.Hazard : UiKit.Muted, TextAnchor.MiddleRight);
                var reward = Milestones.ForAchievement(a.Id); // what it pays, once
                if (reward.Amount > 0)
                {
                    UiKit.Img("Pay", row, Hub.CurrencyIcon(reward.Currency), new Vector2(1f, 0.5f), new Vector2(-82f, -18f), new Vector2(28f, 28f)).color = done ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                    Hub.Small(row, "+" + reward.Amount.ToString("N0"), 20, new Vector2(1f, 0.5f), new Vector2(-18f, -18f), new Vector2(62f, 30f), UiKit.Muted, TextAnchor.MiddleRight);
                }
            }
            var links = UiKit.Panel("Links", Root, TopRight, new Vector2(-60f, -750f), new Vector2(940f, 200f)).rectTransform;
            Hub.Small(links, L.T("profile.linked"), 28, TopLeft, new Vector2(40f, -26f), new Vector2(540f, 40f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            string linked = Account.LoggedIn ? L.T("account.logged_in_note", Account.Name) + "\n" + Account.SavedLine : L.T(Account.Available ? "account.guest_note" : "profile.linked_none");
            Hub.Small(links, linked, 24, TopLeft, new Vector2(40f, -80f), new Vector2(540f, 100f), UiKit.Muted, TextAnchor.UpperLeft);
            // Three ways on: the Collection book (with a marker when a prize waits), rivals, finishing moves
            var book = UiKit.MakeButton("Collection", links, "profile.collection", () => Router.Push(new CollectionScreen()), TopRight, new Vector2(-30f, -12f), new Vector2(330f, 56f), "Icon_trophy");
            if (LocalPlayer.CollectionWaiting > 0)
                UiKit.Img("Badge", (RectTransform)book.transform, "Icon_notification-dot", new Vector2(1f, 1f), new Vector2(12f, 12f), new Vector2(40f, 40f)).preserveAspect = true;
            UiKit.MakeButton("Rivals", links, "profile.rivals", () => Router.Push(new RivalsScreen()), TopRight, new Vector2(-30f, -72f), new Vector2(330f, 56f), "Icon_friends");
            UiKit.MakeButton("Finishers", links, "profile.finishers", () => Router.Push(new FinishersScreen()), TopRight, new Vector2(-30f, -132f), new Vector2(330f, 56f), "Icon_weapons");
        }
    }
}
