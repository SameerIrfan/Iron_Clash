using IronClash.Client.Flow;
using IronClash.Core.Social;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>Logo while the game gets ready, then the First Fight for a new player or Home for everyone else.</summary>
    public sealed class SplashScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override bool TopBar => false;
        public override bool OnBack() => false;
        RectTransform _logo;
        float _age;
        bool _done;

        public override void Build()
        {
            _logo = UiKit.Img("Logo", Root, "Logo", Centre, new Vector2(0f, 40f), new Vector2(900f, 465f)).rectTransform;
            var l = UiKit.Label("Loading", Root, "splash.loading", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(800f, 50f));
            l.color = UiKit.Muted;
        }

        public override void Tick()
        {
            _age += Time.deltaTime;
            _logo.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(_age / 0.5f));
            if (_done || _age < 1.6f) return;
            if (Account.LoggedIn && !Account.Checked && _age < 6f) return; // progress from another phone comes before Home shows this one's
            _done = true;
            LocalPlayer.CollectRepairs();
            if (!LocalPlayer.Data.TutorialDone && Account.Available && !Account.LoggedIn) Router.Reset(new WelcomeScreen());
            else if (!LocalPlayer.Data.TutorialDone) GameFlow.Instance.StartTutorial();
            else Router.Reset(new HomeScreen());
        }
    }

    /// <summary>After the First Fight: choose a player name (Name#1234 tag) and meet the starter robot.</summary>
    public sealed class NameScreen : UiScreen
    {
        public override string Background => "Bg_garage";
        public override bool TopBar => false;
        public override bool OnBack() => false;
        public override Vector2? Showcase => new Vector2(0.69f, 0.42f);
        InputField _input;
        Text _error;

        static readonly string[] Suggestions = { "Sparky", "Gearhead", "BoltBuster", "ScrapKing", "IronFist", "Torque", "RivetRider", "Sawblade" };

        public override void Build()
        {
            var p = UiKit.Panel("Panel", Root, TopLeft, new Vector2(40f, -60f), new Vector2(880f, 860f)).rectTransform;
            var t = UiKit.Label("Title", p, "name.title", 50, TextAnchor.MiddleLeft, TopLeft, new Vector2(50f, -50f), new Vector2(780f, 70f));
            t.fontStyle = FontStyle.Bold;
            var won = UiKit.Label("Won", p, "name.well_done", 28, TextAnchor.UpperLeft, TopLeft, new Vector2(50f, -140f), new Vector2(780f, 140f), LocalPlayer.SelectedRobot.Def.Name);
            won.color = UiKit.Muted;

            // Text field from the kit's tab art
            var box = UiKit.Img("Field", p, "Slice_tab-selected", TopLeft, new Vector2(50f, -320f), new Vector2(780f, 110f), raycast: true);
            _input = box.gameObject.AddComponent<InputField>();
            var text = UiKit.Label("Text", box.rectTransform, null, 40, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 90f));
            text.supportRichText = false;
            var placeholder = UiKit.Label("Placeholder", box.rectTransform, "name.placeholder", 36, TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 90f));
            placeholder.color = UiKit.Muted;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.characterLimit = PlayerTag.MaxNameLength;
            _input.contentType = InputField.ContentType.Alphanumeric;
            _input.text = Suggestions[Random.Range(0, Suggestions.Length)];

            var rules = UiKit.Label("Rules", p, "name.rules", 24, TextAnchor.UpperLeft, TopLeft, new Vector2(50f, -450f), new Vector2(780f, 70f));
            rules.color = UiKit.Muted;
            _error = UiKit.Label("Error", p, null, 26, TextAnchor.UpperLeft, TopLeft, new Vector2(50f, -520f), new Vector2(780f, 60f));
            _error.color = new Color(1f, 0.45f, 0.38f);
            UiKit.MakeButton("Shuffle", p, "name.shuffle", () => _input.text = Suggestions[Random.Range(0, Suggestions.Length)], TopLeft, new Vector2(50f, -620f), new Vector2(300f, 100f));
            UiKit.MakeButton("Go", p, "name.confirm", Confirm, TopLeft, new Vector2(380f, -620f), new Vector2(450f, 100f), "Icon_play", primary: true);
        }

        void Confirm()
        {
            string name = _input.text.Trim();
            if (!PlayerTag.IsValidName(name)) { _error.text = L.T("name.invalid"); return; }
            if (LocalPlayer.Data.Name == "") Stats.Track("named");
            LocalPlayer.Data.Name = name;
            LocalPlayer.Save();
            Router.Reset(new HomeScreen());
            Router.Toast(L.T("name.welcome", LocalPlayer.Tag));
        }
    }
}
