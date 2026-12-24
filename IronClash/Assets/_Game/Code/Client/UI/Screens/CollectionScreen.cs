using System.Linq;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The Collection book (README.md, Appendix A, 7f): the seven sets of things earned by playing down the left, how far along
    /// each is and a marker when a prize waits; the chosen set's pieces on the right, each with what earns it when it is still
    /// missing, and the set's two prizes (half, whole) and the whole book's to claim. Reached from the Profile.
    /// </summary>
    public sealed class CollectionScreen : UiScreen
    {
        public override string Background => "Bg_crew";
        static int _set;

        public CollectionScreen() { }
        /// <summary>Opens on one set (autoplay's tour).</summary>
        public CollectionScreen(int set) { _set = set; }

        const float ListX = 60f, ListW = 560f, CardH = 108f, CardStep = 120f, Top = -200f;
        const float PanelX = 650f, PanelW = 1210f;

        public override void Build()
        {
            Hub.Clear(Root);
            Hub.Title(Root, "collection.title");
            var sets = LocalPlayer.CollectionSets;
            var claimed = LocalPlayer.Data.CollectionClaimed;
            var waiting = Collection.Claimable(sets, claimed);
            var (have, total) = Collection.Totals(sets);
            Hub.Small(Root, L.T("collection.summary", have, total, Mathf.RoundToInt(100f * have / Mathf.Max(1, total))), 26, TopRight,
                new Vector2(-60f, -128f), new Vector2(900f, 50f), UiKit.Hazard, TextAnchor.MiddleRight);

            for (int i = 0; i < sets.Count; i++)
            {
                var s = sets[i];
                int idx = i;
                var card = Hub.Card(Root, "Set" + i, TopLeft, new Vector2(ListX, Top - i * CardStep), new Vector2(ListW, CardH), i == _set,
                    () => { _set = idx; Build(); }).rectTransform;
                SetIcon(card, s.Set, new Vector2(16f, -14f), 88f);
                var name = Hub.Small(card, SetName(s.Set), 28, TopLeft, new Vector2(120f, -12f), new Vector2(300f, 40f), i == _set ? UiKit.Hazard : UiKit.TextColour, TextAnchor.MiddleLeft);
                name.fontStyle = FontStyle.Bold;
                Fit(name, 20);
                Hub.Small(card, $"{s.Have} / {s.Total}", 26, TopRight, new Vector2(-24f, -12f), new Vector2(120f, 40f), s.Done ? UiKit.Hazard : UiKit.TextColour, TextAnchor.MiddleRight);
                Bar(card, new Vector2(120f, -66f), 410f, s.Have / (float)Mathf.Max(1, s.Total), s.Half / (float)Mathf.Max(1, s.Total));
                if (waiting.Any(k => Collection.SetOf(k) == s.Set))
                    UiKit.Img("Badge", card, "Icon_notification-dot", new Vector2(1f, 1f), new Vector2(12f, 12f), new Vector2(46f, 46f)).preserveAspect = true;
            }

            var chosen = sets[Mathf.Clamp(_set, 0, sets.Count - 1)];
            var panel = UiKit.Panel("Set", Root, TopLeft, new Vector2(PanelX, Top), new Vector2(PanelW, 880f)).rectTransform;
            var head = Hub.Small(panel, SetName(chosen.Set), 34, TopLeft, new Vector2(40f, -26f), new Vector2(560f, 50f), UiKit.TextColour, TextAnchor.MiddleLeft);
            head.fontStyle = FontStyle.Bold;
            Hub.Small(panel, L.T("collection.how." + Key(chosen.Set)), 21, TopLeft, new Vector2(40f, -76f), new Vector2(1130f, 34f), UiKit.Muted, TextAnchor.MiddleLeft);

            // The set's two prizes
            Milestone(panel, Collection.Key(chosen.Set, false), L.T("collection.half", chosen.Half), chosen.HalfDone, chosen.Half - chosen.Have, Collection.HalfPrize, claimed, new Vector2(40f, -120f));
            Milestone(panel, Collection.Key(chosen.Set, true), L.T("collection.whole", chosen.Total), chosen.Done, chosen.Total - chosen.Have, Collection.SetPrize, claimed, new Vector2(620f, -120f));

            // The pieces: six to a row
            var progress = LocalPlayer.FlairProgress;
            for (int i = 0; i < chosen.Entries.Count; i++)
            {
                var e = chosen.Entries[i];
                var pos = new Vector2(40f + (i % 6) * 190f, -236f - (i / 6) * 206f);
                Tile(panel, chosen.Set, e, pos, progress);
            }

            // The whole book
            bool book = sets.All(x => x.Done);
            Milestone(panel, Collection.Book, L.T("collection.book", total), book, total - have, Collection.BookPrize, claimed, new Vector2(40f, -770f), wide: true);
        }

        static string Key(Collection.Set set) => set.ToString().ToLowerInvariant();
        static string SetName(Collection.Set set) => L.T("collection.set." + Key(set));

        void Milestone(RectTransform parent, string key, string label, bool reached, int left, Collection.Prize prize, System.Collections.Generic.ICollection<string> claimed,
            Vector2 at, bool wide = false)
        {
            float w = wide ? 1130f : 550f;
            bool got = claimed.Contains(key);
            var plate = UiKit.Img("Milestone_" + key, parent, reached && !got ? "Slice_tab-selected" : "Slice_tab", TopLeft, at, new Vector2(w, 92f)).rectTransform;
            var l = Hub.Small(plate, label, 22, TopLeft, new Vector2(20f, -8f), new Vector2(w - 230f, 36f), reached ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleLeft);
            Fit(l, 16);
            // What it pays
            UiKit.Img("Coins", plate, Hub.CurrencyIcon(IronClash.Core.Economy.Currency.Coins), TopLeft, new Vector2(18f, -46f), new Vector2(36f, 36f)).preserveAspect = true;
            var pay = Hub.Small(plate, "+" + prize.Coins.ToString("N0"), 22, TopLeft, new Vector2(58f, -46f), new Vector2(90f, 36f), UiKit.Hazard, TextAnchor.MiddleLeft);
            if (prize.SpecialCash > 0)
            {
                UiKit.Img("Cash", plate, Hub.CurrencyIcon(IronClash.Core.Economy.Currency.SpecialCash), TopLeft, new Vector2(150f, -46f), new Vector2(36f, 36f)).preserveAspect = true;
                Hub.Small(plate, "+" + prize.SpecialCash.ToString("N0"), 22, TopLeft, new Vector2(190f, -46f), new Vector2(80f, 36f), UiKit.Hazard, TextAnchor.MiddleLeft);
            }
            if (got) pay.color = UiKit.Muted;
            var right = new Vector2(-14f, 0f);
            if (reached && !got)
            {
                var b = UiKit.MakeButton("Claim", plate, "collection.claim", () => Claim(key), new Vector2(1f, 0.5f), right, new Vector2(196f, 70f), primary: true);
                b.name = "Claim_" + key;
            }
            else
                Hub.Small(plate, got ? L.T("collection.claimed") : L.T("collection.left", left), 22, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(200f, 40f),
                    got ? UiKit.Muted : UiKit.TextColour, TextAnchor.MiddleRight);
        }

        void Claim(string key)
        {
            if (!LocalPlayer.ClaimCollection(key, out var prize)) return;
            Router.Toast(prize.SpecialCash > 0
                ? L.T("collection.claimed_toast2", prize.Coins.ToString("N0"), prize.SpecialCash.ToString("N0"))
                : L.T("collection.claimed_toast", prize.Coins.ToString("N0")), Hub.CurrencyIcon(IronClash.Core.Economy.Currency.Coins));
            Build();
        }

        /// <summary>One piece: its picture, its name, and when it is missing a lock and what earns it.</summary>
        void Tile(RectTransform parent, Collection.Set set, Collection.Entry e, Vector2 pos, Flair.Progress progress)
        {
            var size = new Vector2(180f, 196f);
            var tile = UiKit.Img("Piece_" + e.Id, parent, e.Have ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true).rectTransform;
            UiKit.Clickable(tile.GetComponent<Image>(), () => Router.Toast(e.Have ? L.T("collection.have_toast", Name(set, e.Id)) : L.T("collection.how_toast", Name(set, e.Id), How(set, e, progress))));
            float dim = e.Have ? 1f : 0.35f;
            var at = new Vector2(0f, 38f);
            switch (set)
            {
                case Collection.Set.Trophies when Art.Trophy(GameData.Robot(e.Id)) != "Icon_trophy":
                {
                    // The owner's trophy, greyed until it is won
                    var pic = UiKit.Img("Pic", tile, Art.Trophy(GameData.Robot(e.Id)), Centre, at, new Vector2(120f, 120f));
                    pic.preserveAspect = true;
                    pic.color = e.Have ? Color.white : new Color(0.32f, 0.33f, 0.36f, 0.75f);
                    break;
                }
                case Collection.Set.Robots:
                case Collection.Set.Trophies:
                {
                    var r = GameData.Robot(e.Id);
                    var pic = UiKit.Img("Pic", tile, Art.Robot(r, set == Collection.Set.Trophies ? "blue" : "red"), Centre, at, new Vector2(150f, 112f));
                    pic.preserveAspect = true;
                    pic.color = new Color(1f, 1f, 1f, dim);
                    if (set == Collection.Set.Trophies)
                    {
                        var cup = UiKit.Img("Cup", tile, "Icon_trophy", new Vector2(0f, 1f), new Vector2(8f, -8f), new Vector2(44f, 44f));
                        cup.preserveAspect = true;
                        cup.color = e.Have ? Color.white : new Color(0.45f, 0.47f, 0.5f, 0.7f);
                    }
                    break;
                }
                case Collection.Set.Glows:
                {
                    var item = Flair.Glow(e.Id);
                    var pic = Picture(tile, RobotView.UnderglowTexture, new Vector2(130f, 80f));
                    pic.rectTransform.anchoredPosition = at;
                    var c = Greybox.Hex(item.Rgba);
                    pic.color = new Color(c.r, c.g, c.b, dim);
                    break;
                }
                case Collection.Set.Trails:
                {
                    // A streak of the trail's colour, thinning out behind
                    var c = TrailColour(e.Id);
                    for (int k = 0; k < 4; k++)
                    {
                        var dash = UiKit.Img("Streak" + k, tile, null, Centre, at + new Vector2(-48f + k * 34f, (k % 2) * 8f - 4f), new Vector2(28f - k * 4f, 12f - k * 2f));
                        dash.color = new Color(c.r, c.g, c.b, dim * (1f - k * 0.2f));
                    }
                    break;
                }
                case Collection.Set.Flags:
                {
                    var tex = RobotView.FlagTexture(e.Id);
                    if (tex != null)
                    {
                        var pic = Picture(tile, tex, new Vector2(136f, 85f));
                        pic.rectTransform.anchoredPosition = at;
                        pic.color = new Color(1f, 1f, 1f, dim);
                    }
                    break;
                }
                case Collection.Set.Horns:
                    FlairUi.HornPicture(tile, e.Id, at, new Vector2(140f, 70f), new Color(UiKit.Hazard.r, UiKit.Hazard.g, UiKit.Hazard.b, dim));
                    break;
                case Collection.Set.Moves:
                {
                    var w = (WeaponType)System.Enum.Parse(typeof(WeaponType), e.Id);
                    var pic = UiKit.Img("Pic", tile, FinishersScreen.Picture(w), Centre, at, new Vector2(130f, 100f));
                    pic.preserveAspect = true;
                    pic.color = new Color(1f, 1f, 1f, dim);
                    break;
                }
            }
            var n = Hub.Small(tile, Name(set, e.Id), 20, new Vector2(0.5f, 0f), new Vector2(0f, e.Have ? 14f : 44f), new Vector2(size.x - 14f, 30f),
                e.Have ? UiKit.TextColour : UiKit.Muted, TextAnchor.MiddleCenter);
            n.fontStyle = FontStyle.Bold;
            Fit(n, 14);
            if (e.Have) return;
            var need = Hub.Small(tile, Short(set, e, progress), 16, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(size.x - 14f, 28f), UiKit.Hazard, TextAnchor.MiddleCenter);
            Fit(need, 12);
            var lockIcon = UiKit.Img("Lock", tile, "Icon_lock", new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(26f, 26f));
            lockIcon.preserveAspect = true;
        }

        static string Name(Collection.Set set, string id)
        {
            switch (set)
            {
                case Collection.Set.Robots: return GameData.Robot(id).Name;
                case Collection.Set.Trophies: return L.T("collection.titan", GameData.Robot(id).Name);
                case Collection.Set.Glows: return FlairUi.Name("glow." + id, bare: true);
                case Collection.Set.Trails: return FlairUi.Name("trail." + id, bare: true);
                case Collection.Set.Flags: return FlairUi.Name("flag." + id, bare: true);
                case Collection.Set.Horns: return FlairUi.Name("horn." + id, bare: true);
                default: return L.T("finisher2." + id.ToLowerInvariant());
            }
        }

        /// <summary>Short, under a missing piece: what earns it and how far along ("4/10 wins").</summary>
        static string Short(Collection.Set set, Collection.Entry e, Flair.Progress p)
        {
            switch (set)
            {
                case Collection.Set.Robots: return L.T("collection.need.robot");
                case Collection.Set.Trophies: return L.T("collection.need.trophy");
                case Collection.Set.Glows: return FlairUi.Need(Flair.Glow(e.Id), p);
                case Collection.Set.Trails: return FlairUi.Need(Flair.Trail(e.Id), p);
                case Collection.Set.Flags: return FlairUi.Need(Flair.Flag(e.Id), p);
                case Collection.Set.Horns: return FlairUi.Need(Flair.Horn(e.Id), p);
                default:
                {
                    var w = (WeaponType)System.Enum.Parse(typeof(WeaponType), e.Id);
                    return L.T("collection.need.move", Finishers.Landed(LocalPlayer.Data.Finishers, w), Finishers.UnlockAt);
                }
            }
        }

        /// <summary>In full, for the message a tap on a missing piece shows.</summary>
        static string How(Collection.Set set, Collection.Entry e, Flair.Progress p)
        {
            switch (set)
            {
                case Collection.Set.Robots: return L.T("collection.how_robot");
                case Collection.Set.Trophies: return L.T("collection.how_trophy");
                case Collection.Set.Moves:
                {
                    var w = (WeaponType)System.Enum.Parse(typeof(WeaponType), e.Id);
                    return L.T("collection.how_move", Finishers.UnlockAt, GameData.Weapon(w).Name, Finishers.Landed(LocalPlayer.Data.Finishers, w));
                }
                default:
                {
                    var item = set == Collection.Set.Glows ? Flair.Glow(e.Id) : set == Collection.Set.Trails ? Flair.Trail(e.Id)
                        : set == Collection.Set.Horns ? Flair.Horn(e.Id) : Flair.Flag(e.Id);
                    return FlairUi.Earn(item); // an event flag names its weekend; what everyone has needs nothing
                }
            }
        }

        static void SetIcon(RectTransform parent, Collection.Set set, Vector2 at, float size)
        {
            switch (set)
            {
                case Collection.Set.Glows:
                {
                    var pic = Picture(parent, RobotView.UnderglowTexture, new Vector2(size, size * 0.6f));
                    pic.rectTransform.anchorMin = pic.rectTransform.anchorMax = TopLeft;
                    pic.rectTransform.pivot = TopLeft;
                    pic.rectTransform.anchoredPosition = at + new Vector2(0f, -size * 0.2f);
                    pic.color = Greybox.Hex(Flair.Glow("violet").Rgba);
                    return;
                }
                case Collection.Set.Flags:
                {
                    var pic = Picture(parent, RobotView.FlagTexture("chequered"), new Vector2(size, size * 0.62f));
                    pic.rectTransform.anchorMin = pic.rectTransform.anchorMax = TopLeft;
                    pic.rectTransform.pivot = TopLeft;
                    pic.rectTransform.anchoredPosition = at + new Vector2(0f, -size * 0.19f);
                    return;
                }
                case Collection.Set.Horns:
                {
                    // A box the icon's size, the klaxon's loudness drawn in it
                    var box = UiKit.Img("Icon", parent, null, TopLeft, at, new Vector2(size, size));
                    box.color = Color.clear;
                    FlairUi.HornPicture(box.rectTransform, Flair.DefaultHorn, Vector2.zero, new Vector2(size, size * 0.6f), UiKit.Hazard);
                    return;
                }
            }
            string icon = set == Collection.Set.Robots ? "Icon_robots" : set == Collection.Set.Trails ? "Icon_speed-up" : set == Collection.Set.Moves ? "Icon_weapons" : "Icon_trophy";
            UiKit.Img("Icon", parent, icon, TopLeft, at, new Vector2(size, size)).preserveAspect = true;
        }

        /// <summary>A trail's look in one colour, for its tile (most trails take the underglow's colour in the fight).</summary>
        static Color TrailColour(string id)
        {
            switch (id)
            {
                case "dust": return new Color(0.62f, 0.55f, 0.45f);
                case "sparks": return new Color(1f, 0.9f, 0.55f);
                case "steam": return new Color(0.85f, 0.88f, 0.92f);
                case "embers": return new Color(1f, 0.45f, 0.1f);
                case "flames": return new Color(1f, 0.3f, 0.08f);
                default: return Greybox.Hex(Flair.TrailColour(id, Flair.None));
            }
        }

        static void Bar(RectTransform parent, Vector2 at, float width, float k, float half)
        {
            var bar = UiKit.Img("Bar", parent, null, TopLeft, at, new Vector2(width, 16f));
            bar.color = new Color(0f, 0f, 0f, 0.5f);
            if (k > 0f) UiKit.Img("Fill", bar.rectTransform, null, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width * Mathf.Clamp01(k), 16f)).color = UiKit.Hazard;
            // The half-way mark
            UiKit.Img("Half", bar.rectTransform, null, new Vector2(0f, 0.5f), new Vector2(width * half - 1f, 0f), new Vector2(3f, 26f)).color = new Color(1f, 1f, 1f, 0.6f);
        }

        static RawImage Picture(RectTransform parent, Texture tex, Vector2 size)
        {
            var img = UiKit.Rect("Picture", parent, Centre, Vector2.zero, size).gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        static void Fit(Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = t.fontSize;
        }
    }
}
