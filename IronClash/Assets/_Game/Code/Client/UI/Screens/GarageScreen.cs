using System.Collections.Generic;
using System.Linq;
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
        string _seenRobot;
        readonly HashSet<string> _seenAddOns = new HashSet<string>();

        /// <summary>Back from the shop: a robot may have been bought.</summary>
        public override void OnShown() => Build();

        public override void OnClose()
        {
            GameFlow.Instance.Showcase.Tilted = false;
            GameFlow.Instance.Showcase.TrailPreview = false;
        }

        public override void Build()
        {
            foreach (Transform c in Root) Object.Destroy(c.gameObject);
            _picker = null;
            GameFlow.Instance.Showcase.Tilted = false;
            GameFlow.Instance.Showcase.TrailPreview = false;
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
            var bwl = UiKit.Label("Base", p, "garage.base_weapon", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -320f), new Vector2(760f, 46f), WeaponTraits.WithTrait(bw));
            bwl.color = UiKit.Hazard;
            if (Art.TraitIcon(bw) != null) Art.IconBefore(bwl, Art.TraitIcon(bw), 44f);

            // Two add-on slots
            var fitted = LocalPlayer.FittedTo(robot);
            var fits = Fittings.For(robot.Def, fitted.Select(f => f.Def).ToList());
            ShowFitted(robot, fitted, i => fits[i]?.Rear == true);
            for (int slot = 0; slot < RobotDef.AddOnSlots; slot++)
            {
                int s = slot;
                var a = slot < fitted.Count ? fitted[slot] : null;
                Slot(p, s, a, new Vector2(40f + slot * 380f, -380f), a != null && fits[slot]?.Rear == true);
            }
            LoadoutRow(p, robot);

            // Upgrade
            bool max = robot.Level >= Upgrades.MaxLevel(def.Tier);
            long cost = max ? 0 : Upgrades.CoinCost(def.Tier, robot.Level);
            var up = UiKit.MakeButton("Upgrade", p, null, () => Upgrade(robot), TopLeft, new Vector2(40f, -620f), new Vector2(500f, 100f), "Icon_upgrade", primary: !max);
            up.GetComponentInChildren<Text>().text = max ? L.T("garage.upgrade.max") : L.T("garage.upgrade", cost.ToString("N0"));
            if (max) UiKit.SetEnabled(up, false);
            GuideMark.Add(up.transform, FirstStep.Upgrade);
            var paintButton = UiKit.MakeButton("Paint", p, "garage.paint", OpenPaint, TopLeft, new Vector2(560f, -620f), new Vector2(220f, 100f));
            // Parts, under the panel: the four areas and the worst one's state
            int worstArea = -1;
            float worst = 0f;
            for (int i = 0; i < PartDef.Count; i++)
            {
                var part = LocalPlayer.PartIn(robot, (PartSlot)i);
                float w = part == null ? 1f : part.Wear;
                if (w > worst) { worst = w; worstArea = i; }
            }
            var partsButton = UiKit.MakeButton("Parts", Root, null, () => Router.Push(new PartsScreen(robot)), TopLeft, new Vector2(30f, -895f), new Vector2(820f, 92f), "Icon_wrench");
            var partsText = partsButton.GetComponentInChildren<Text>();
            partsText.text = !LocalPlayer.CanFight(robot) ? L.T("garage.parts_missing")
                : worst >= IronClash.Core.Combat.SimConstants.WearDamaged ? L.T("garage.parts_worn", Items.AreaName((PartSlot)worstArea), Items.WearText(worst))
                : L.T("garage.parts_ok");
            if (worst >= IronClash.Core.Combat.SimConstants.WearDamaged) partsText.color = Items.WearColour(worst);
            GuideMark.Add(paintButton.transform, FirstStep.Paint);

            // Collection along the bottom right
            var robots = LocalPlayer.Data.Robots;
            var locked = new List<RobotDef>();
            foreach (var d in GameData.Robots) if (!LocalPlayer.Owns(d.Id)) locked.Add(d);
            int cards = robots.Count + locked.Count;
            for (int i = 0; i < robots.Count; i++)
            {
                var r = robots[i];
                bool sel = r.InstanceId == robot.InstanceId;
                var card = UiKit.Img("Robot" + i, Root, sel ? "Slice_tab-selected" : "Slice_tab", BottomRight, new Vector2(-30f - (cards - 1 - i) * 132f, 30f), new Vector2(124f, 150f), raycast: true);
                UiKit.Clickable(card, () => { LocalPlayer.Select(r); Build(); });
                UiKit.Img("Pic", card.rectTransform, Art.Robot(r.Def, "red"), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(116f, 104f));
                var n = UiKit.Label("Name", card.rectTransform, null, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(124f, 30f));
                // A second one of the same robot (bought on the Market) is numbered
                int copy = 1;
                for (int k = 0; k < i; k++) if (robots[k].DefId == r.DefId) copy++;
                n.text = copy > 1 ? r.Def.Name + " " + copy : r.Def.Name;
                n.color = sel ? UiKit.Hazard : UiKit.TextColour;
            }
            // Robots still to get: their price, and a tap goes to the shop
            for (int i = 0; i < locked.Count; i++)
            {
                var d = locked[i];
                var card = UiKit.Img("Locked" + i, Root, "Slice_tab", BottomRight, new Vector2(-30f - (locked.Count - 1 - i) * 132f, 30f), new Vector2(124f, 150f), raycast: true);
                UiKit.Clickable(card, () => Router.Push(new ShopScreen(ShopScreen.RobotsTab)));
                UiKit.Img("Pic", card.rectTransform, Art.Robot(d, "red"), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(116f, 104f)).color = new Color(0.35f, 0.38f, 0.42f, 0.8f);
                UiKit.Img("Lock", card.rectTransform, "Icon_lock", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(56f, 56f)).preserveAspect = true;
                UiKit.Img("Coin", card.rectTransform, "Currency_coins", new Vector2(0f, 0f), new Vector2(10f, 6f), new Vector2(34f, 34f));
                var n = UiKit.Label("Price", card.rectTransform, null, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(16f, 8f), new Vector2(90f, 30f));
                n.text = ShopCatalogue.RobotPrice(d).ToString("N0");
                n.color = UiKit.Muted;
            }
            var hint = UiKit.Label("Hint", Root, "garage.drag_hint", 22, TextAnchor.MiddleRight, BottomRight, new Vector2(-40f, 196f), new Vector2(700f, 36f));
            hint.color = UiKit.Muted;
            GuideCard.Add(this, 820f);
        }

        /// <summary>Turns the robot so that what was just fitted can be seen: a blade on the back is hidden from the front.</summary>
        void ShowFitted(RobotInstance robot, List<AddOnInstance> fitted, System.Func<int, bool> rear)
        {
            var show = GameFlow.Instance.Showcase;
            if (_seenRobot != robot.InstanceId) show.Stand();
            else
                for (int i = 0; i < fitted.Count; i++)
                    if (!_seenAddOns.Contains(fitted[i].InstanceId)) { show.Face(rear(i)); break; }
            _seenRobot = robot.InstanceId;
            _seenAddOns.Clear();
            foreach (var a in fitted) _seenAddOns.Add(a.InstanceId);
        }

        void Slot(RectTransform p, int slot, AddOnInstance a, Vector2 pos, bool rear)
        {
            var img = UiKit.Img("Slot" + slot, p, "Slice_tab", TopLeft, pos, new Vector2(360f, 162f), raycast: true);
            UiKit.Clickable(img, () => OpenPicker(slot));
            var head = UiKit.Label("Head", img.rectTransform, "garage.slot", 20, TextAnchor.MiddleLeft, TopLeft, new Vector2(20f, -10f), new Vector2(320f, 30f), slot + 1);
            head.color = UiKit.Muted;
            if (a == null)
            {
                var empty = UiKit.Label("Empty", img.rectTransform, "garage.slot_empty", 26, TextAnchor.MiddleCenter, Centre, new Vector2(0f, -12f), new Vector2(320f, 100f));
                empty.color = UiKit.Muted;
                return;
            }
            var d = a.Def;
            string pic = Art.AddOn(d);
            if (pic != null) UiKit.Img("Pic", img.rectTransform, pic, new Vector2(0f, 0.5f), new Vector2(14f, -14f), new Vector2(104f, 104f));
            var n = UiKit.Label("Name", img.rectTransform, null, 26, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(pic != null ? 132f : 20f, 4f), new Vector2(220f, 90f));
            n.text = d.Name;
            n.fontStyle = FontStyle.Bold;
            var k = UiKit.Label("Kind", img.rectTransform, d.Kind == AddOnKind.Shield ? "garage.kind_shield" : rear ? "garage.hits_behind" : "garage.kind_weapon", 20, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(pic != null ? 132f : 20f, 10f), new Vector2(220f, 30f));
            k.color = d.Kind == AddOnKind.Shield ? new Color(0.62f, 0.78f, 1f) : UiKit.Hazard;
        }

        static readonly string[] PaintTabs = { "paint.tab.colours", "paint.tab.pattern", "paint.tab.stickers", "paint.tab.number", "paint.tab.pose", "paint.tab.flair", "paint.tab.flag" };
        const int PoseTab = 4, FlairTab = 5, FlagTab = 6;
        int _paintTab, _stickerSlot;

        /// <summary>Opens the paint panel on a tab (for autoplay's screen tour).</summary>
        public void ShowPaint(int tab) { _paintTab = tab; OpenPaint(); }

        /// <summary>Paint (GDD 12): trim, finish, pattern, stickers and race number, shown on the 3D robot as you pick.</summary>
        void OpenPaint()
        {
            if (_picker != null) Object.Destroy(_picker);
            var robot = LocalPlayer.SelectedRobot;
            robot.Paint = Cosmetics.Clean(robot.Paint);
            var paint = robot.Paint;
            var p = UiKit.Panel("Paint", Root, TopLeft, new Vector2(30f, -125f), new Vector2(820f, 760f)).rectTransform;
            _picker = p.gameObject;
            // A pose, an underglow and a trail are seen with the robot on its wheels
            GameFlow.Instance.Showcase.Tilted = _paintTab != PoseTab && _paintTab != FlairTab && _paintTab != FlagTab;
            GameFlow.Instance.Showcase.TrailPreview = _paintTab == FlairTab || _paintTab == FlagTab;
            var t = UiKit.Label("Title", p, "garage.paint", 44, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -24f), new Vector2(600f, 60f));
            t.fontStyle = FontStyle.Bold;
            UiKit.IconButton("Close", p, "Icon_close", Build, TopRight, new Vector2(-24f, -20f), new Vector2(84f, 84f));
            for (int i = 0; i < PaintTabs.Length; i++)
            {
                int tab = i;
                var tabCell = Pick(p, "Tab" + i, new Vector2(40f + i * 106f, -112f), new Vector2(102f, 72f), i == _paintTab, () => { _paintTab = tab; OpenPaint(); }, PaintTabs[i], 21);
                var tabName = tabCell.transform.Find("Name").GetComponent<Text>();
                tabName.resizeTextForBestFit = true;
                tabName.resizeTextMinSize = 15;
                tabName.resizeTextMaxSize = 21;
                tabName.rectTransform.sizeDelta = new Vector2(92f, 64f);
            }
            switch (_paintTab)
            {
                case 0: ColourTab(p, paint); break;
                case 1: PatternTab(p, paint); break;
                case 2: StickerTab(p, paint); break;
                case 3: NumberTab(p, paint); break;
                case FlairTab: FlairTabContent(p, paint); break;
                case FlagTab: FlagTabContent(p, paint); break;
                default: PoseTabContent(p, paint); break;
            }
        }

        static Image Pick(RectTransform p, string name, Vector2 pos, Vector2 size, bool on, System.Action act, string key = null, int font = 20)
        {
            var cell = UiKit.Img(name, p, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            UiKit.Clickable(cell, act);
            if (key == null) return cell;
            var n = UiKit.Label("Name", cell.rectTransform, key, font, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            n.color = on ? UiKit.Hazard : UiKit.TextColour;
            return cell;
        }

        void Painted(System.Action change)
        {
            change();
            LocalPlayer.Save();
            OpenPaint();
        }

        static void Heading(RectTransform p, string key, float y)
            => UiKit.Label(key, p, key, 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, y), new Vector2(740f, 40f));

        void Swatches(RectTransform p, uint current, float y, System.Action<uint> pick, bool pattern = false)
        {
            int i = 0;
            foreach (var (_, rgba) in Cosmetics.Colours)
            {
                if (pattern && !Cosmetics.ForPattern(rgba)) continue;
                bool on = rgba == current;
                var cell = Pick(p, "Colour" + i, new Vector2(40f + (i % 8) * 93f, y - (i / 8) * 93f), new Vector2(88f, 88f), on, () => pick(rgba));
                UiKit.Img("Swatch", cell.rectTransform, null, Centre, Vector2.zero, new Vector2(on ? 62f : 56f, on ? 62f : 56f)).color = Greybox.Hex(rgba);
                i++;
            }
        }

        void ColourTab(RectTransform p, Customisation paint)
        {
            Heading(p, "paint.trim", -205f);
            Swatches(p, paint.SecondaryColor, -250f, c => Painted(() => paint.SecondaryColor = c));
            Heading(p, "paint.finish", -450f);
            // Three for every robot, then the mastery finishes, worn once this robot is mastered that far (Appendix A, 7b)
            var robot = LocalPlayer.SelectedRobot;
            int rank = LocalPlayer.MasteryOf(robot.DefId)?.Rank ?? 0;
            for (int i = 0; i < Cosmetics.Finishes.Length; i++)
            {
                string f = Cosmetics.Finishes[i];
                int need = Cosmetics.FinishRank(f);
                bool open = need <= rank, on = paint.FinishId == f;
                var size = new Vector2(140f, 90f);
                var cell = Pick(p, "Finish" + i, new Vector2(40f + i * 147f, -495f), size, on && open,
                    () => { if (open) Painted(() => paint.FinishId = f); else Router.Toast(L.T("paint.finish_locked", need, robot.Def.Name, L.T("paint.finish." + f))); });
                var n = UiKit.Label("Name", cell.rectTransform, "paint.finish." + f, 24, TextAnchor.MiddleCenter, Centre, new Vector2(0f, open ? 0f : 12f), new Vector2(size.x - 10f, 36f));
                n.color = on && open ? UiKit.Hazard : open ? UiKit.TextColour : UiKit.Muted;
                if (need > 0)
                {
                    // the badge it comes with, in the corner
                    MasteryUi.Badge(cell.rectTransform, need, new Vector2(1f, 1f), new Vector2(-4f, -4f), 30f);
                    if (!open)
                    {
                        var needText = UiKit.Label("Need", cell.rectTransform, null, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(size.x - 10f, 24f));
                        needText.text = L.T("paint.finish_need", rank, need);
                        needText.color = UiKit.Hazard;
                        UiKit.Img("Lock", cell.rectTransform, "Icon_lock", new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(24f, 24f));
                    }
                }
            }
            var note = UiKit.Label("Note", p, "paint.note", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -615f), new Vector2(740f, 110f));
            note.color = UiKit.Muted;
        }

        void PatternTab(RectTransform p, Customisation paint)
        {
            for (int i = 0; i < Cosmetics.Patterns.Length; i++)
            {
                string id = Cosmetics.Patterns[i];
                bool on = paint.PatternId == id;
                var cell = Pick(p, "Pattern" + i, new Vector2(40f + (i % 6) * 124f, -205f - (i / 6) * 148f), new Vector2(118f, 140f), on, () => Painted(() => paint.PatternId = id));
                var pic = UiKit.Img("Pic", cell.rectTransform, null, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(86f, 86f));
                pic.color = PracticeSession.PlayerPaint * new Color(0.8f, 0.8f, 0.8f, 1f);
                if (id != "none") Picture(pic.rectTransform, PaintLayout.Pattern(id), new Rect(0f, 0f, 1f, 1f), new Vector2(86f, 86f)).color = Greybox.Hex(paint.AccentColor);
                var n = UiKit.Label("Name", cell.rectTransform, "paint.pattern." + id, 18, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(116f, 28f));
                n.color = on ? UiKit.Hazard : UiKit.TextColour;
            }
            Heading(p, "paint.pattern_colour", -505f);
            Swatches(p, paint.AccentColor, -550f, c => Painted(() => paint.AccentColor = c), pattern: true);
        }

        void StickerTab(RectTransform p, Customisation paint)
        {
            for (int i = 0; i < Cosmetics.StickerSlots; i++)
            {
                int slot = i;
                Pick(p, "Place" + i, new Vector2(40f + i * 248f, -205f), new Vector2(240f, 80f), i == _stickerSlot, () => { _stickerSlot = slot; OpenPaint(); }, "paint.place." + i, 24);
            }
            for (int i = 0; i <= Cosmetics.Stickers.Length; i++)
            {
                string id = i == 0 ? "" : Cosmetics.Stickers[i - 1];
                var cell = Pick(p, "Sticker" + i, new Vector2(40f + (i % 7) * 106f, -305f - (i / 7) * 106f), new Vector2(100f, 100f), paint.DecalIds[_stickerSlot] == id,
                    () => Painted(() => paint.DecalIds[_stickerSlot] = id), i == 0 ? "paint.none" : null, 20);
                if (i > 0) Picture(cell.rectTransform, PaintLayout.Sheet, PaintLayout.Uv(PaintLayout.Cell(id)), new Vector2(82f, 82f));
            }
            var note = UiKit.Label("Note", p, "paint.sticker_note", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -635f), new Vector2(740f, 80f));
            note.color = UiKit.Muted;
        }

        /// <summary>
        /// Victory: the pose the robot strikes when it wins, and its horn (README 7m), heard then and at each knockout it scores
        /// in a brawl. Picking a pose plays it here with the horn; picking a horn sounds it. Horns are earned like the rest of
        /// the flair: a locked one says what earns it, and still plays when tapped so it can be heard before it is won.
        /// </summary>
        void PoseTabContent(RectTransform p, Customisation paint)
        {
            Heading(p, "paint.pose_heading", -196f);
            var poses = Cosmetics.Poses;
            for (int i = 0; i < poses.Length; i++)
            {
                string id = poses[i];
                bool on = paint.PoseId == id;
                var size = new Vector2(179f, 132f);
                var cell = Pick(p, "Pose" + i, new Vector2(40f + i * 187f, -240f), size, on, () =>
                {
                    Painted(() => paint.PoseId = id);
                    GameFlow.Instance.Showcase.PlayPose(id, paint.HornId);
                });
                var n = UiKit.Label("Name", cell.rectTransform, "paint.pose." + id, 26, TextAnchor.UpperLeft, TopLeft, new Vector2(14f, -10f), new Vector2(155f, 38f));
                n.fontStyle = FontStyle.Bold;
                n.color = on ? UiKit.Hazard : UiKit.TextColour;
                var d = UiKit.Label("What", cell.rectTransform, "paint.pose." + id + ".what", 18, TextAnchor.UpperLeft, TopLeft, new Vector2(14f, -50f), new Vector2(155f, 76f));
                d.color = UiKit.Muted;
            }

            var progress = LocalPlayer.FlairProgress;
            Heading(p, "paint.horn_heading", -392f);
            for (int i = 0; i < Flair.Horns.Length; i++)
            {
                var item = Flair.Horns[i];
                bool open = Flair.Unlocked(item, progress), on = paint.HornId == item.Id;
                var size = new Vector2(179f, 112f);
                var cell = Pick(p, "Horn" + i, new Vector2(40f + (i % 4) * 187f, -436f - (i / 4) * 120f), size, on, () =>
                {
                    if (open) Painted(() => paint.HornId = item.Id);
                    else Router.Toast(FlairUi.How("horn." + item.Id));
                    GameAudio.Horn(item.Id, 0.8f);
                });
                if (item.Id != Flair.None)
                {
                    var c = on ? UiKit.Hazard : UiKit.TextColour;
                    FlairUi.HornPicture(cell.rectTransform, item.Id, new Vector2(0f, open ? 18f : 26f), new Vector2(132f, open ? 46f : 34f),
                        open ? c : new Color(c.r, c.g, c.b, 0.3f));
                }
                FlairCellText(cell.rectTransform, size, FlairUi.Name("horn." + item.Id, bare: true), item, open, on, progress);
            }
            var note = UiKit.Label("Note", p, "paint.pose_note", 20, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -680f), new Vector2(740f, 60f));
            note.color = UiKit.Muted;
        }

        /// <summary>
        /// Flair (Appendix A, 7c): the underglow and the trail, seen by everyone in the fight. Each is earned by playing;
        /// a locked one says what earns it and how far along the player is, and tapping it says so in full.
        /// </summary>
        void FlairTabContent(RectTransform p, Customisation paint)
        {
            var progress = LocalPlayer.FlairProgress;
            Heading(p, "paint.flair.glow", -190f);
            var note = UiKit.Label("Note", p, "paint.flair.note", 19, TextAnchor.MiddleRight, TopLeft, new Vector2(330f, -190f), new Vector2(450f, 40f));
            note.color = UiKit.Muted;
            for (int i = 0; i < Flair.Glows.Length; i++)
            {
                var item = Flair.Glows[i];
                bool open = Flair.Unlocked(item, progress), on = paint.GlowId == item.Id;
                var size = new Vector2(140f, 112f);
                var cell = Pick(p, "Glow" + i, new Vector2(40f + (i % 5) * 148f, -236f - (i / 5) * 120f), size, on,
                    () => { if (open) Painted(() => paint.GlowId = item.Id); else Router.Toast(FlairUi.How("glow." + item.Id)); });
                if (item.Rgba != 0)
                {
                    var pic = Picture(cell.rectTransform, RobotView.UnderglowTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(92f, 56f));
                    pic.rectTransform.anchoredPosition = new Vector2(0f, 20f);
                    var c = Greybox.Hex(item.Rgba);
                    pic.color = open ? c : new Color(c.r, c.g, c.b, 0.3f);
                }
                FlairCellText(cell.rectTransform, size, FlairUi.Name("glow." + item.Id, bare: true), item, open, on, progress);
            }
            Heading(p, "paint.flair.trail", -480f);
            for (int i = 0; i < Flair.Trails.Length; i++)
            {
                var item = Flair.Trails[i];
                bool open = Flair.Unlocked(item, progress), on = paint.TrailId == item.Id;
                var size = new Vector2(180f, 104f);
                var cell = Pick(p, "Trail" + i, new Vector2(40f + (i % 4) * 186f, -526f - (i / 4) * 112f), size, on,
                    () => { if (open) Painted(() => paint.TrailId = item.Id); else Router.Toast(FlairUi.How("trail." + item.Id)); });
                FlairCellText(cell.rectTransform, size, FlairUi.Name("trail." + item.Id, bare: true), item, open, on, progress);
            }
        }

        /// <summary>The flag on its mast (Appendix A, 7c): seen by everyone in the fight, each earned by playing.</summary>
        void FlagTabContent(RectTransform p, Customisation paint)
        {
            var progress = LocalPlayer.FlairProgress;
            Heading(p, "paint.flag.heading", -190f);
            var note = UiKit.Label("Note", p, "paint.flair.note", 19, TextAnchor.MiddleRight, TopLeft, new Vector2(330f, -190f), new Vector2(450f, 40f));
            note.color = UiKit.Muted;
            for (int i = 0; i < Flair.Flags.Length; i++)
            {
                var item = Flair.Flags[i];
                bool open = Flair.Unlocked(item, progress), on = paint.FlagId == item.Id;
                var size = new Vector2(179f, 156f);
                var cell = Pick(p, "Flag" + i, new Vector2(40f + (i % 4) * 187f, -236f - (i / 4) * 164f), size, on,
                    () => { if (open) Painted(() => paint.FlagId = item.Id); else Router.Toast(FlairUi.How("flag." + item.Id)); });
                var tex = RobotView.FlagTexture(item.Id);
                if (tex != null)
                {
                    var pic = Picture(cell.rectTransform, tex, new Rect(0f, 0f, 1f, 1f), new Vector2(136f, 85f));
                    pic.rectTransform.anchoredPosition = new Vector2(0f, open ? 22f : 30f);
                    pic.color = open ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                }
                FlairCellText(cell.rectTransform, size, FlairUi.Name("flag." + item.Id, bare: true), item, open, on, progress);
            }
        }

        /// <summary>A flair cell's name, and for a locked one a lock and what earns it with how far along the player is.</summary>
        static void FlairCellText(RectTransform cell, Vector2 size, string name, Flair.Item item, bool open, bool on, Flair.Progress progress)
        {
            var n = UiKit.Label("Name", cell, null, 21, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, open ? 8f : 30f), new Vector2(size.x - 12f, 30f));
            n.text = name;
            n.color = on ? UiKit.Hazard : open ? UiKit.TextColour : UiKit.Muted;
            if (on) n.fontStyle = FontStyle.Bold;
            if (open) return;
            var need = UiKit.Label("Need", cell, null, 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(size.x - 12f, 24f));
            need.text = FlairUi.Need(item, progress);
            need.color = UiKit.Hazard;
            UiKit.Img("Lock", cell, "Icon_lock", new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(26f, 26f));
        }

        void NumberTab(RectTransform p, Customisation paint)
        {
            var shown = UiKit.Label("Number", p, null, 90, TextAnchor.MiddleCenter, TopLeft, new Vector2(40f, -250f), new Vector2(300f, 140f));
            shown.text = paint.NumberPlate == "" ? "-" : paint.NumberPlate;
            shown.fontStyle = FontStyle.Bold;
            var note = UiKit.Label("Note", p, "paint.number_note", 22, TextAnchor.UpperLeft, TopLeft, new Vector2(40f, -430f), new Vector2(300f, 220f));
            note.color = UiKit.Muted;
            for (int i = 0; i < 12; i++)
            {
                var pos = new Vector2(380f + (i % 3) * 135f, -215f - (i / 3) * 125f);
                var size = new Vector2(128f, 118f);
                if (i == 9) Pick(p, "Clear", pos, size, false, () => Painted(() => paint.NumberPlate = ""), "paint.none", 24);
                else if (i == 11) Pick(p, "Back", pos, size, false, () => Painted(() => paint.NumberPlate = paint.NumberPlate == "" ? "" : paint.NumberPlate.Substring(0, paint.NumberPlate.Length - 1)), "paint.back", 24);
                else
                {
                    string d = i == 10 ? "0" : (i + 1).ToString();
                    var cell = Pick(p, "Key" + d, pos, size, false, () => Painted(() => { if (paint.NumberPlate.Length < Cosmetics.NumberDigits) paint.NumberPlate += d; }));
                    var n = UiKit.Label("Digit", cell.rectTransform, null, 48, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
                    n.text = d;
                    n.fontStyle = FontStyle.Bold;
                }
            }
        }

        static RawImage Picture(RectTransform parent, Texture tex, Rect uv, Vector2 size)
        {
            var img = UiKit.Rect("Picture", parent, Centre, Vector2.zero, size).gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.uvRect = uv;
            img.raycastTarget = false;
            return img;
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

            // One card per item and tier: the copy in this slot, or one this robot does not carry yet. What does not exist for this
            // robot is left out; what is only too heavy for it is shown, and says so
            var stacks = LocalPlayer.Data.AddOns.Where(a => robot.Def.CanMount(a.Def) || robot.Def.TooHeavy(a.Def.Class)).GroupBy(a => a.DefId).ToList();
            if (stacks.Count == 0) UiKit.Label("None", p, "garage.none_fit", 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(1200f, 60f)).color = UiKit.Muted;
            var list = UiKit.Scroll("List", p, 40f, 115f, 1432f, 125f, (stacks.Count + 3) / 4 * 290f);
            for (int i = 0; i < stacks.Count; i++)
            {
                var copies = stacks[i];
                bool here = slot < fitted.Count && fitted[slot].DefId == copies.Key;
                var inst = here ? fitted[slot] : copies.FirstOrDefault(a => !fitted.Exists(f => f.InstanceId == a.InstanceId)) ?? copies.First();
                var d = inst.Def;
                bool elsewhere = !here && fitted.Exists(f => f.InstanceId == inst.InstanceId);
                bool heavy = robot.Def.TooHeavy(d.Class);
                // Beside what the other slot holds: some weapons go to the back of the robot, and strike behind it
                var beside = fitted.Where((f, k) => k != slot).Select(f => f.Def).Append(d).ToList();
                bool rear = !heavy && Fittings.For(robot.Def, beside)[beside.Count - 1].Rear;
                var pos = new Vector2(10f + (i % 4) * 352f, -5f - (i / 4) * 290f);
                var card = UiKit.Img("AddOn" + i, list, here ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, new Vector2(336f, 270f), raycast: true);
                string pic = Art.AddOn(d);
                if (pic != null) UiKit.Img("Pic", card.rectTransform, pic, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(170f, 160f));
                else
                {
                    var sh = UiKit.Label("Shield", card.rectTransform, "garage.covers", 22, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(320f, 110f),
                        L.T("zones." + d.Shield.Covers.ToString().Replace(", ", "_").ToLowerInvariant()));
                    sh.color = new Color(0.62f, 0.78f, 1f);
                }
                var n = UiKit.Label("Name", card.rectTransform, null, 26, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(320f, 40f));
                n.text = copies.Count() > 1 ? $"{d.Name} ×{copies.Count()}" : d.Name;
                n.fontStyle = FontStyle.Bold;
                if (d.Tier > 0) UiKit.Img("Tier", card.rectTransform, Art.Rarity(d.Tier), TopLeft, new Vector2(10f, -10f), new Vector2(56f, 56f));
                var st = UiKit.Label("State", card.rectTransform, null, 20, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(320f, 36f));
                st.text = heavy ? L.T("garage.too_heavy") : here ? L.T("garage.fitted_here") : elsewhere ? L.T("garage.fitted_other") : rear ? L.T("garage.hits_behind") : L.T("garage.class_" + d.Class.ToString().ToLowerInvariant());
                st.color = heavy ? new Color(1f, 0.45f, 0.38f) : here ? UiKit.Hazard : UiKit.Muted;
                UiKit.Clickable(card, () => Fit(slot, here ? null : inst)).interactable = !heavy && !elsewhere;
            }
            if (slot < fitted.Count)
                UiKit.MakeButton("Remove", p, "garage.remove", () => Fit(slot, null), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(360f, 90f), "Icon_close");
        }

        /// <summary>Under the slots: the three saved sets of add-ons, and a button that fits the strongest ones owned.</summary>
        void LoadoutRow(RectTransform p, RobotInstance robot)
        {
            Loadouts.Ensure(robot);
            var head = UiKit.Label("SetsHead", p, "garage.loadout", 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -556f), new Vector2(130f, 52f));
            head.color = UiKit.Muted;
            for (int i = 0; i < Loadouts.Sets; i++)
            {
                int set = i;
                bool on = robot.ActiveLoadout == i;
                var cell = Pick(p, "Set" + i, new Vector2(170f + i * 76f, -556f), new Vector2(70f, 52f), on, () => UseSet(robot, set));
                var n = UiKit.Label("N", cell.rectTransform, null, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, new Vector2(70f, 52f));
                n.text = (i + 1).ToString();
                n.fontStyle = FontStyle.Bold;
                n.color = on ? UiKit.Hazard : UiKit.TextColour;
            }
            UiKit.MakeButton("Best", p, "garage.equip_best", () => EquipBest(robot), TopLeft, new Vector2(420f, -556f), new Vector2(360f, 52f));
        }

        void UseSet(RobotInstance robot, int set)
        {
            if (robot.ActiveLoadout == set) return;
            int dropped = LocalPlayer.UseLoadout(robot, set);
            Router.Toast(dropped > 0 ? L.T("garage.loadout_missing", set + 1, dropped) : L.T("garage.loadout_on", set + 1));
            Build();
        }

        void EquipBest(RobotInstance robot)
        {
            int changed = LocalPlayer.EquipBest(robot);
            Router.Toast(changed > 0 ? L.T("garage.best_fitted", changed)
                : LocalPlayer.FittedTo(robot).Count == 0 ? L.T("garage.best_none") : L.T("garage.best_already"));
            Build();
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
