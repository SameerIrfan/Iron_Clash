using IronClash.Core.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace IronClash.Client
{
    /// <summary>
    /// Reads touch, keyboard and gamepad into an InputCmd.
    /// Touch: floating joystick on the left 45% of the screen; Attack, Secondary and Boost buttons on the right.
    /// Keyboard: WASD/arrows to drive, J attack, K secondary, L or Shift boost, Space for the Final Blow tap.
    /// </summary>
    public sealed class PlayerInput
    {
        public Vector2 Stick;
        public bool Primary, Secondary, Boost;
        /// <summary>Something was pressed since the last command. The Final Blow wants a fresh press, not a held button.</summary>
        bool _tapped, _wasFinalBlow;

        // Touch joystick state, in GUI coordinates (origin top-left).
        public bool StickActive;
        public Vector2 StickOrigin, StickKnob;
        int _stickTouch = -1;

        /// <summary>Screen scale times the player's control-size setting.</summary>
        public float UiScale => Scale;
        public static float Scale => Screen.height / 1080f * GameSettings.ControlScale;
        public float StickRadius => 130f * UiScale;

        /// <summary>The touch buttons, in the order the settings keep their places.</summary>
        public const int AttackButton = 0, AddOnButton = 1, BoostButton = 2, ButtonCount = 3;
        /// <summary>Where each button starts: its centre in 1080p units from the buttons' side of the screen and from the bottom.</summary>
        public static readonly Vector2[] DefaultSpots = { new Vector2(230f, 230f), new Vector2(450f, 130f), new Vector2(130f, 470f) };
        /// <summary>Each button's radius in 1080p units.</summary>
        public static readonly float[] Radii = { 120f, 80f, 80f };
        /// <summary>The share of the screen, on the other side from the buttons, where the joystick appears.</summary>
        public const float StickShare = 0.45f;

        /// <summary>A button's place: where the player moved it, or where it started.</summary>
        public static Vector2 Spot(int button) => GameSettings.ButtonAt(button) ?? DefaultSpots[button];

        /// <summary>A button's centre in GUI pixels (y down): on the right, or the left with the left-handed setting; kept
        /// whole on the screen and out of the joystick's side, whatever screen the place was set on.</summary>
        public static Vector2 CentreOf(int button) => ToGui(Spot(button), Radii[button] * Scale);

        public static Vector2 ToGui(Vector2 spot, float radius)
        {
            float s = Scale;
            float fromEdge = Mathf.Clamp(spot.x * s, radius, Mathf.Max(radius, Screen.width * (1f - StickShare) - radius));
            float up = Mathf.Clamp(spot.y * s, radius, Mathf.Max(radius, Screen.height - radius));
            return new Vector2(GameSettings.LeftHanded ? fromEdge : Screen.width - fromEdge, Screen.height - up);
        }

        /// <summary>The place a button centred at <paramref name="gui"/> (GUI pixels) would be saved as.</summary>
        public static Vector2 SpotAt(Vector2 gui) =>
            new Vector2((GameSettings.LeftHanded ? gui.x : Screen.width - gui.x) / Scale, (Screen.height - gui.y) / Scale);

        public Vector2 PrimaryCenter => CentreOf(AttackButton);
        public float PrimaryRadius => Radii[AttackButton] * UiScale;
        public Vector2 SecondaryCenter => CentreOf(AddOnButton);
        public float SecondaryRadius => Radii[AddOnButton] * UiScale;
        public Vector2 BoostCenter => CentreOf(BoostButton);
        public float BoostRadius => Radii[BoostButton] * UiScale;
        /// <summary>The joystick appears where a thumb lands in this zone (left 45%, or right 45% when left-handed).</summary>
        public bool InStickZone(Vector2 gui) => GameSettings.LeftHanded ? gui.x > Screen.width * (1f - StickShare) : gui.x < Screen.width * StickShare;

        /// <summary>The button under a thumb at <paramref name="gui"/>, or -1.</summary>
        static int ButtonUnder(Vector2 gui)
        {
            for (int b = 0; b < ButtonCount; b++)
                if (Vector2.Distance(gui, CentreOf(b)) < Radii[b] * Scale * 1.15f) return b;
            return -1;
        }
        /// <summary>Draw the touch layout even without a touchscreen (autoplay screenshots on PC: -touchui).</summary>
        public static bool ForceTouchUi;
        public bool HasTouch => Touchscreen.current != null || ForceTouchUi;

        public void Update()
        {
            Stick = Vector2.zero;
            Primary = Secondary = Boost = false;
            ReadKeyboard();
            ReadGamepad();
            ReadTouch();
            if (Stick.sqrMagnitude > 1f) Stick.Normalize();
        }

        void ReadKeyboard()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) Stick.y += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) Stick.y -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) Stick.x += 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) Stick.x -= 1f;
            Primary |= k.jKey.isPressed;
            Secondary |= k.kKey.isPressed;
            Boost |= k.lKey.isPressed || k.leftShiftKey.isPressed;
            _tapped |= k.spaceKey.wasPressedThisFrame || k.jKey.wasPressedThisFrame;
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame && !HasTouch) _tapped = true;
        }

        void ReadGamepad()
        {
            var g = Gamepad.current;
            if (g == null) return;
            var s = g.leftStick.ReadValue();
            if (s.sqrMagnitude > 0.04f) Stick += s;
            Primary |= g.buttonSouth.isPressed || g.rightTrigger.isPressed;
            Secondary |= g.buttonEast.isPressed || g.leftTrigger.isPressed;
            Boost |= g.rightShoulder.isPressed || g.buttonWest.isPressed;
            _tapped |= g.buttonSouth.wasPressedThisFrame;
        }

        void ReadTouch()
        {
            var ts = Touchscreen.current;
            if (ts == null) { StickActive = false; return; }

            bool stickStillDown = false;
            foreach (var touch in ts.touches)
            {
                _tapped |= touch.press.wasPressedThisFrame; // also one that came and went within a frame
                if (!touch.press.isPressed) continue;
                int id = touch.touchId.ReadValue();
                var p = touch.position.ReadValue();
                var gui = new Vector2(p.x, Screen.height - p.y);

                if (id == _stickTouch)
                {
                    stickStillDown = true;
                    var delta = gui - StickOrigin;
                    if (delta.magnitude > StickRadius) delta = delta.normalized * StickRadius;
                    StickKnob = StickOrigin + delta;
                    Stick += new Vector2(delta.x, -delta.y) / StickRadius;
                    continue;
                }
                // A button comes first, so one the player moved near the joystick's side still answers
                int button = ButtonUnder(gui);
                if (button < 0 && _stickTouch < 0 && InStickZone(gui) && touch.press.wasPressedThisFrame)
                {
                    _stickTouch = id;
                    StickOrigin = StickKnob = gui;
                    stickStillDown = true;
                    continue;
                }
                if (button == AttackButton) Primary = true;
                else if (button == AddOnButton) Secondary = true;
                else if (button == BoostButton) Boost = true;
            }
            if (!stickStillDown) _stickTouch = -1;
            StickActive = _stickTouch >= 0;
        }

        /// <summary>Camera looks along +Z, so stick up = sim +Y (away from the camera).</summary>
        public InputCmd ToCmd(bool finalBlowPhase)
        {
            var b = InputButtons.None;
            bool tapped = _tapped && _wasFinalBlow; // a press from the fight does not count
            _tapped = false;
            _wasFinalBlow = finalBlowPhase;
            if (finalBlowPhase)
            {
                if (tapped) b |= InputButtons.FinalBlowTap;
                return new InputCmd(0, 0, b);
            }
            if (Primary) b |= InputButtons.Primary;
            if (Secondary) b |= InputButtons.Secondary;
            if (Boost) b |= InputButtons.Boost;
            return new InputCmd(Stick.x, Stick.y, b);
        }
    }
}
