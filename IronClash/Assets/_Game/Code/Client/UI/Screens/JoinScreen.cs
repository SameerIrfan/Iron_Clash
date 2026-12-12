using IronClash.Client.Flow;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Local match (development builds): type a match server's address, as the server prints it, and wait for an opponent.
    /// The last address is remembered. Public builds never show this: the server has no encryption or sign-in.
    /// </summary>
    public sealed class JoinScreen : UiScreen
    {
        public override string Background => "Bg_title";

        readonly string _joinAtOnce;
        InputField _input;
        Text _status;
        Button _join;

        public JoinScreen(string joinAtOnce = null) { _joinAtOnce = joinAtOnce; }

        public static bool Available => Debug.isDebugBuild || Edition.Playtest; // friends and admin builds play each other through the match server on the home network

        public override void Build()
        {
            var top = new Vector2(0.5f, 1f);
            var p = UiKit.Panel("Panel", Root, top, new Vector2(0f, -170f), new Vector2(1060f, 640f)).rectTransform;
            var title = UiKit.Label("Title", p, "join.title", 46, TextAnchor.MiddleCenter, top, new Vector2(0f, -50f), new Vector2(960f, 70f));
            title.fontStyle = FontStyle.Bold;
            var hint = UiKit.Label("Hint", p, "join.hint", 26, TextAnchor.UpperCenter, top, new Vector2(0f, -130f), new Vector2(940f, 90f));
            hint.color = UiKit.Muted;

            var box = UiKit.Img("Field", p, "Slice_tab-selected", top, new Vector2(0f, -230f), new Vector2(760f, 110f), raycast: true);
            _input = box.gameObject.AddComponent<InputField>();
            var text = UiKit.Label("Text", box.rectTransform, null, 40, TextAnchor.MiddleLeft, Centre, Vector2.zero, new Vector2(700f, 90f));
            text.supportRichText = false;
            var placeholder = UiKit.Label("Placeholder", box.rectTransform, "join.placeholder", 36, TextAnchor.MiddleLeft, Centre, Vector2.zero, new Vector2(700f, 90f));
            placeholder.color = UiKit.Muted;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.characterLimit = 60;
            _input.keyboardType = TouchScreenKeyboardType.URL; // letters, digits, dots and the colon
            _input.text = _joinAtOnce ?? GameSettings.ServerAddress;

            _status = UiKit.Label("Status", p, null, 28, TextAnchor.MiddleCenter, top, new Vector2(0f, -360f), new Vector2(960f, 80f));
            _join = UiKit.MakeButton("Join", p, "join.go", Join, new Vector2(0.5f, 0f), new Vector2(-210f, 50f), new Vector2(380f, 110f), "Icon_play", primary: true);
            UiKit.MakeButton("Cancel", p, "common.cancel", Cancel, new Vector2(0.5f, 0f), new Vector2(210f, 50f), new Vector2(380f, 110f));
            if (_joinAtOnce != null) Join();
        }

        void Join()
        {
            string address = _input.text.Trim();
            if (address.Length == 0 || address.IndexOf(' ') >= 0) { GameFlow.Instance.FailJoin("join.bad_address"); return; }
            if (!AutoPlay.Requested) GameSettings.ServerAddress = address;
            GameFlow.Instance.Connect(address);
        }

        void Cancel()
        {
            if (GameFlow.Instance.Joining) GameFlow.Instance.CancelJoin();
            else Router.Back();
        }

        public override void Tick()
        {
            var flow = GameFlow.Instance;
            string key = flow.JoinStatus;
            _status.text = key == null ? "" : L.T(key);
            _status.color = flow.Joining ? UiKit.Hazard : new Color(1f, 0.45f, 0.38f);
            UiKit.SetEnabled(_join, !flow.Joining);
            if (!flow.Joining) _join.image.color = UiKit.Primary;
            _input.interactable = !flow.Joining;
        }

        public override void OnClose() => GameFlow.Instance.CancelJoin();
    }

    /// <summary>The app was closed in the middle of an online match: goes straight back into it if it is still on.</summary>
    public sealed class RejoinScreen : UiScreen
    {
        public override string Background => "Bg_title";
        Text _status;
        float _age;

        public override void Build()
        {
            var p = UiKit.Panel("Panel", Root, Centre, Vector2.zero, new Vector2(960f, 420f)).rectTransform;
            var top = new Vector2(0.5f, 1f);
            UiKit.Label("Title", p, "rejoin.title", 46, TextAnchor.MiddleCenter, top, new Vector2(0f, -50f), new Vector2(860f, 70f)).fontStyle = FontStyle.Bold;
            _status = UiKit.Label("Status", p, null, 30, TextAnchor.MiddleCenter, top, new Vector2(0f, -150f), new Vector2(860f, 80f));
            UiKit.MakeButton("Leave", p, "rejoin.leave", () => Router.Back(), new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(420f, 110f));
            GameFlow.Instance.Rejoin();
        }

        public override void Tick()
        {
            var flow = GameFlow.Instance;
            _status.text = flow.JoinStatus == null ? "" : L.T(flow.Joining ? "rejoin.trying" : flow.JoinStatus);
            _status.color = flow.Joining ? UiKit.Hazard : new Color(1f, 0.45f, 0.38f);
            if (flow.Joining || flow.JoinStatus == null) return;
            _age += Time.unscaledDeltaTime; // over, or the server is gone: say so, then back to Home
            if (_age > 2.5f) Router.Back();
        }

        public override void OnClose()
        {
            GameFlow.Instance.CancelJoin();
            if (GameFlow.Instance.Session.Online == null) GameFlow.Instance.ForgetRejoin();
        }
    }
}
