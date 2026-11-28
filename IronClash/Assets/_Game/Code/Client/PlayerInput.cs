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
        public bool Primary, Secondary, Boost, Tap;

        // Touch joystick state, in GUI coordinates (origin top-left).
        public bool StickActive;
        public Vector2 StickOrigin, StickKnob;
        int _stickTouch = -1;

        /// <summary>Screen scale times the player's control-size setting.</summary>
        public float UiScale => Screen.height / 1080f * GameSettings.ControlScale;
        public float StickRadius => 130f * UiScale;
        /// <summary>Buttons sit on the right, or on the left with the left-handed setting.</summary>
        float FromEdge(float px) => GameSettings.LeftHanded ? px * UiScale : Screen.width - px * UiScale;
        public Vector2 PrimaryCenter => new Vector2(FromEdge(230f), Screen.height - 230f * UiScale);
        public float PrimaryRadius => 120f * UiScale;
        public Vector2 SecondaryCenter => new Vector2(FromEdge(450f), Screen.height - 130f * UiScale);
        public float SecondaryRadius => 80f * UiScale;
        public Vector2 BoostCenter => new Vector2(FromEdge(130f), Screen.height - 470f * UiScale);
        public float BoostRadius => 80f * UiScale;
        /// <summary>The joystick appears where a thumb lands in this zone (left 45%, or right 45% when left-handed).</summary>
        public bool InStickZone(Vector2 gui) => GameSettings.LeftHanded ? gui.x > Screen.width * 0.55f : gui.x < Screen.width * 0.45f;
        /// <summary>Draw the touch layout even without a touchscreen (autoplay screenshots on PC: -touchui).</summary>
        public static bool ForceTouchUi;
        public bool HasTouch => Touchscreen.current != null || ForceTouchUi;

        public void Update()
        {
            Stick = Vector2.zero;
            Primary = Secondary = Boost = Tap = false;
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
            Tap |= k.spaceKey.isPressed || k.jKey.isPressed;
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed && !HasTouch) Tap = true;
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
            Tap |= g.buttonSouth.isPressed;
        }

        void ReadTouch()
        {
            var ts = Touchscreen.current;
            if (ts == null) { StickActive = false; return; }

            bool stickStillDown = false;
            foreach (var touch in ts.touches)
            {
                if (!touch.press.isPressed) continue;
                int id = touch.touchId.ReadValue();
                var p = touch.position.ReadValue();
                var gui = new Vector2(p.x, Screen.height - p.y);
                Tap = true;

                if (id == _stickTouch)
                {
                    stickStillDown = true;
                    var delta = gui - StickOrigin;
                    if (delta.magnitude > StickRadius) delta = delta.normalized * StickRadius;
                    StickKnob = StickOrigin + delta;
                    Stick += new Vector2(delta.x, -delta.y) / StickRadius;
                    continue;
                }
                if (_stickTouch < 0 && InStickZone(gui) && touch.press.wasPressedThisFrame)
                {
                    _stickTouch = id;
                    StickOrigin = StickKnob = gui;
                    stickStillDown = true;
                    continue;
                }
                if (Vector2.Distance(gui, PrimaryCenter) < PrimaryRadius * 1.15f) Primary = true;
                else if (Vector2.Distance(gui, SecondaryCenter) < SecondaryRadius * 1.15f) Secondary = true;
                else if (Vector2.Distance(gui, BoostCenter) < BoostRadius * 1.15f) Boost = true;
            }
            if (!stickStillDown) _stickTouch = -1;
            StickActive = _stickTouch >= 0;
        }

        /// <summary>Camera looks along +Z, so stick up = sim +Y (away from the camera).</summary>
        public InputCmd ToCmd(bool finalBlowPhase)
        {
            var b = InputButtons.None;
            if (finalBlowPhase)
            {
                if (Tap) b |= InputButtons.FinalBlowTap;
                return new InputCmd(0, 0, b);
            }
            if (Primary) b |= InputButtons.Primary;
            if (Secondary) b |= InputButtons.Secondary;
            if (Boost) b |= InputButtons.Boost;
            return new InputCmd(Stick.x, Stick.y, b);
        }
    }
}
