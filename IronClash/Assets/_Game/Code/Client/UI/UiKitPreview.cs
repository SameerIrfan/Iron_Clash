using UnityEngine;

namespace IronClash.Client.UI
{
    /// <summary>
    /// A specimen sheet of the UI kit (autoplay -uikitshot): background, panel, buttons in each state, a tab row,
    /// currencies, rarity badges, icons and an avatar, so the menu kit's import (borders, sharpness) can be checked
    /// before screens are built from it.
    /// </summary>
    public static class UiKitPreview
    {
        public static GameObject Build()
        {
            var safe = UiKit.MakeScreen("UiKitPreview", 50);
            var canvas = (RectTransform)safe.parent;
            var bg = UiKit.Img("Background", canvas, "Bg_title", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Stretch(bg.rectTransform);
            bg.preserveAspect = false;
            bg.transform.SetAsFirstSibling();

            var c = new Vector2(0.5f, 0.5f);
            UiKit.Img("Logo", safe, "Logo", new Vector2(0f, 1f), new Vector2(40f, -20f), new Vector2(420f, 217f));
            var panel = UiKit.Panel("Panel", safe, c, new Vector2(120f, -40f), new Vector2(1180f, 760f));
            var p = panel.rectTransform;
            UiKit.Label("Title", p, "nav.settings", 44, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(60f, -50f), new Vector2(600f, 60f));

            // Tabs
            for (int i = 0; i < 3; i++)
                UiKit.Img("Tab" + i, p, i == 0 ? "Slice_tab-selected" : "Slice_tab", new Vector2(0f, 1f), new Vector2(60f + i * 250f, -110f), new Vector2(230f, 80f));
            UiKit.Label("TabA", p, "settings.graphics", 24, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(60f, -110f), new Vector2(230f, 80f));
            UiKit.Label("TabB", p, "settings.music", 24, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(310f, -110f), new Vector2(230f, 80f));
            UiKit.Label("TabC", p, "settings.language", 24, TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(560f, -110f), new Vector2(230f, 80f));

            // Buttons: primary with icon, normal, disabled, and a wide one (stretching check)
            UiKit.MakeButton("Play", p, "nav.play", null, new Vector2(0f, 1f), new Vector2(60f, -230f), new Vector2(420f, 120f), "Icon_play", primary: true);
            UiKit.MakeButton("Garage", p, "nav.garage", null, new Vector2(0f, 1f), new Vector2(520f, -230f), new Vector2(320f, 120f), "Icon_robots");
            var off = UiKit.MakeButton("Ranked", p, "mode.ranked", null, new Vector2(0f, 1f), new Vector2(880f, -230f), new Vector2(240f, 120f));
            UiKit.SetEnabled(off, false);
            UiKit.MakeButton("Wide", p, "results.play_again", null, new Vector2(0f, 1f), new Vector2(60f, -380f), new Vector2(1060f, 90f));

            // Currencies, rarity, icons, avatar
            string[] currencies = { "coins", "special-cash", "metal-scraps", "power-cells", "gear-components", "weapon-cores" };
            for (int i = 0; i < currencies.Length; i++)
                UiKit.Img("C" + i, p, "Currency_" + currencies[i], new Vector2(0f, 1f), new Vector2(60f + i * 110f, -500f), new Vector2(96f, 96f));
            string[] rarity = { "common", "uncommon", "rare", "epic", "legendary", "mythic" };
            for (int i = 0; i < rarity.Length; i++)
                UiKit.Img("R" + i, p, "Rarity_" + rarity[i], new Vector2(0f, 1f), new Vector2(60f + i * 110f, -610f), new Vector2(96f, 96f));
            string[] icons = { "home", "shop", "friends", "settings", "inventory", "upgrade" };
            for (int i = 0; i < icons.Length; i++)
                UiKit.Img("I" + i, p, "Icon_" + icons[i], new Vector2(0f, 1f), new Vector2(740f + (i % 3) * 120f, -500f - (i / 3) * 110f), new Vector2(96f, 96f));
            UiKit.Img("Avatar", safe, "Avatar_avatar-red-spinner", new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(150f, 150f));
            UiKit.Img("AvatarFrame", safe, "Avatar_avatar-frame", new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(150f, 150f));
            return canvas.gameObject;
        }
    }
}
