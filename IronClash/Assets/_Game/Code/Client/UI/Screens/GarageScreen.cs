using System.Collections.Generic;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Economy;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Garage: the selected robot in 3D on the turntable (drag to turn it), its numbers, base weapon and two add-on
    /// slots, upgrade, condition, and the robot collection along the bottom. Tapping a slot opens the add-on picker,
    /// which fits the change straight onto the 3D robot.
    /// </summary>
    public sealed class GarageScreen : UiScreen
    {
        public override string Background => "Bg_garage";
        public override Vector2? Showcase => new Vector2(0.69f, 0.42f);
        GameObject _picker;

        public override void Build()
        {
            foreach (Transform c in Root) Object.Destroy(c.gameObject);
            _picker = null;
            var robot = LocalPlayer.SelectedRobot;
            var def = robot.Def;
            var stats = Upgrades.EffectiveStats(def, robot.Level);

            var p = UiKit.Panel("Info", Root, TopLeft, new Vector2(30f, -125f), new Vector2(820f, 760f)).rectTransform;
            UiKit.Img("Rarity", p, Art.Rarity(def.Tier), TopLeft, new Vector2(36f, -30f), new Vector2(96f, 96f));
            var name = UiKit.Label("Name", p, null, 50, TextAnchor.MiddleLeft, TopLeft, new Vector2(148f, -28f), new Vector2(640f, 64f));
            name.text = def.Name;
            name.fontStyle = FontStyle.Bold;
            var sub = UiKit.Label("Sub", p, "garage.subtitle", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(148f, -88f), new Vector2(640f, 40f),
                L.T("archetype." + def.Archetype.ToString().ToLowerInvariant()), Art.TierName(def.Tier), robot.Level + 1, Upgrades.MaxLevel(def.Tier) + 1);
            sub.color = UiKit.Muted;

            // Numbers
            var lines = new (string, string)[]
            {
                (L.T("stat.health"), stats.Health.ToString("N0")),
                (L.T("stat.armour"), stats.Armour.ToString("0")),
                (L.T("stat.speed"), stats.Speed.ToString("0.0") + " m/s"),
                (L.T("stat.strength"), stats.Strength.ToString("0")),
                (L.T("stat.condition"), Mathf.RoundToInt(robot.Condition * 100f) + "%"),
                (L.T("stat.zones"), $"x{def.Zones.Front:0.0} / x{def.Zones.Side:0.0} / x{def.Zones.Rear:0.0}"),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                float x = 40f + (i % 2) * 390f, y = -150f - (i / 2) * 54f;
                var k = UiKit.Label("K" + i, p, null, 24, TextAnchor.MiddleLeft, TopLeft, new Vector2(x, y), new Vector2(200f, 46f));
                k.text = lines[i].Item1;
                k.color = UiKit.Muted;
                bool wide = i == lines.Length - 1; // the zone multipliers need more room
                var v = UiKit.Label("V" + i, p, null, wide ? 22 : 26, TextAnchor.MiddleRight, TopLeft, new Vector2(x + (wide ? 120f : 160f), y), new Vector2(wide ? 240f : 200f, 46f));
                v.text = lines[i].Item2;
                v.fontStyle = FontStyle.Bold;
            }

            // Base weapon (part of the robot)
            var bw = GameData.BaseWeapon(def);
            var bwl = UiKit.Label("Base", p, "garage.base_weapon", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -320f), new Vector2(760f, 46f), bw.Name);
            bwl.color = UiKit.Hazard;

            // Two add-on slots
            var fitted = LocalPlayer.FittedTo(robot);
            for (int slot = 0; slot < RobotDef.AddOnSlots; slot++)
            {
                int s = slot;
                var a = slot < fitted.Count ? fitted[slot] : null;
                Slot(p, s, a, new Vector2(40f + slot * 380f, -380f));
            }

            // Upgrade
            bool max = robot.Level >= Upgrades.MaxLevel(def.Tier);
            long cost = max ? 0 : Upgrades.CoinCost(def.Tier, robot.Level);
            var up = UiKit.MakeButton("Upgrade", p, null, () => Upgrade(robot), TopLeft, new Vector2(40f, -620f), new Vector2(500f, 100f), "Icon_upgrade", primary: !max);
            up.GetComponentInChildren<Text>().text = max ? L.T("garage.upgrade.max") : L.T("garage.upgrade", cost.ToString("N0"));
            if (max) UiKit.SetEnabled(up, false);
            UiKit.MakeButton("Paint", p, "garage.paint", OpenPaint, TopLeft, new Vector2(560f, -620f), new Vector2(220f, 100f));

            // Collection along the bottom right
            var robots = LocalPlayer.Data.Robots;
            for (int i = 0; i < robots.Count; i++)
            {
                var r = robots[i];
                bool sel = r.InstanceId == robot.InstanceId;
                var card = UiKit.Img("Robot" + i, Root, sel ? "Slice_tab-selected" : "Slice_tab", BottomRight, new Vector2(-30f - (robots.Count - 1 - i) * 132f, 30f), new Vector2(124f, 150f), raycast: true);
                var b = card.gameObject.AddComponent<Button>();
                b.onClick.AddListener(() => { LocalPlayer.Select(r); Build(); });
                UiKit.Img("Pic", card.rectTransform, Art.Robot(r.Def, "red"), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(116f, 104f));
                var n = UiKit.Label("Name", card.rectTransform, null, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(124f, 30f));
                n.text = r.Def.Name;
                n.color = sel ? UiKit.Hazard : UiKit.TextColour;
            }
            var hint = UiKit.Label("Hint", Root, "garage.drag_hint", 22, TextAnchor.MiddleRight, BottomRight, new Vector2(-40f, 196f), new Vector2(700f, 36f));
            hint.color = UiKit.Muted;
        }

        void Slot(RectTransform p, int slot, AddOnInstance a, Vector2 pos)
        {
            var img = UiKit.Img("Slot" + slot, p, "Slice_tab", TopLeft, pos, new Vector2(360f, 200f), raycast: true);
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => OpenPicker(slot));
            var head = UiKit.Label("Head", img.rectTransform, "garage.slot", 20, TextAnchor.MiddleLeft, TopLeft, new Vector2(20f, -10f), new Vector2(320f, 30f), slot + 1);
            head.color = UiKit.Muted;
            if (a == null)
            {
                var empty = UiKit.Label("Empty", img.rectTransform, "garage.slot_empty", 26, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -10f), new Vector2(320f, 120f));
                empty.color = UiKit.Muted;
                return;
            }
            var d = a.Def;
            string pic = Art.AddOn(d);
            if (pic != null) UiKit.Img("Pic", img.rectTransform, pic, new Vector2(0f, 0.5f), new Vector2(14f, -12f), new Vector2(130f, 130f));
            var n = UiKit.Label("Name", img.rectTransform, null, 26, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(pic != null ? 150f : 20f, 0f), new Vector2(200f, 120f));
            n.text = d.Name;
            n.fontStyle = FontStyle.Bold;
            var k = UiKit.Label("Kind", img.rectTransform, d.Kind == AddOnKind.Shield ? "garage.kind_shield" : "garage.kind_weapon", 20, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(pic != null ? 150f : 20f, 14f), new Vector2(200f, 30f));
            k.color = d.Kind == AddOnKind.Shield ? new Color(0.62f, 0.78f, 1f) : UiKit.Hazard;
        }

        static readonly (string key, uint rgba)[] Trims =
        {
            ("paint.trim.gunmetal", 0x2B2F36FF), ("paint.trim.black", 0x121315FF), ("paint.trim.steel", 0x8A8F96FF), ("paint.trim.gold", 0xC9A227FF),
            ("paint.trim.orange", 0xE06A1BFF), ("paint.trim.lime", 0x7CC242FF), ("paint.trim.purple", 0x6B3FA0FF), ("paint.trim.white", 0xE6E6E6FF),
        };
        static readonly string[] Finishes = { "matte", "satin", "metallic" };

        /// <summary>Paint (GDD 12): trim colour and finish, shown on the 3D robot as you pick.</summary>
        void OpenPaint()
        {
            if (_picker != null) Object.Destroy(_picker);
            var robot = LocalPlayer.SelectedRobot;
            var paint = robot.Paint ?? (robot.Paint = new Customisation());
            var p = UiKit.Panel("Paint", Root, TopLeft, new Vector2(30f, -125f), new Vector2(820f, 760f)).rectTransform;
            _picker = p.gameObject;
            var t = UiKit.Label("Title", p, "garage.paint", 44, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -30f), new Vector2(600f, 60f));
            t.fontStyle = FontStyle.Bold;
            UiKit.IconButton("Close", p, "Icon_close", Build, TopRight, new Vector2(-24f, -20f), new Vector2(84f, 84f));
            var note = UiKit.Label("Note", p, "paint.note", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -100f), new Vector2(740f, 80f));
            note.color = UiKit.Muted;

            UiKit.Label("TrimLabel", p, "paint.trim", 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -190f), new Vector2(600f, 44f));
            for (int i = 0; i < Trims.Length; i++)
            {
                var (key, rgba) = Trims[i];
                bool on = paint.SecondaryColor == rgba;
                var cell = UiKit.Img("Trim" + i, p, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(40f + (i % 4) * 185f, -245f - (i / 4) * 150f), new Vector2(170f, 138f), raycast: true);
                var sw = UiKit.Img("Swatch", cell.rectTransform, null, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(120f, 62f));
                sw.color = Greybox.Hex(rgba);
                var n = UiKit.Label("Name", cell.rectTransform, key, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(160f, 34f));
                n.color = on ? UiKit.Hazard : UiKit.TextColour;
                uint pick = rgba;
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() => { paint.SecondaryColor = pick; LocalPlayer.Save(); OpenPaint(); });
            }

            UiKit.Label("FinishLabel", p, "paint.finish", 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -560f), new Vector2(600f, 44f));
            for (int i = 0; i < Finishes.Length; i++)
            {
                string f = Finishes[i];
                bool on = (paint.FinishId ?? "satin") == f;
                var cell = UiKit.Img("Finish" + i, p, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, new Vector2(40f + i * 248f, -615f), new Vector2(236f, 96f), raycast: true);
                var n = UiKit.Label("Name", cell.rectTransform, "paint.finish." + f, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(230f, 90f));
                n.color = on ? UiKit.Hazard : UiKit.TextColour;
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() => { paint.FinishId = f; LocalPlayer.Save(); OpenPaint(); });
            }
        }

        void OpenPicker(int slot)
        {
            if (_picker != null) Object.Destroy(_picker);
            var robot = LocalPlayer.SelectedRobot;
            var fitted = LocalPlayer.FittedTo(robot);
            var dim = UiKit.Img("Picker", Root, null, Centre, Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.65f);
            _picker = dim.gameObject;
            var p = UiKit.Panel("Panel", dim.rectTransform, Centre, new Vector2(0f, -30f), new Vector2(1500f, 780f)).rectTransform;
            var t = UiKit.Label("Title", p, "garage.pick_title", 40, TextAnchor.MiddleLeft, TopLeft, new Vector2(50f, -36f), new Vector2(1000f, 60f), slot + 1);
            t.fontStyle = FontStyle.Bold;
            UiKit.IconButton("Close", p, "Icon_close", () => { Object.Destroy(_picker); _picker = null; }, TopRight, new Vector2(-30f, -24f), new Vector2(90f, 90f));

            var owned = LocalPlayer.Data.AddOns;
            for (int i = 0; i < owned.Count; i++)
            {
                var inst = owned[i];
                var d = inst.Def;
                bool here = slot < fitted.Count && fitted[slot].InstanceId == inst.InstanceId;
                bool elsewhere = !here && fitted.Exists(f => f.InstanceId == inst.InstanceId);
                bool heavy = !robot.Def.CanMount(d);
                var pos = new Vector2(50f + (i % 4) * 352f, -120f - (i / 4) * 290f);
                var card = UiKit.Img("AddOn" + i, p, here ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, new Vector2(336f, 270f), raycast: true);
                string pic = Art.AddOn(d);
                if (pic != null) UiKit.Img("Pic", card.rectTransform, pic, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(170f, 160f));
                else
                {
                    var sh = UiKit.Label("Shield", card.rectTransform, "garage.covers", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(320f, 110f),
                        L.T("zones." + d.Shield.Covers.ToString().Replace(", ", "_").ToLowerInvariant()));
                    sh.color = new Color(0.62f, 0.78f, 1f);
                }
                var n = UiKit.Label("Name", card.rectTransform, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(320f, 40f));
                n.text = d.Name;
                n.fontStyle = FontStyle.Bold;
                var st = UiKit.Label("State", card.rectTransform, null, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(320f, 36f));
                st.text = heavy ? L.T("garage.too_heavy") : here ? L.T("garage.fitted_here") : elsewhere ? L.T("garage.fitted_other") : L.T("garage.class_" + d.Class.ToString().ToLowerInvariant());
                st.color = heavy ? new Color(1f, 0.45f, 0.38f) : here ? UiKit.Hazard : UiKit.Muted;
                var b = card.gameObject.AddComponent<Button>();
                b.interactable = !heavy && !elsewhere;
                b.onClick.AddListener(() => Fit(slot, here ? null : inst));
            }
            if (slot < fitted.Count)
                UiKit.MakeButton("Remove", p, "garage.remove", () => Fit(slot, null), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(360f, 90f), "Icon_close");
        }

        void Fit(int slot, AddOnInstance inst)
        {
            var robot = LocalPlayer.SelectedRobot;
            var list = LocalPlayer.FittedTo(robot);
            if (inst == null) { if (slot < list.Count) list.RemoveAt(slot); }
            else if (slot < list.Count) list[slot] = inst;
            else list.Add(inst);
            string error = LocalPlayer.Fit(robot, list);
            if (error != null) Router.Toast(error);
            Build();
        }

        void Upgrade(RobotInstance robot)
        {
            string error = LocalPlayer.UpgradeRobot(robot);
            Router.Toast(error ?? L.T("garage.upgraded", robot.Def.Name, robot.Level + 1));
            Build();
        }
    }
}
