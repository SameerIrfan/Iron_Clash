using IronClash.Client.Flow;
using IronClash.Core.Data;
using IronClash.Core.Net;
using IronClash.Core.Numerics;
using IronClash.Core.Social;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// Friendly match (ScreenFlow 21): make a private room or type a friend's code, then both press Ready. Nothing is at
    /// stake. Development builds only for now, so it also asks for the match server's address.
    /// </summary>
    public sealed class FriendlyScreen : UiScreen
    {
        public override string Background => "Bg_crew";

        static readonly Color Bad = new Color(1f, 0.45f, 0.38f), Good = new Color(0.45f, 0.9f, 0.5f);

        readonly string _startAddress, _startRoom;
        readonly RoomMode _startMode;
        InputField _code, _address;
        Text _status;
        Button _create, _join;
        string _shown, _typedCode = "", _typedAddress;

        public FriendlyScreen() { }

        /// <summary>Goes straight into a room: a rematch, or autoplay.</summary>
        public FriendlyScreen(string address, RoomMode mode, string room)
        {
            _startAddress = address;
            _startMode = mode;
            _startRoom = room;
        }

        public override void Build()
        {
            _typedAddress = _startAddress ?? GameSettings.ServerAddress;
            _typedCode = _startMode == RoomMode.Anyone ? "" : _startRoom;
            if (_startAddress != null) GameFlow.Instance.Connect(_startAddress, _startMode, _startRoom);
            Show();
        }

        /// <summary>What is on screen, so it is only rebuilt when that changes.</summary>
        string Signature()
        {
            var flow = GameFlow.Instance;
            var r = flow.Room;
            return r == null ? "door" : $"{r.Code}|{r.FoeHere}|{r.FoeReady}|{r.FoeName}|{r.FoeRobot}|{flow.RoomReady}";
        }

        void Show()
        {
            if (_code != null) { _typedCode = _code.text; _typedAddress = _address.text; }
            _shown = Signature();
            Hub.Clear(Root);
            _code = _address = null;
            _create = _join = null;
            Hub.Title(Root, "friendly.title");
            if (GameFlow.Instance.Room == null) Door();
            else Lobby(GameFlow.Instance.Room);
        }

        void Door()
        {
            var top = new Vector2(0.5f, 1f);
            var make = UiKit.Panel("Make", Root, top, new Vector2(-440f, -220f), new Vector2(820f, 440f)).rectTransform;
            Heading(make, "friendly.make_title", "friendly.make_hint");
            _create = UiKit.MakeButton("Create", make, "friendly.create", Create, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(520f, 110f), "Icon_play", primary: true);

            var join = UiKit.Panel("JoinPanel", Root, top, new Vector2(440f, -220f), new Vector2(820f, 440f)).rectTransform;
            Heading(join, "friendly.join_title", "friendly.join_hint");
            _code = Field(join, "friendly.code_placeholder", new Vector2(-150f, -240f), new Vector2(430f, 110f), 54, _typedCode);
            _code.characterLimit = RoomCode.Length + 2; // a space or a dash is forgiven
            _join = UiKit.MakeButton("JoinRoom", join, "join.go", Join, top, new Vector2(230f, -240f), new Vector2(280f, 110f), primary: true);

            var server = UiKit.Panel("Server", Root, top, new Vector2(0f, -690f), new Vector2(1700f, 220f)).rectTransform;
            var label = UiKit.Label("Label", server, "friendly.server", 26, TextAnchor.MiddleLeft, TopLeft, new Vector2(40f, -40f), new Vector2(520f, 110f));
            label.color = UiKit.Muted;
            _address = Field(server, "join.placeholder", new Vector2(80f, -40f), new Vector2(620f, 90f), 36, _typedAddress);
            _address.characterLimit = 60;
            _address.keyboardType = TouchScreenKeyboardType.URL;
            _status = UiKit.Label("Status", server, null, 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1600f, 60f));
        }

        static void Heading(RectTransform p, string title, string hint)
        {
            var top = new Vector2(0.5f, 1f);
            UiKit.Label("Title", p, title, 40, TextAnchor.MiddleCenter, top, new Vector2(0f, -40f), new Vector2(740f, 60f)).fontStyle = FontStyle.Bold;
            UiKit.Label("Hint", p, hint, 26, TextAnchor.UpperCenter, top, new Vector2(0f, -115f), new Vector2(720f, 100f)).color = UiKit.Muted;
        }

        static InputField Field(RectTransform p, string placeholder, Vector2 pos, Vector2 size, int font, string text)
        {
            var box = UiKit.Img("Field", p, "Slice_tab-selected", new Vector2(0.5f, 1f), pos, size, raycast: true);
            var input = box.gameObject.AddComponent<InputField>();
            var t = UiKit.Label("Text", box.rectTransform, null, font, TextAnchor.MiddleLeft, Centre, Vector2.zero, size - new Vector2(60f, 20f));
            t.supportRichText = false;
            var ph = UiKit.Label("Placeholder", box.rectTransform, placeholder, font, TextAnchor.MiddleLeft, Centre, Vector2.zero, size - new Vector2(60f, 20f));
            ph.color = UiKit.Muted;
            input.textComponent = t;
            input.placeholder = ph;
            input.text = text ?? "";
            return input;
        }

        void Lobby(RoomView r)
        {
            var flow = GameFlow.Instance;
            var mine = LocalPlayer.SelectedRobot.Def;
            Seat("red", -1f, LocalPlayer.DisplayName, mine, flow.RoomReady);
            RobotDef theirs = null;
            foreach (var d in GameData.Robots) if (d.Id == r.FoeRobot) theirs = d;
            Seat("blue", 1f, !r.FoeHere ? L.T("friendly.waiting") : r.FoeName.Length > 0 ? r.FoeName : L.T("friendly.friend"), r.FoeHere ? theirs : null, r.FoeHere && r.FoeReady);

            var p = UiKit.Panel("Code", Root, new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(520f, 300f)).rectTransform;
            UiKit.Label("Label", p, "friendly.code", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(460f, 44f)).color = UiKit.Muted;
            var code = UiKit.Label("Value", p, null, 76, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(480f, 100f));
            code.text = r.Code;
            code.fontStyle = FontStyle.Bold;
            code.color = UiKit.Hazard;
            UiKit.Label("Stake", p, "friendly.stake", 22, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0f, -195f), new Vector2(460f, 80f)).color = UiKit.Muted;

            var ready = UiKit.MakeButton("Ready", Root, flow.RoomReady ? "friendly.not_ready" : "friendly.ready", () => { flow.SetRoomReady(!flow.RoomReady); Show(); },
                new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(460f, 120f), primary: !flow.RoomReady);
            if (!r.FoeHere) UiKit.SetEnabled(ready, false);
            UiKit.MakeButton("Leave", Root, "friendly.leave", flow.CancelJoin, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(460f, 100f));
        }

        void Seat(string colour, float side, string who, RobotDef robot, bool ready)
        {
            var p = UiKit.Panel(colour, Root, Centre, new Vector2(side * 590f, -70f), new Vector2(600f, 720f)).rectTransform;
            if (robot != null)
            {
                var pic = UiKit.Img("Robot", p, Art.Robot(robot, colour), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(540f, 460f));
                if (side > 0f) pic.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                UiKit.Label("RobotName", p, null, 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(540f, 46f)).text = robot.Name;
            }
            var name = UiKit.Label("Who", p, null, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, robot != null ? 155f : 340f), new Vector2(540f, 60f));
            name.supportRichText = false;
            name.text = who;
            name.fontStyle = FontStyle.Bold;
            name.color = robot == null ? UiKit.Muted : colour == "red" ? Bad : new Color(0.45f, 0.65f, 1f);
            if (robot == null) return;
            var state = UiKit.Label("State", p, ready ? "friendly.is_ready" : "friendly.is_not_ready", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 45f), new Vector2(540f, 50f));
            state.fontStyle = FontStyle.Bold;
            state.color = ready ? Good : UiKit.Muted;
        }

        void Create()
        {
            var rng = new DetRandom((uint)Random.Range(1, int.MaxValue));
            Enter(RoomMode.Create, RoomCode.Generate(ref rng));
        }

        void Join()
        {
            string code = RoomCode.Normalize(_code.text);
            if (!RoomCode.IsValid(code)) { GameFlow.Instance.FailJoin("friendly.bad_code"); return; }
            Enter(RoomMode.Join, code);
        }

        void Enter(RoomMode mode, string code)
        {
            string address = _address.text.Trim();
            if (address.Length == 0 || address.IndexOf(' ') >= 0) { GameFlow.Instance.FailJoin("join.bad_address"); return; }
            if (!AutoPlay.Requested) GameSettings.ServerAddress = address;
            GameFlow.Instance.Connect(address, mode, code);
        }

        public override void Tick()
        {
            var flow = GameFlow.Instance;
            if (Signature() != _shown) Show();
            if (_create == null) return;
            string key = flow.JoinStatus;
            _status.text = key == null ? "" : L.T(key);
            _status.color = flow.Joining ? UiKit.Hazard : Bad;
            foreach (var b in new[] { _create, _join })
            {
                UiKit.SetEnabled(b, !flow.Joining);
                if (!flow.Joining) b.image.color = UiKit.Primary;
            }
            _code.interactable = _address.interactable = !flow.Joining;
        }

        public override void OnClose() => GameFlow.Instance.CancelJoin();
    }
}
