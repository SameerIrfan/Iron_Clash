using System;
using IronClash.Client.Flow;
using IronClash.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Settings (README.md, Appendix D section 3), in five tabs. Every change applies at once and is saved on the device.
    /// Facebook login is offered once it can work (Flow.Account); Google Play Games waits for its own set-up. Delete account
    /// deletes the account and its saved progress, or a guest's progress on this phone, after a confirmation.
    /// </summary>
    public sealed class SettingsScreen : UiScreen
    {
        public override string Background => "Bg_title";
        static int _tab;
        public const int AccountTabIndex = 3, AboutTabIndex = 4, DeveloperTabIndex = 5;

        public SettingsScreen(int tab = -1) { if (tab >= 0) _tab = tab; }

        /// <summary>
        /// Opened from a fight's pause menu: shown like the pause menu, over a dimmed fight with no top bar (which landed on the
        /// battle HUD), and closed with the panel's close button.
        /// </summary>
        readonly bool _inBattle = GameFlow.Instance != null && GameFlow.Instance.Session.State != null;
        public override bool Modal => _inBattle;
        public override bool TopBar => !_inBattle;

        RectTransform _body;

        static readonly string[] Tabs = { "settings.tab.game", "settings.tab.controls", "settings.tab.accessibility", "settings.tab.account", "settings.tab.about" };

        public override void Build()
        {
            foreach (Transform c in Root) UnityEngine.Object.Destroy(c.gameObject);
            var panel = UiKit.Panel("Panel", Root, Centre, new Vector2(0f, -50f), new Vector2(1500f, 820f)).rectTransform;
            var title = UiKit.Label("Title", panel, "nav.settings", 46, TextAnchor.MiddleLeft, TopLeft, new Vector2(60f, -40f), new Vector2(600f, 64f));
            title.fontStyle = FontStyle.Bold;
            // Closes back to where Settings were opened: the menus, or a fight's pause menu (which has no top bar to go back with)
            UiKit.IconButton("CloseSettings", panel, "Icon_close", () => Router.Back(), TopRight, new Vector2(-30f, -24f), new Vector2(90f, 90f));
            // The Developer tab is there only once the developer code was typed on this phone (DevMode)
            int tabs = DevMode.On ? Tabs.Length + 1 : Tabs.Length;
            if (_tab >= tabs) _tab = 0;
            float tabW = 1380f / tabs;
            for (int i = 0; i < tabs; i++)
            {
                int idx = i;
                Choice(panel, L.T(i < Tabs.Length ? Tabs[i] : "settings.tab.developer"), i == _tab, () => { _tab = idx; Build(); }, new Vector2(60f + i * tabW, -120f), new Vector2(tabW - 10f, 86f));
            }
            _body = UiKit.Rect("Body", panel, TopLeft, new Vector2(60f, -240f), new Vector2(1380f, 560f));
            switch (_tab)
            {
                case 0: GameTab(); break;
                case 1: ControlsTab(); break;
                case 2: AccessibilityTab(); break;
                case AccountTabIndex: AccountTab(); break;
                case DeveloperTabIndex: DeveloperTab(); break;
                default: AboutTab(); break;
            }
        }

        const float RowStep = 96f, RowHeight = 84f; // six rows fit the panel
        int _row;

        void Label(string key)
        {
            var l = UiKit.Label("Label" + _row, _body, key, 30, TextAnchor.MiddleLeft, TopLeft, new Vector2(0f, -_row * RowStep), new Vector2(560f, RowHeight));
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
                Choice(_body, options[i], i == selected, () => { pick(idx); Build(); }, new Vector2(580f + i * (w + 10f), -_row * RowStep), new Vector2(w, RowHeight));
            }
            _row++;
        }

        void OnOff(string key, bool value, System.Action<bool> set) =>
            Row(key, new[] { L.T("settings.off"), L.T("settings.on") }, value ? 1 : 0, i => set(i == 1));

        void ActionRow(string key, string buttonKey, System.Action go, bool enabled = true, string noteKey = null)
        {
            Label(key);
            var b = UiKit.MakeButton("Act" + _row, _body, buttonKey, go, TopLeft, new Vector2(580f, -_row * RowStep), new Vector2(330f, RowHeight));
            if (!enabled) UiKit.SetEnabled(b, false);
            if (noteKey != null)
            {
                var n = UiKit.Label("Note" + _row, _body, noteKey, 22, TextAnchor.MiddleLeft, TopLeft, new Vector2(930f, -_row * RowStep), new Vector2(460f, RowHeight));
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
            // 30, 60, or 60 in fights and 30 in the menus (the battery saver)
            Row("settings.fps", new[] { "30", "60", L.T("settings.fps.saver") }, GameSettings.FrameRate == 30 ? 0 : GameSettings.MenuSaver ? 2 : 1, i =>
            {
                GameSettings.FrameRate = i == 0 ? 30 : 60;
                GameSettings.MenuSaver = i == 2;
            });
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
            OnOff("settings.aim_help", GameSettings.AimHelp, v => GameSettings.AimHelp = v);
            ActionRow("settings.move_buttons", "settings.move_buttons.go", () => Router.Push(new ControlLayoutScreen()), noteKey: ControlLayoutScreen.Moved ? "settings.move_buttons.moved" : null);
            var hint = UiKit.Label("Hint", _body, "settings.controls_hint", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -_row * RowStep - 20f), new Vector2(1300f, 120f));
            hint.color = UiKit.Muted;
            var pad = UiKit.Label("PadHint", _body, "settings.controller_hint", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -_row * RowStep - 20f - Mathf.Min(hint.preferredHeight, 120f) - 14f), new Vector2(1300f, 70f)); // under the paragraph, however many lines the text size makes it
            pad.color = UiKit.Muted;
        }

        static readonly float[] TextSizes = { 1f, 1.15f, 1.3f };

        void AccessibilityTab()
        {
            _row = 0;
            Row("settings.text_size", Percent(TextSizes), Nearest(TextSizes, GameSettings.TextScale), i => GameSettings.TextScale = TextSizes[i]);
            OnOff("settings.reduce_shake", GameSettings.ReduceShake, v => GameSettings.ReduceShake = v);
            OnOff("settings.reduce_motion", GameSettings.ReduceMotion, v => GameSettings.ReduceMotion = v);
            OnOff("settings.colour_blind", GameSettings.ColourBlind, v => GameSettings.ColourBlind = v);
            // The corner colours that setting gives, the player's first: what the robots will wear in the next brawl
            for (int i = 0; i < 8; i++)
            {
                var chip = UiKit.Img("Corner" + i, _body, null, TopLeft, new Vector2(1096f + i * 35f, -(_row - 1) * RowStep - 26f), new Vector2(29f, 32f));
                chip.color = PracticeSession.BrawlCorner(i);
            }
            var hint = UiKit.Label("Hint", _body, "settings.accessibility_hint", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(0f, -_row * RowStep - 20f), new Vector2(1300f, 120f));
            hint.color = UiKit.Muted;
        }

        void AccountTab()
        {
            _row = 0;
            var tag = UiKit.Label("Tag", _body, "settings.player_tag", 28, TextAnchor.MiddleLeft, TopLeft, Vector2.zero, new Vector2(1300f, 60f), LocalPlayer.Tag);
            tag.color = UiKit.Hazard;
            _row = 1;
            ActionRow("settings.link_google", "settings.link", null, false, "settings.needs_accounts");
            FacebookRows();
            if (TuningFile.Problem != null || Tuning.Changed > 0)
            {
                var numbers = UiKit.Label("Numbers", _body, TuningFile.Problem != null ? "settings.tuning_bad" : "settings.tuning", 22, TextAnchor.MiddleLeft, TopLeft,
                    new Vector2(580f, 0f), new Vector2(810f, 60f), TuningFile.Problem ?? (object)Tuning.Changed);
                numbers.color = TuningFile.Problem != null ? UiKit.Hazard : UiKit.Muted;
            }
            if ((Debug.isDebugBuild || Edition.AdminBuild) && GameFlow.Instance.Session.State == null) // test builds; developer mode has it in its tab
                ActionRow("settings.start_over", "settings.start_over.go", () =>
                    Router.Confirm(L.T("settings.start_over.confirm"), "settings.start_over.go", () =>
                    {
                        LocalPlayer.StartOver();
                        GameFlow.Instance.StartTutorial();
                    }));
            ActionRow("settings.delete_account", "settings.delete", () =>
                Router.Confirm(L.T(Account.LoggedIn ? "account.delete_confirm" : "settings.delete_confirm"), "settings.delete", () =>
                {
                    if (Account.LoggedIn) { Account.Delete(Rebuild); return; }
                    LocalPlayer.Reset();
                    Router.Toast(L.T("settings.deleted"));
                    Build();
                }));
        }

        void Rebuild() { if (Router.Current == this) Build(); }

        /// <summary>Log in, log out, and how safe the progress is. Not in a fight: logging out would take the robot out of it.</summary>
        void FacebookRows()
        {
            if (!Account.Available) { ActionRow("settings.link_facebook", "account.login", null, false, "settings.needs_accounts"); return; }
            if (!Account.LoggedIn) { ActionRow("settings.link_facebook", "account.login", () => Account.Login(Rebuild), !_inBattle, "account.login_note"); return; }
            if (Account.LoginEnded)
            {
                ActionRow("settings.link_facebook", "account.login_again", () => Account.Login(Rebuild), !_inBattle, "account.ended_note");
                ActionRow("account.logout_row", "account.logout", () => Router.Confirm(L.T("account.logout_lose"), "account.logout", Account.LogoutAnyway), !_inBattle);
                return;
            }
            ActionRow("settings.link_facebook", "account.logout", () => Router.Confirm(L.T("account.logout_confirm"), "account.logout", () => Account.Logout(Rebuild)), !_inBattle, "account.logged_in_note");
            _accountNote = _body.Find("Note" + (_row - 1)).GetComponent<Text>();
        }

        Text _accountNote;

        public override void Tick()
        {
            if (_accountNote != null && Account.LoggedIn) _accountNote.text = L.T("account.logged_in_note", Account.Name) + "\n" + Account.SavedLine;
        }

        void AboutTab()
        {
            _row = 0;
            var version = UiKit.Label("Version", _body, "settings.version", 28, TextAnchor.MiddleLeft, TopLeft, Vector2.zero, new Vector2(1300f, 60f), Application.version);
            version.color = UiKit.Muted;
            // Seven taps on the version line ask for the developer code. Nothing on screen says so
            version.raycastTarget = true;
            var tap = version.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(() =>
            {
                if (Time.unscaledTime - _lastTap > 1.5f) _taps = 0;
                _lastTap = Time.unscaledTime;
                if (++_taps < 7) return;
                _taps = 0;
                if (DevMode.On) { _tab = DeveloperTabIndex; Build(); }
                else AskCode();
            });
            _row = 1;
            ActionRow("settings.privacy", "settings.open", () => Router.Toast(L.T("settings.privacy_pending")));
            ActionRow("settings.support", "settings.open", () => Router.Toast(L.T("settings.support_pending")));
            ActionRow("settings.credits", "settings.open", () => Router.Push(new CreditsScreen()));
        }

        static int _taps;
        static float _lastTap;

        void AskCode()
        {
            var p = Router.Modal(new Vector2(1000f, 520f));
            var t = UiKit.Label("Title", p, "dev.code_title", 40, TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(880f, 64f));
            t.fontStyle = FontStyle.Bold;
            var box = UiKit.Img("Field", p, "Slice_tab-selected", new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(880f, 110f), raycast: true);
            var input = box.gameObject.AddComponent<InputField>();
            var text = UiKit.Label("Text", box.rectTransform, null, 40, TextAnchor.MiddleLeft, Centre, Vector2.zero, new Vector2(820f, 90f));
            text.supportRichText = false;
            var hint = UiKit.Label("Placeholder", box.rectTransform, "dev.code_hint", 32, TextAnchor.MiddleLeft, Centre, Vector2.zero, new Vector2(820f, 90f));
            hint.color = UiKit.Muted;
            input.textComponent = text;
            input.placeholder = hint;
            input.characterLimit = 24;
            input.contentType = InputField.ContentType.Password;
            input.inputType = InputField.InputType.Password;
            var error = UiKit.Label("Error", p, null, 26, TextAnchor.MiddleLeft, new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(880f, 50f));
            error.color = new Color(1f, 0.45f, 0.38f);
            if (DevMode.LockedFor > 0) error.text = L.T("dev.code_wait", Mathf.CeilToInt(DevMode.LockedFor / 60f));
            UiKit.MakeButton("Cancel", p, "common.cancel", () => Router.CloseModal(), new Vector2(0f, 0f), new Vector2(60f, 50f), new Vector2(360f, 100f));
            UiKit.MakeButton("Unlock", p, "dev.code_go", () =>
            {
                if (DevMode.LockedFor > 0) { error.text = L.T("dev.code_wait", Mathf.CeilToInt(DevMode.LockedFor / 60f)); return; }
                if (!DevMode.TryUnlock(input.text)) { input.text = ""; error.text = DevMode.LockedFor > 0 ? L.T("dev.code_wait", 10) : L.T("dev.code_wrong"); return; }
                Router.CloseModal();
                Router.Toast(L.T("dev.unlocked"));
                _tab = DeveloperTabIndex;
                Build();
            }, new Vector2(1f, 0f), new Vector2(-60f, 50f), new Vector2(360f, 100f), primary: true);
        }

        /// <summary>
        /// The developer tools (DevMode): which profile is played, the wallet and the collection, the phone and what went
        /// wrong. Changing the profile or the collection is not offered in a fight.
        /// </summary>
        /// <summary>The developer clock moved: says the day it now shows, and rebuilds the tab (which buttons are on).</summary>
        void ClockToast()
        {
            var date = DateTimeOffset.FromUnixTimeSeconds(LocalPlayer.Now).UtcDateTime;
            string day = L.T("calendar.weekday." + ((int)date.DayOfWeek + 6) % 7) + " " + L.T("calendar.date", date.Day, L.T("calendar.month." + date.Month));
            Router.Toast(DevMode.ClockDays == 0 ? L.T("dev.clock_back", day) : DevMode.ClockDays == 1 ? L.T("dev.clock_now_one", day) : L.T("dev.clock_now", day, DevMode.ClockDays));
            Build();
        }

        void DeveloperTab()
        {
            bool fighting = GameFlow.Instance.Session.State != null;
            bool dev = DevMode.Unlimited;
            var state = UiKit.Label("State", _body, dev ? "dev.on_dev_profile" : "dev.on_real_profile", 24, TextAnchor.MiddleLeft, TopLeft, Vector2.zero, new Vector2(1380f, 50f));
            state.color = dev ? UiKit.Hazard : UiKit.Muted;
            var tools = new System.Collections.Generic.List<(string key, System.Action go, bool ok)>
            {
                (dev ? "dev.use_real" : "dev.use_dev", () => { DevMode.UseDevProfile(!dev); Router.Reset(new HomeScreen()); Router.Push(new SettingsScreen(DeveloperTabIndex)); }, !fighting),
                ("dev.fill_wallet", () => { DevMode.FillWallet(); Router.Toast(L.T("dev.done")); }, dev),
                ("dev.own_all", () => { DevMode.OwnEverything(); Router.Toast(L.T("dev.done")); }, dev && !fighting),
                ("dev.max_upgrades", () => { DevMode.MaxUpgrades(); Router.Toast(L.T("dev.done")); }, dev && !fighting),
                ("dev.repair_all", () => { DevMode.RepairAll(); Router.Toast(L.T("dev.done")); }, dev && !fighting),
                ("dev.clock_ahead", () => { DevMode.SetClockDays(DevMode.ClockDays + 1); ClockToast(); }, dev && !fighting && DevMode.ClockDays < DevMode.MaxClockDays),
                ("dev.clock_today", () => { DevMode.SetClockDays(0); ClockToast(); }, dev && !fighting && DevMode.ClockDays > 0),
                (DevMode.Overlay ? "dev.overlay_off" : "dev.overlay_on", () => { DevMode.Overlay = !DevMode.Overlay; Build(); }, true),
                ("dev.phone", () => Router.Notice(L.T("dev.phone_title"), DeviceCheck.Report(), 28), true),
                ("dev.errors", () => Router.Notice(L.T("dev.errors_title", DevMode.Errors), ErrorList(), 20, new Vector2(1600f, 900f)), true),
                ("dev.copy_log", () => { GUIUtility.systemCopyBuffer = DevMode.LogText(); Router.Toast(L.T("dev.copied")); }, true),
                ("settings.start_over.go", () => Router.Confirm(L.T("settings.start_over.confirm"), "settings.start_over.go", () => { LocalPlayer.StartOver(); GameFlow.Instance.StartTutorial(); }), dev && !fighting),
                ("dev.lock", () => Router.Confirm(L.T("dev.lock_confirm"), "dev.lock", () => { DevMode.Lock(); _tab = 0; Router.Reset(new HomeScreen()); }), !fighting),
            };
            for (int i = 0; i < tools.Count; i++)
            {
                var (key, go, ok) = tools[i];
                var b = UiKit.MakeButton("Tool" + i, _body, key, go, TopLeft, new Vector2((i % 3) * 465f, -62f - (i / 3) * 100f), new Vector2(450f, 88f));
                if (!ok) UiKit.SetEnabled(b, false);
            }
        }

        static string ErrorList()
        {
            if (DevMode.Log.Count == 0) return L.T("dev.no_errors");
            var sb = new System.Text.StringBuilder();
            for (int i = DevMode.Log.Count - 1; i >= 0 && sb.Length < 3000; i--)
            {
                var l = DevMode.Log[i];
                sb.Append('[').Append(l.Time).Append("] ").Append(l.Type).Append(": ").Append(l.Text.Length > 220 ? l.Text.Substring(0, 220) + "..." : l.Text).Append('\n');
            }
            return sb.ToString();
        }

        static void Choice(RectTransform parent, string text, bool on, System.Action pick, Vector2 pos, Vector2 size)
        {
            var img = UiKit.Img("Choice", parent, on ? "Slice_tab-selected" : "Slice_tab", TopLeft, pos, size, raycast: true);
            UiKit.Clickable(img, pick);
            var l = UiKit.Label("Text", img.rectTransform, null, 26, TextAnchor.MiddleCenter, Centre, Vector2.zero, size);
            l.text = text;
            l.color = on ? UiKit.Hazard : UiKit.TextColour;
        }
    }
}
