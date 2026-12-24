using System;
using System.Collections.Generic;
using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IronClash.Client.UI.Screens
{
    /// <summary>How parts, add-ons and robots for sale look: their picture, wear, level, paint and what they fit.</summary>
    static class Items
    {
        public static Color Paint(uint rgba) => new Color(((rgba >> 24) & 255) / 255f, ((rgba >> 16) & 255) / 255f, ((rgba >> 8) & 255) / 255f, 1f);

        public static string AreaName(PartSlot slot) => L.T("area." + slot.ToString().ToLowerInvariant());
        public static string ShortArea(PartSlot slot) => L.T("repair_area." + slot.ToString().ToLowerInvariant());

        /// <summary>"Like new", "Worn", "Damaged", "Failing" and the wear as a percentage.</summary>
        public static string WearText(float wear) => L.T("wear.state." + (wear < 0.05f ? "new" : wear < SimConstants.WearDamaged ? "worn" : wear < SimConstants.WearFailing ? "damaged" : "failing"), Mathf.RoundToInt(wear * 100f));

        public static Color WearColour(float wear) => wear < SimConstants.WearDamaged ? new Color(0.55f, 0.85f, 0.45f) : wear < SimConstants.WearFailing ? UiKit.Hazard : new Color(1f, 0.45f, 0.38f);

        /// <summary>A part's picture: a plate in its paint, the area's icon on it, and the area named on a dark strip.</summary>
        /// <summary>The icon of a robot's area: weapon mechanism, drive, power pack or armour plating.</summary>
        public static string AreaIcon(PartSlot slot) => slot switch
        {
            PartSlot.Weapon => "Icon_weapon-mechanism",
            PartSlot.Drive => "Icon_drive",
            PartSlot.Power => "Icon_power-pack",
            _ => "Icon_armour-plating",
        };

        public static void PartPicture(RectTransform parent, PartDef d, uint colour, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rim = UiKit.Img("Plate", parent, null, anchor, pos, size);
            rim.color = new Color(0.06f, 0.07f, 0.08f);
            var plate = UiKit.Img("Paint", rim.rectTransform, null, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(10f, 10f));
            plate.color = Color.Lerp(Paint(colour), Color.white, 0.1f);
            var icon = UiKit.Img("Icon", plate.rectTransform, AreaIcon(d.Slot), new Vector2(0.5f, 0.5f), new Vector2(0f, size.y * 0.08f), size * 0.56f);
            icon.preserveAspect = true;
            var strip = UiKit.Img("Strip", plate.rectTransform, null, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(size.x - 10f, size.y * 0.2f));
            strip.rectTransform.pivot = new Vector2(0.5f, 0f);
            strip.color = new Color(0.06f, 0.07f, 0.08f, 0.85f);
            Hub.Small(strip.rectTransform, ShortArea(d.Slot).ToUpperInvariant(), Mathf.Clamp(Mathf.RoundToInt(size.y * 0.12f), 14, 30), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x, size.y * 0.2f), UiKit.Hazard).fontStyle = FontStyle.Bold;
        }

        /// <summary>A part's bonuses in words ("+6% speed, +9% acceleration").</summary>
        public static string PartStats(PartDef d, int level)
        {
            float k = 1f + 0.1f * level;
            var bits = new List<string>();
            void Add(float v, string key) { if (Mathf.Abs(v) > 0.0005f) bits.Add((v > 0 ? "+" : "") + Mathf.RoundToInt(v * k * 100f) + "% " + L.T(key)); }
            Add(d.Speed, "stat.speed"); Add(d.Acceleration, "stat.acceleration"); Add(d.Energy, "stat.energy"); Add(d.Regen, "stat.regen");
            Add(d.Armour, "stat.armour"); Add(d.Health, "stat.health"); Add(d.Damage, "stat.weapon_damage"); Add(-d.Cooldown, "stat.weapon_speed");
            if (d.WearRate < 0.999f) bits.Add(L.T("parts.wears_slower", Mathf.RoundToInt((1f - d.WearRate) * 100f)));
            return bits.Count == 0 ? L.T("parts.stock") : string.Join(", ", bits);
        }

        public static string Compatible(ItemKind kind, string defId) => string.Join(", ", Market.FitsOn(kind, defId).Select(r => r.Name));

        /// <summary>A dimmed full-screen layer with a panel on it, closed by its X. Returns the panel.</summary>
        public static RectTransform Modal(RectTransform root, string title, Vector2 size, out GameObject layer)
        {
            var dim = UiKit.Img("Modal", root, null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            var go = dim.gameObject;
            layer = go;
            var p = UiKit.Panel("Panel", dim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), size).rectTransform;
            var t = Hub.Small(p, title, 40, new Vector2(0f, 1f), new Vector2(50f, -36f), new Vector2(size.x - 200f, 60f), UiKit.TextColour, TextAnchor.MiddleLeft);
            t.fontStyle = FontStyle.Bold;
            UiKit.IconButton("Close", p, "Icon_close", () => Object.Destroy(go), new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(90f, 90f));
            return p;
        }

        /// <summary>
        /// The details of anything for sale or owned: what it is, its tier and level, how damaged it is, its paint, what it
        /// does and which robots it fits. <paramref name="act"/> adds the buttons.
        /// </summary>
        public static GameObject Detail(RectTransform root, ItemKind kind, string defId, int level, float wear, uint colour, bool used, string seller, Action<RectTransform> act,
            RobotInstance robot = null, Func<string, PartInstance> robotPart = null)
        {
            string name = kind == ItemKind.Part ? PartCatalogue.ById(defId).Name : kind == ItemKind.AddOn ? GameData.AddOnById(defId).Name : GameData.Robot(defId).Name;
            var p = Modal(root, name, new Vector2(1500f, 820f), out var layer);
            var tier = kind == ItemKind.Part ? PartCatalogue.ById(defId).Tier : kind == ItemKind.AddOn ? GameData.AddOnById(defId).Tier : GameData.Robot(defId).Tier;
            var left = new Vector2(0f, 1f);
            if (kind == ItemKind.Part) PartPicture(p, PartCatalogue.ById(defId), colour, left, new Vector2(50f, -120f), new Vector2(300f, 300f));
            else if (kind == ItemKind.AddOn && Art.AddOn(GameData.AddOnById(defId)) != null) UiKit.Img("Pic", p, Art.AddOn(GameData.AddOnById(defId)), left, new Vector2(50f, -120f), new Vector2(300f, 280f));
            else if (kind == ItemKind.Robot) UiKit.Img("Pic", p, Art.Robot(GameData.Robot(defId), "red"), left, new Vector2(50f, -120f), new Vector2(300f, 280f));
            else Hub.Small(p, L.T("garage.kind_shield"), 34, left, new Vector2(50f, -220f), new Vector2(300f, 80f), new Color(0.62f, 0.78f, 1f));
            UiKit.Img("Tier", p, Art.Rarity(tier), left, new Vector2(50f, -120f), new Vector2(80f, 80f));

            var rows = new List<(string, string, Color)>
            {
                (L.T("detail.kind"), kind == ItemKind.Part ? L.T("detail.part", AreaName(PartCatalogue.ById(defId).Slot)) : kind == ItemKind.AddOn ? L.T("detail.addon") : L.T("detail.robot"), UiKit.TextColour),
                (L.T("detail.tier"), Art.TierName(tier), UiKit.TextColour),
                (L.T("detail.level"), (level + 1).ToString(), UiKit.TextColour),
                (L.T("detail.condition"), used || wear > 0.005f ? L.T("detail.used") : L.T("detail.new"), used ? UiKit.Muted : new Color(0.55f, 0.85f, 0.45f)),
            };
            if (kind == ItemKind.Part) rows.Add((L.T("detail.damage"), WearText(wear), WearColour(wear)));
            if (kind == ItemKind.Robot && robot != null)
            {
                rows.Add((L.T("detail.body"), Mathf.RoundToInt(robot.Condition * 100f) + "%", WearColour(1f - robot.Condition)));
                for (int i = 0; i < PartDef.Count; i++)
                {
                    var part = robotPart?.Invoke(robot.PartIds[i]);
                    rows.Add((AreaName((PartSlot)i), part == null ? L.T("detail.missing") : part.Def.Name + " (" + Art.TierName(part.Def.Tier) + "), " + WearText(part.Wear), part == null ? new Color(1f, 0.45f, 0.38f) : WearColour(part.Wear)));
                }
            }
            if (kind == ItemKind.Part) rows.Add((L.T("detail.does"), PartStats(PartCatalogue.ById(defId), level), UiKit.TextColour));
            if (kind == ItemKind.AddOn)
            {
                var d = GameData.AddOnById(defId);
                rows.Add((L.T("detail.does"), d.Kind == AddOnKind.Weapon
                    ? L.T("detail.weapon_line", Mathf.RoundToInt(d.Weapon.Damage * Upgrades.WeaponDamageMultiplier(level) * SimConstants.AddOnWeaponDamage), d.Weapon.Mode == DamageMode.Burst ? L.T("inventory.per_hit") : L.T("inventory.per_second"), d.Weapon.Range.ToString("0.0#"))
                    : L.T("detail.shield_line", d.Shield.Absorb.ToString("P0"), d.Shield.Health.ToString("N0")), UiKit.TextColour));
            }
            if (kind == ItemKind.Robot)
            {
                var s = Upgrades.EffectiveStats(GameData.Robot(defId), level);
                rows.Add((L.T("detail.does"), L.T("detail.robot_line", s.Health.ToString("N0"), s.Speed.ToString("0.0"), WeaponTraits.WithTrait(GameData.BaseWeapon(GameData.Robot(defId)))), UiKit.TextColour));
            }
            rows.Add((L.T("detail.fits"), Compatible(kind, defId), UiKit.Hazard));
            if (seller != null) rows.Add((L.T("detail.seller"), seller, UiKit.Muted));

            float y = -120f;
            foreach (var (k, v, c) in rows)
            {
                Hub.Small(p, k, 24, left, new Vector2(400f, y), new Vector2(230f, 40f), UiKit.Muted, TextAnchor.UpperLeft);
                var t = Hub.Small(p, v, 24, left, new Vector2(640f, y), new Vector2(810f, 40f), c, TextAnchor.UpperLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                y -= v.Length > 62 ? 62f : 40f;
            }
            // Paint: a swatch
            Hub.Small(p, L.T("detail.colour"), 24, left, new Vector2(50f, -440f), new Vector2(150f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Img("Swatch", p, null, left, new Vector2(200f, -440f), new Vector2(150f, 40f)).color = Paint(kind == ItemKind.Robot && robot != null ? robot.Paint.PrimaryColor : colour);
            act?.Invoke(p);
            return layer;
        }
    }

    // ------------------------------------------------------------------------------------------ Robot parts

    /// <summary>
    /// The four areas of a robot (weapon mechanism, drive, power pack, armour): the part in each, how worn it is, and
    /// taking it out or swapping in another one from the inventory. A robot needs a part in every area to fight.
    /// </summary>
    public sealed class PartsScreen : UiScreen
    {
        public override string Background => "Bg_workshop";
        readonly RobotInstance _robot;
        GameObject _modal;

        public PartsScreen(RobotInstance robot) { _robot = robot; }

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "parts.title", _robot.Def.Name);
            var note = Hub.Small(Root, LocalPlayer.InRepair(_robot) ? L.T("parts.in_repair") : LocalPlayer.CanFight(_robot) ? L.T("parts.note") : L.T("parts.incomplete"), 21,
                TopLeft, new Vector2(60f, -192f), new Vector2(1800f, 56f), LocalPlayer.CanFight(_robot) ? UiKit.Muted : new Color(1f, 0.45f, 0.38f), TextAnchor.MiddleLeft);
            for (int i = 0; i < PartDef.Count; i++) Area(i);
            UiKit.MakeButton("Garage", Root, "nav.parts_garage", () => Router.Push(new PartsGarageScreen()), new Vector2(0.5f, 0f), new Vector2(-300f, 40f), new Vector2(480f, 96f), "Icon_shop");
            UiKit.MakeButton("Workshop", Root, "nav.workshop", () => Router.Push(new WorkshopScreen()), new Vector2(0.5f, 0f), new Vector2(300f, 40f), new Vector2(480f, 96f), "Icon_wrench");
        }

        void Area(int i)
        {
            var slot = (PartSlot)i;
            var part = LocalPlayer.PartIn(_robot, slot);
            var card = UiKit.Panel("Area" + i, Root, TopLeft, new Vector2(60f + (i % 2) * 910f, -255f - (i / 2) * 335f), new Vector2(880f, 322f)).rectTransform;
            Hub.Small(card, Items.AreaName(slot), 30, TopLeft, new Vector2(30f, -20f), new Vector2(500f, 44f), UiKit.Hazard, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            if (part == null)
            {
                Hub.Small(card, L.T("parts.empty"), 28, TopLeft, new Vector2(30f, -110f), new Vector2(800f, 60f), new Color(1f, 0.45f, 0.38f), TextAnchor.MiddleLeft);
            }
            else
            {
                Items.PartPicture(card, part.Def, part.Colour, TopLeft, new Vector2(30f, -72f), new Vector2(150f, 150f));
                Hub.Small(card, part.Def.Name + "  ·  " + Art.TierName(part.Def.Tier) + "  ·  " + L.T("detail.level") + " " + (part.Level + 1), 26, TopLeft, new Vector2(200f, -70f), new Vector2(660f, 40f), UiKit.TextColour, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
                Hub.Small(card, Items.PartStats(part.Def, part.Level), 21, TopLeft, new Vector2(200f, -108f), new Vector2(660f, 34f), UiKit.Muted, TextAnchor.MiddleLeft);
                // Wear bar
                var bar = UiKit.Img("Bar", card, null, TopLeft, new Vector2(200f, -152f), new Vector2(400f, 22f));
                bar.color = new Color(0.12f, 0.13f, 0.15f);
                var fill = UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(400f * Mathf.Max(0.02f, part.Wear), 22f));
                fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                fill.color = Items.WearColour(part.Wear);
                Hub.Small(card, Items.WearText(part.Wear), 22, TopLeft, new Vector2(620f, -144f), new Vector2(240f, 38f), Items.WearColour(part.Wear), TextAnchor.MiddleLeft);
                Hub.Small(card, L.T("malfunction.effect." + slot.ToString().ToLowerInvariant() + "." + Malfunctions.Level(part.Wear)), 20, TopLeft, new Vector2(200f, -184f), new Vector2(660f, 34f), Items.WearColour(part.Wear), TextAnchor.MiddleLeft);
                var info = UiKit.MakeButton("Info", card, "parts.details", () => _modal = Items.Detail(Root, ItemKind.Part, part.DefId, part.Level, part.Wear, part.Colour, part.Used, null, null), new Vector2(0f, 0f), new Vector2(30f, 20f), new Vector2(200f, 70f));
                var remove = UiKit.MakeButton("Remove", card, "parts.remove", () =>
                {
                    string err = LocalPlayer.RemovePart(_robot, slot);
                    Router.Toast(err ?? L.T("parts.removed", part.Def.Name));
                    Build();
                }, new Vector2(0f, 0f), new Vector2(250f, 20f), new Vector2(240f, 70f), "Icon_close");
            }
            UiKit.MakeButton("Swap", card, part == null ? "parts.fit" : "parts.swap", () => Pick(slot), new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(300f, 70f), "Icon_upgrade", primary: part == null);
        }

        /// <summary>Loose parts for this area: the ones that fit first; the others show what they fit instead.</summary>
        void Pick(PartSlot slot)
        {
            if (_modal != null) Object.Destroy(_modal);
            var p = Items.Modal(Root, L.T("parts.pick_title", Items.AreaName(slot), _robot.Def.Name), new Vector2(1500f, 800f), out _modal);
            var loose = LocalPlayer.LooseParts().Where(x => x.Def.Slot == slot).OrderByDescending(x => x.Def.Fits(_robot.Def)).ThenByDescending(x => x.Def.Tier).ThenBy(x => x.Wear).ToList();
            if (loose.Count == 0)
            {
                Hub.Small(p, L.T("parts.none_loose"), 28, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1300f, 80f), UiKit.Muted);
                UiKit.MakeButton("Garage", p, "nav.parts_garage", () => { Object.Destroy(_modal); Router.Push(new PartsGarageScreen()); }, new Vector2(0.5f, 0f), new Vector2(-260f, 40f), new Vector2(460f, 90f), "Icon_shop", primary: true);
                UiKit.MakeButton("Market", p, "nav.market", () => { Object.Destroy(_modal); Router.Push(new MarketScreen()); }, new Vector2(0.5f, 0f), new Vector2(260f, 40f), new Vector2(460f, 90f), "Icon_friends");
                return;
            }
            var list = UiKit.Scroll("List", p, 40f, 115f, 1432f, 30f, (loose.Count + 3) / 4 * 300f);
            for (int i = 0; i < loose.Count; i++)
            {
                var part = loose[i];
                bool fits = part.Def.Fits(_robot.Def);
                var card = Hub.Card(list, "P" + i, TopLeft, new Vector2(10f + (i % 4) * 355f, -10f - (i / 4) * 300f), new Vector2(340f, 285f), false, () =>
                {
                    string err = LocalPlayer.InstallPart(_robot, part);
                    Router.Toast(err ?? L.T("parts.fitted", part.Def.Name, _robot.Def.Name));
                    if (err == null) { Object.Destroy(_modal); Build(); }
                }).rectTransform;
                Items.PartPicture(card, part.Def, part.Colour, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(130f, 130f));
                UiKit.Img("Tier", card, Art.Rarity(part.Def.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(50f, 50f));
                Hub.Small(card, part.Def.Name, 22, new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(330f, 34f), UiKit.TextColour).fontStyle = FontStyle.Bold;
                Hub.Small(card, L.T("detail.level") + " " + (part.Level + 1) + "  ·  " + Items.WearText(part.Wear), 19, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(330f, 30f), Items.WearColour(part.Wear));
                Hub.Small(card, fits ? L.T("parts.fits_this") : L.T("parts.fits_only", part.Def.FitsText), 18, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(330f, 50f), fits ? new Color(0.55f, 0.85f, 0.45f) : new Color(1f, 0.45f, 0.38f));
            }
        }
    }

    // ------------------------------------------------------------------------------------------ Parts garage

    /// <summary>
    /// The parts garage: six items at a time, new stock every few hours (a countdown shows when), and once a day, at an
    /// hour nobody knows in advance, one high-value item at a big discount for a few hours.
    /// </summary>
    public sealed class PartsGarageScreen : UiScreen
    {
        public override string Background => "Bg_shop";
        Text _clock, _dealClock;
        float _tick;
        long _period;
        GameObject _modal;

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.parts_garage");
            _period = PartsGarage.Period(LocalPlayer.Now);
            _clock = Hub.Small(Root, "", 26, TopLeft, new Vector2(60f, -200f), new Vector2(1100f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            Hub.Small(Root, L.T("inventory.room", LocalPlayer.InventoryUsed, LocalPlayer.InventoryCapacity), 24, TopRight, new Vector2(-60f, -200f), new Vector2(600f, 40f), UiKit.Muted, TextAnchor.MiddleRight);
            var stock = PartsGarage.StockAt(LocalPlayer.Now);
            for (int i = 0; i < stock.Count; i++) Card(stock[i], new Vector2(60f + (i % 3) * 400f, -260f - (i / 3) * 370f), new Vector2(380f, 350f), false);

            // The daily deal
            var deal = PartsGarage.DealAt(LocalPlayer.Now);
            var panel = UiKit.Panel("Deal", Root, TopRight, new Vector2(-60f, -260f), new Vector2(560f, 720f)).rectTransform;
            Hub.Small(panel, L.T("garage_shop.deal_title"), 34, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(520f, 50f), UiKit.Hazard).fontStyle = FontStyle.Bold;
            if (deal != null) Card(deal, new Vector2(-90f, -100f), new Vector2(380f, 420f), true, panel);
            else Hub.Small(panel, L.T("garage_shop.no_deal"), 26, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(480f, 260f), UiKit.Muted).horizontalOverflow = HorizontalWrapMode.Wrap;
            _dealClock = Hub.Small(panel, "", 24, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(520f, 80f), UiKit.Muted);
            _dealClock.horizontalOverflow = HorizontalWrapMode.Wrap;
            Tick();
        }

        void Card(Offer o, Vector2 pos, Vector2 size, bool deal, RectTransform parent = null)
        {
            parent = parent ?? Root;
            var anchor = deal ? new Vector2(0.5f, 1f) : TopLeft;
            bool sold = LocalPlayer.Bought(o);
            var card = Hub.Card(parent, "Offer", anchor, deal ? new Vector2(0f, -100f) : pos, size, deal, () => Open(o)).rectTransform;
            var top = new Vector2(0.5f, 1f);
            if (o.Kind == ItemKind.Part) Items.PartPicture(card, PartCatalogue.ById(o.DefId), o.Colour, top, new Vector2(0f, -14f), new Vector2(150f, 150f));
            else if (o.Kind == ItemKind.Robot) UiKit.Img("Pic", card, Art.Robot(GameData.Robot(o.DefId), "red"), top, new Vector2(0f, -10f), new Vector2(200f, 170f));
            else if (Art.AddOn(GameData.AddOnById(o.DefId)) != null) UiKit.Img("Pic", card, Art.AddOn(GameData.AddOnById(o.DefId)), top, new Vector2(0f, -10f), new Vector2(170f, 160f));
            else Hub.Small(card, L.T("garage.kind_shield"), 28, top, new Vector2(0f, -70f), new Vector2(300f, 50f), new Color(0.62f, 0.78f, 1f));
            var tier = o.Kind == ItemKind.Part ? PartCatalogue.ById(o.DefId).Tier : o.Kind == ItemKind.AddOn ? GameData.AddOnById(o.DefId).Tier : GameData.Robot(o.DefId).Tier;
            UiKit.Img("Tier", card, Art.Rarity(tier), TopLeft, new Vector2(10f, -10f), new Vector2(56f, 56f));
            string name = o.Kind == ItemKind.Part ? PartCatalogue.ById(o.DefId).Name : o.Kind == ItemKind.AddOn ? GameData.AddOnById(o.DefId).Name : GameData.Robot(o.DefId).Name;
            Hub.Small(card, name, 24, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(size.x - 20f, 36f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            Hub.Small(card, Art.TierName(tier) + "  ·  " + L.T("detail.level") + " " + (o.Level + 1) + (o.Kind == ItemKind.Part ? "  ·  " + Items.ShortArea(PartCatalogue.ById(o.DefId).Slot) : ""), 20, new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(size.x - 20f, 30f), UiKit.Muted);
            if (deal) Hub.Small(card, L.T("garage_shop.was", o.FullPrice.ToString("N0"), Mathf.RoundToInt(PartsGarage.DealDiscount * 100f)), 20, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(size.x - 20f, 30f), UiKit.Hazard);
            var buy = UiKit.MakeButton("Buy", card, null, () => Buy(o), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(260f, 64f), sold ? null : "Currency_coins", primary: !sold);
            buy.GetComponentInChildren<Text>().text = sold ? L.T("garage_shop.sold_out") : o.Price.ToString("N0");
            if (sold) UiKit.SetEnabled(buy, false);
        }

        void Open(Offer o)
        {
            if (_modal != null) Object.Destroy(_modal);
            _modal = Items.Detail(Root, o.Kind, o.DefId, o.Level, o.Wear, o.Colour, false, null, p =>
            {
                if (LocalPlayer.Bought(o)) return;
                var b = UiKit.MakeButton("Buy", p, null, () => Buy(o), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 90f), "Currency_coins", primary: true);
                b.GetComponentInChildren<Text>().text = L.T("garage_shop.buy_for", o.Price.ToString("N0"));
            });
        }

        void Buy(Offer o)
        {
            string name = o.Kind == ItemKind.Part ? PartCatalogue.ById(o.DefId).Name : o.Kind == ItemKind.AddOn ? GameData.AddOnById(o.DefId).Name : GameData.Robot(o.DefId).Name;
            Router.Confirm(L.T("shop.confirm", name, o.Price.ToString("N0"), Hub.CurrencyName(Currency.Coins)), "shop.buy", () =>
            {
                string err = LocalPlayer.BuyOffer(o);
                Router.Toast(err ?? L.T("shop.bought", name));
                if (_modal != null) Object.Destroy(_modal);
                Build();
            });
        }

        public override void Tick()
        {
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f || _clock == null) return;
            _tick = 1f;
            long now = LocalPlayer.Now;
            if (PartsGarage.Period(now) != _period) { Build(); return; } // new stock arrived while looking
            _clock.text = L.T("garage_shop.next_stock", Hub.Time((int)(PartsGarage.NextRefresh(now) - now)));
            long day = now / 86400L, start = PartsGarage.DealStart(day), end = start + PartsGarage.DealHours * 3600L;
            bool open = now >= start && now < end;
            if (open != (PartsGarage.DealAt(now) != null)) { Build(); return; }
            _dealClock.text = open ? L.T("garage_shop.deal_ends", Hub.Time((int)(end - now))) : now < start ? L.T("garage_shop.deal_later") : L.T("garage_shop.deal_tomorrow");
        }
    }

    // ------------------------------------------------------------------------------------------ Community market

    /// <summary>
    /// The community market: other players' parts, add-ons and robots, new and used (worn or damaged ones too), with
    /// every detail before buying; selling the player's own at a price near what they are worth; and the player's
    /// listings. Coins only. Until the online market exists, other players are simulated (MarketStandIn).
    /// </summary>
    public sealed class MarketScreen : UiScreen
    {
        public override string Background => "Bg_shop";
        static int _tab;
        static int _filter; // 0 all, 1 parts, 2 add-ons, 3 robots
        static readonly string[] TabKeys = { "market.new", "market.used", "market.sell", "market.mine" };
        static readonly string[] FilterKeys = { "market.all", "market.parts", "market.addons", "market.robots" };
        GameObject _modal;
        float _scroll;

        /// <summary>The tab to open on next time (0 new, 1 used, 2 sell, 3 my listings).</summary>
        public static void ShowTab(int tab) { _tab = tab; _filter = 0; }

        /// <summary>Back from the screen above it: something may have been bought, sold, fitted or won there.</summary>
        public override void OnShown() => Build();

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "nav.market");
            Hub.Tabs(Root, TabKeys, _tab, i => { _tab = i; _scroll = 0f; Build(); }, new Vector2(60f, -200f));
            Hub.Small(Root, L.T("inventory.room", LocalPlayer.InventoryUsed, LocalPlayer.InventoryCapacity), 22, TopRight, new Vector2(-60f, -210f), new Vector2(560f, 36f), UiKit.Muted, TextAnchor.MiddleRight);
            foreach (var line in LocalPlayer.CollectSales()) Router.Toast(line);
            if (_tab <= 1) Browse(_tab == 0);
            else if (_tab == 2) SellList();
            else Mine();
            Hub.Small(Root, L.T("market.footer", Mathf.RoundToInt(Market.Fee * 100f)), 20, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1700f, 32f), UiKit.Muted);
        }

        void Filters()
        {
            for (int i = 0; i < FilterKeys.Length; i++)
            {
                int k = i;
                var b = Hub.Card(Root, "F" + i, TopLeft, new Vector2(60f + i * 200f, -296f), new Vector2(190f, 56f), i == _filter, () => { _filter = k; _scroll = 0f; Build(); }).rectTransform;
                Hub.Small(b, L.T(FilterKeys[i]), 22, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 56f), i == _filter ? UiKit.Hazard : UiKit.TextColour);
            }
        }

        bool Passes(ItemKind k) => _filter == 0 || (int)k == _filter - 1;

        void Browse(bool fresh)
        {
            Filters();
            var all = LocalPlayer.MarketListings().Where(l => Market.IsNew(l) == fresh && Passes(l.Kind)).OrderBy(l => l.Price).ToList();
            if (all.Count == 0) { Hub.Small(Root, L.T("market.empty"), 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 80f), UiKit.Muted); return; }
            var list = UiKit.Scroll("List", Root, 50f, 370f, 1830f, 60f, (all.Count + 4) / 5 * 330f, _scroll, y => _scroll = y);
            for (int i = 0; i < all.Count; i++) { var l = all[i]; ListingCard(list, l, i, () => OpenListing(l)); }
        }

        void ListingCard(RectTransform list, Listing l, int i, Action open)
        {
            var card = Hub.Card(list, "L" + i, TopLeft, new Vector2(10f + (i % 5) * 362f, -10f - (i / 5) * 330f), new Vector2(350f, 315f), false, open).rectTransform;
            var top = new Vector2(0.5f, 1f);
            string defId; Tier tier; float wear = 0f;
            if (l.Kind == ItemKind.Part) { defId = l.Part.DefId; tier = l.Part.Def.Tier; wear = l.Part.Wear; Items.PartPicture(card, l.Part.Def, l.Part.Colour, top, new Vector2(0f, -10f), new Vector2(130f, 130f)); }
            else if (l.Kind == ItemKind.AddOn)
            {
                defId = l.AddOn.DefId; tier = l.AddOn.Def.Tier;
                var pic = Art.AddOn(l.AddOn.Def);
                if (pic != null) UiKit.Img("Pic", card, pic, top, new Vector2(0f, -8f), new Vector2(150f, 140f));
                else Hub.Small(card, L.T("garage.kind_shield"), 26, top, new Vector2(0f, -60f), new Vector2(300f, 50f), new Color(0.62f, 0.78f, 1f));
            }
            else { defId = l.Robot.DefId; tier = l.Robot.Def.Tier; wear = 1f - l.Robot.Condition; UiKit.Img("Pic", card, Art.Robot(l.Robot.Def, "red"), top, new Vector2(0f, -6f), new Vector2(170f, 145f)); }
            UiKit.Img("Tier", card, Art.Rarity(tier), TopLeft, new Vector2(8f, -8f), new Vector2(48f, 48f));
            Hub.Small(card, LocalPlayer.ListingName(l), 22, new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(340f, 32f), UiKit.TextColour).fontStyle = FontStyle.Bold;
            int level = l.Kind == ItemKind.Part ? l.Part.Level : l.Kind == ItemKind.AddOn ? l.AddOn.Level : l.Robot.Level;
            string state = Market.IsNew(l) ? L.T("detail.new") : l.Kind == ItemKind.AddOn ? L.T("detail.used") : Items.WearText(wear);
            Hub.Small(card, L.T("detail.level") + " " + (level + 1) + "  ·  " + state, 19, new Vector2(0.5f, 0f), new Vector2(0f, 98f), new Vector2(340f, 28f), Market.IsNew(l) ? new Color(0.55f, 0.85f, 0.45f) : Items.WearColour(wear));
            Hub.Small(card, l.SellerName, 18, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(340f, 26f), UiKit.Muted);
            UiKit.Img("Coin", card, "Currency_coins", new Vector2(0.5f, 0f), new Vector2(-70f, 18f), new Vector2(40f, 40f));
            Hub.Small(card, l.Price.ToString("N0"), 28, new Vector2(0.5f, 0f), new Vector2(30f, 18f), new Vector2(180f, 40f), UiKit.Hazard).fontStyle = FontStyle.Bold;
        }

        void Detail(Listing l, Action<RectTransform> act)
        {
            if (_modal != null) Object.Destroy(_modal);
            if (l.Kind == ItemKind.Part) _modal = Items.Detail(Root, ItemKind.Part, l.Part.DefId, l.Part.Level, l.Part.Wear, l.Part.Colour, l.Part.Used, l.SellerName, act);
            else if (l.Kind == ItemKind.AddOn) _modal = Items.Detail(Root, ItemKind.AddOn, l.AddOn.DefId, l.AddOn.Level, 0f, 0x8A9099FF, l.AddOn.Used, l.SellerName, act);
            else _modal = Items.Detail(Root, ItemKind.Robot, l.Robot.DefId, l.Robot.Level, 1f - l.Robot.Condition, l.Robot.Paint.PrimaryColor, l.Robot.Used, l.SellerName, act, l.Robot, l.RobotPart);
        }

        void OpenListing(Listing l) => Detail(l, p =>
        {
            Hub.Small(p, L.T("market.value", Market.Value(l).ToString("N0")), 22, new Vector2(0f, 0f), new Vector2(50f, 40f), new Vector2(700f, 36f), UiKit.Muted, TextAnchor.MiddleLeft);
            var b = UiKit.MakeButton("Buy", p, null, () => Router.Confirm(L.T("shop.confirm", LocalPlayer.ListingName(l), l.Price.ToString("N0"), Hub.CurrencyName(Currency.Coins)), "shop.buy", () =>
            {
                string err = LocalPlayer.BuyListing(l);
                Router.Toast(err ?? L.T("shop.bought", LocalPlayer.ListingName(l)));
                if (_modal != null) Object.Destroy(_modal);
                Build();
            }), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 90f), "Currency_coins", primary: true);
            b.GetComponentInChildren<Text>().text = L.T("garage_shop.buy_for", l.Price.ToString("N0"));
        });

        /// <summary>Everything the player could sell: loose parts, add-ons not fitted, and robots (not the starter or the one in use).</summary>
        void SellList()
        {
            Filters();
            var d = LocalPlayer.Data;
            var items = new List<Listing>();
            if (Passes(ItemKind.Part)) items.AddRange(LocalPlayer.LooseParts().Select(p => LocalPlayer.Draft(ItemKind.Part, p.InstanceId)));
            if (Passes(ItemKind.AddOn)) items.AddRange(d.AddOns.Where(a => !d.Robots.Exists(r => Array.IndexOf(r.AddOnIds, a.InstanceId) >= 0)).Select(a => LocalPlayer.Draft(ItemKind.AddOn, a.InstanceId)));
            if (Passes(ItemKind.Robot)) items.AddRange(d.Robots.Where(r => !r.IsStarter && r.InstanceId != LocalPlayer.SelectedRobot.InstanceId).Select(r => LocalPlayer.Draft(ItemKind.Robot, r.InstanceId)));
            items.RemoveAll(x => x == null);
            if (items.Count == 0) { Hub.Small(Root, L.T("market.nothing_to_sell"), 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 80f), UiKit.Muted); return; }
            var list = UiKit.Scroll("List", Root, 50f, 370f, 1830f, 60f, (items.Count + 4) / 5 * 330f, _scroll, y => _scroll = y);
            for (int i = 0; i < items.Count; i++) { var l = items[i]; ListingCard(list, l, i, () => SellDialog(l)); }
        }

        /// <summary>Set a price (steps of 5% of the value, within the market's band), see the fee and what comes back, and list it.</summary>
        void SellDialog(Listing l)
        {
            long value = Market.Value(l), price = value;
            Text priceText = null, payText = null;
            void Show()
            {
                priceText.text = price.ToString("N0");
                payText.text = L.T("market.you_get", Market.Payout(price).ToString("N0"), Mathf.RoundToInt(Market.Fee * 100f), Mathf.RoundToInt(100f * price / Mathf.Max(1, value)));
            }
            Detail(l, p =>
            {
                long step = Math.Max(1, value / 20);
                UiKit.MakeButton("Less", p, null, () => { price = Math.Max(Market.MinPrice(value), price - step); Show(); }, new Vector2(0f, 0f), new Vector2(50f, 130f), new Vector2(110f, 80f)).GetComponentInChildren<Text>().text = "-";
                priceText = Hub.Small(p, "", 36, new Vector2(0f, 0f), new Vector2(170f, 130f), new Vector2(240f, 80f), UiKit.Hazard);
                priceText.fontStyle = FontStyle.Bold;
                UiKit.MakeButton("More", p, null, () => { price = Math.Min(Market.MaxPrice(value), price + step); Show(); }, new Vector2(0f, 0f), new Vector2(420f, 130f), new Vector2(110f, 80f)).GetComponentInChildren<Text>().text = "+";
                payText = Hub.Small(p, "", 22, new Vector2(0f, 0f), new Vector2(50f, 40f), new Vector2(900f, 70f), UiKit.Muted, TextAnchor.MiddleLeft);
                payText.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiKit.MakeButton("List", p, "market.list", () =>
                {
                    string err = LocalPlayer.Sell(l, price);
                    Router.Toast(err ?? L.T("market.listed", LocalPlayer.ListingName(l), price.ToString("N0")));
                    if (err == null) { if (_modal != null) Object.Destroy(_modal); Build(); }
                }, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 90f), "Icon_shop", primary: true);
                string problem = LocalPlayer.SellProblem(l);
                if (problem != null) Hub.Small(p, problem, 22, new Vector2(1f, 0f), new Vector2(-40f, 130f), new Vector2(700f, 60f), new Color(1f, 0.45f, 0.38f), TextAnchor.MiddleRight);
            });
            Show();
        }

        void Mine()
        {
            var mine = LocalPlayer.Data.MyListings;
            Hub.Small(Root, L.T("market.mine_note", mine.Count, Market.MaxListings, Market.ListingHours), 24, TopLeft, new Vector2(60f, -300f), new Vector2(1500f, 40f), UiKit.Muted, TextAnchor.MiddleLeft);
            if (mine.Count == 0) { Hub.Small(Root, L.T("market.none_listed"), 30, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 80f), UiKit.Muted); return; }
            var list = UiKit.Scroll("List", Root, 50f, 370f, 1830f, 60f, (mine.Count + 4) / 5 * 330f, _scroll, y => _scroll = y);
            for (int i = 0; i < mine.Count; i++)
            {
                var l = mine[i];
                ListingCard(list, l, i, () => Detail(l, p =>
                {
                    int left = (int)Math.Max(0, l.ListedUnix + Market.ListingHours * 3600L - LocalPlayer.Now);
                    Hub.Small(p, L.T("market.listing_left", Hub.Time(left)), 22, new Vector2(0f, 0f), new Vector2(50f, 40f), new Vector2(700f, 36f), UiKit.Muted, TextAnchor.MiddleLeft);
                    UiKit.MakeButton("Cancel", p, "market.take_back", () =>
                    {
                        LocalPlayer.CancelListing(l);
                        Router.Toast(L.T("market.taken_back", LocalPlayer.ListingName(l)));
                        if (_modal != null) Object.Destroy(_modal);
                        Build();
                    }, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 90f), "Icon_close");
                }));
            }
        }
    }
}
