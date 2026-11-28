using System;
using IronClash.Client.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Settings (Docs/ScreenFlow.md section 3), in four tabs. Every change applies at once and is saved on the device.
    /// Account links wait for the live accounts (Phase 5); delete account wipes the local profile after a confirmation.
    /// </summary>
    public sealed class SettingsScreen : UiScreen
    {
        public override string Background => "Bg_title";
        static int _tab;
        RectTransform _body;

        static readonly string[] Tabs = { "settings.tab.game", "settings.tab.controls", "settings.tab.accessibility", "settings.tab.account" };

        public override void Build()
        {
            foreach (Transform c in Root) UnityEngine.Object.Destroy(c.gameObject);
            var panel = UiKit.Panel("Panel", Root, Centre, new Vector2(0f, -50f), new Vector2(1500f, 820f)).rectTransform;
            var title = UiKit.Label("Title", panel, "nav.settings", 46, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -40f), new Vector2(600f, 64f));
            title.fontStyle = FontStyle.Bold;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int idx = i;
                Choice(panel, L.T(Tabs[i]), i == _tab, () => { _tab = idx; Build(); }, new Vector2(60f + i * 345f, -120f), new Vector2(330f, 86f));
            }
            _body = UiKit.Rect("Body", panel, TopLeft, new Vector2(60f, -240f), new Vector2(1380f, 560f));
            switch (_tab)
            {
                case 0: GameTab(); break;
                case 1: ControlsTab(); break;
                case 2: AccessibilityTab(); break;
                default: AccountTab(); break;
            }
        }

        int _row;

        void Label(string key)
        {
            var l = UiKit.Label("Label" + _row, _body, key, 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(0f, -_row * 104f), new Vector2(560f, 90f));
            l.color = UiKit.TextColour;
        }

        /// <summary>A row of choices; the selected one is highlighted.</summary>
        void Row(string key, string[] options, int selected, System.Action<int> pick)
        {
            Label(key);
            float w = Mathf.Min(240f, 800f / options.Length - 10f);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                Choice(_body, options[i], i == selected, () => { pick(idx); Build(); }, new Vector2(580f + i * (w + 10f), -_row * 104f), new Vector2(w, 90f));
            }
            _row++;
        }

        void OnOff(string key, bool value, System.Action<bool> set) =>
            Row(key, new[] { L.T("settings.off"), L.T("settings.on") }, value ? 1 : 0, i => set(i == 1));

        void ActionRow(string key, string buttonKey, System.Action go, bool enabled = true, string noteKey = null)
        {
            Label(key);
            var b = UiKit.MakeButton("Act" + _row, _body, buttonKey, go, TopLeft, new Vector2(580f, -_row * 104f), new Vector2(330f, 90f));
            if (!enabled) UiKit.SetEnabled(b, false);
            if (noteKey != null)
            {
                var n = UiKit.Label("Note" + _row, _body, noteKey, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(930f, -_row * 104f), new Vector2(460f, 90f));
                n.color = UiKit.Muted;
            }
            _row++;
        }

        static readonly float[] Volumes = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        static int Nearest(float[] values, float v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++) if (Mathf.Abs(values[i] - v) < Mathf.Abs(values[best] - v)) best = i;
            return best;
        }
        static string[] Percent(float[] values) => Array.ConvertAll(values, v => Mathf.RoundToInt(v * 100f) + "%");

        void GameTab()
        {
            _row = 0;
            Row("settings.graphics", new[] { L.T("settings.graphics.low"), L.T("settings.graphics.medium"), L.T("settings.graphics.high") },
                (int)GameSettings.GraphicsQuality, i => GameSettings.GraphicsQuality = (GameSettings.Quality)i);
            Row("settings.music", Percent(Volumes), Nearest(Volumes, GameSettings.MusicVolume), i => GameSettings.MusicVolume = Volumes[i]);
            Row("settings.effects", Percent(Volumes), Nearest(Volumes, GameSettings.EffectsVolume), i => GameSettings.EffectsVolume = Volumes[i]);
            OnOff("settings.haptics", GameSettings.Haptics, v => GameSettings.Haptics = v);
            Row("settings.language", new[] { "English" }, 0, i => GameSettings.Language = "en");
        }

        static readonly float[] ControlSizes = { 0.8f, 0.9f, 1f, 1.15f, 1.3f };

        void ControlsTab()
        {
            _row = 0;
            Row("settings.control_size", Percent(ControlSizes), Nearest(ControlSizes, GameSettings.ControlScale), i => GameSettings.ControlScale = ControlSizes[i]);
            OnOff("settings.left_handed", GameSettings.LeftHanded, v => GameSettings.LeftHanded = v);
            var hint = UiKit.Label("Hint", _body, "settings.controls_hint", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -_row * 104f - 20f), new Vector2(1300f, 120f));
            hint.color = UiKit.Muted;
        }

        static readonly float[] TextSizes = { 1f, 1.15f, 1.3f };

        void AccessibilityTab()
        {
            _row = 0;
            Row("settings.text_size", Percent(TextSizes), Nearest(TextSizes, GameSettings.TextScale), i => GameSettings.TextScale = TextSizes[i]);
            OnOff("settings.reduce_shake", GameSettings.ReduceShake, v => GameSettings.ReduceShake = v);
            var hint = UiKit.Label("Hint", _body, "settings.accessibility_hint", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -_row * 104f - 20f), new Vector2(1300f, 120f));
            hint.color = UiKit.Muted;
        }

        void AccountTab()
        {
            _row = 0;
            var tag = UiKit.Label("Tag", _body, "settings.player_tag", 28, TextAnchor.MiddleLeft, TopLeft, Vector2.zero, new Vector2(1300f, 60f), LocalPlayer.Tag);
            tag.color = UiKit.Hazard;
            _row = 1;
            ActionRow("settings.link_google", "settings.link", null, false, "settings.needs_accounts");
            ActionRow("settings.link_facebook", "settings.link", null, false, "settings.needs_accounts");
            ActionRow("settings.privacy", "settings.open", () => Router.Toast(L.T("settings.privacy_pending")));
            ActionRow("settings.delete_account", "settings.delete", () =>
                Router.Confirm(L.T("settings.delete_confirm"), "settings.delete", () =>
                {
                    LocalPlayer.Reset();
                    Router.Toast(L.T("settings.deleted"));
                    Build();
                }));
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            img.gameObject.AddComponent<Button>().onClick.AddListener(() => pick());
            var l = UiKit.Label("Text", img.rectTransform, null, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            l.text = text;
            l.color = on ? UiKit.Hazard : UiKit.TextColour;
        }
    }
}
