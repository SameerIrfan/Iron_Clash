using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using IronClash.Core.Numerics;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The 3D robot on menu screens (Home, Garage): the player's selected robot with its fitted add-ons, standing in
    /// the screen's background art. On the garage art it stands on the painted turntable, on the title art on the arena
    /// floor: the camera copies the painting's low angle and scale, a soft shadow grounds it, and red and blue rim
    /// lights match the painted corner lights. It turns slowly by itself, or follows a drag.
    /// </summary>
    public sealed class Showcase : MonoBehaviour
    {
        Fx _fx;
        Camera _cam;
        RobotView _view;
        MatchState _state;
        Transform _shadow;
        const float FrontView = Mathf.PI + 0.6f, RearView = 0.6f; // three-quarter views
        float _heading = FrontView;
        float? _turnTo;
        float _spinVelocity, _dragVelocity, _sinceDrag = 99f;
        bool _tilted, _held;

        /// <summary>The paint panel is open: the robot turns to show its side and back (it stays on the ground).</summary>
        public bool Tilted
        {
            get => _tilted;
            set
            {
                if (value && !_tilted) { _heading = 0.35f; _spinVelocity = 0f; }
                if (!value && _tilted) _heading = FrontView;
                _turnTo = null;
                _tilted = value;
            }
        }

        /// <summary>Turns the robot to show its front, or its back when what was just fitted sits there (a drag takes over).</summary>
        public void Face(bool rear)
        {
            _spinVelocity = 0f;
            _turnTo = rear ? RearView : FrontView;
        }

        /// <summary>Stands the robot the way it is first seen, three quarters from the front, whichever way it was last turned.</summary>
        public void Stand()
        {
            _spinVelocity = 0f;
            _turnTo = null;
            _heading = FrontView;
        }

        /// <summary>The paint panel's Flair tab is open: the robot leaves its trail as if driving.</summary>
        public bool TrailPreview;

        string _key;
        /// <summary>A victory pose being shown in the paint shop.</summary>
        VictoryPose _pose;

        public static Showcase Create(Transform parent, Fx fx, Camera cam)
        {
            var go = new GameObject("Showcase");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Showcase>();
            s._fx = fx;
            s._cam = cam;
            // Soft contact shadow on the painted floor
            var shadow = Greybox.Primitive(PrimitiveType.Quad);
            shadow.name = "Shadow";
            shadow.transform.SetParent(go.transform, false);
            var m = new Material(Resources.Load<Shader>("Shaders/ContactShadow"));
            m.SetFloat("_Strength", 0.9f);
            var mr = shadow.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.sortingOrder = 10; // after the background picture (its canvas sorts at -100)
            m.renderQueue = 3100;
            s._shadow = shadow.transform;
            // Rim lights in the painted corner colours: red on the left, blue on the right, a little behind the robot
            RimLight(go.transform, new Vector3(-2.6f, 1.3f, 0.9f), new Color(1f, 0.16f, 0.12f), 5f);
            RimLight(go.transform, new Vector3(2.6f, 1.3f, 0.9f), new Color(0.2f, 0.45f, 1f), 5f);
            s.gameObject.SetActive(false);
            return s;
        }

        /// <summary>Shows a robot with these add-ons (rebuilt only when something changed).</summary>
        public void Show(string robotId, int level, IList<string> addOnIds, IronClash.Core.Progression.Customisation paint = null, float condition = 1f)
        {
            gameObject.SetActive(true);
            string key = robotId + "|" + level + "|" + string.Join(",", addOnIds) + "|" + IronClash.Core.Progression.Cosmetics.Key(paint) + "|" + Mathf.RoundToInt(condition * 20f);
            if (key == _key && _view != null) return;
            _key = key;
            if (_view != null) Destroy(_view.gameObject);
            _pose = null;
            var loadout = MatchSetup.Loadout(robotId, addOnIds);
            loadout.RobotLevel = level;
            loadout.Condition = condition; // the garage shows the robot's wear and scorch from its condition
            _state = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1);
            var sim = _state.Robots[0];
            sim.Pos = Vec2.Zero;
            _view = RobotView.Create(sim, PracticeSession.PlayerPaint, _fx, transform, paint);
            _view.Parked = true;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            if (_pose != null) { _view.Unstage(); _pose = null; }
        }

        /// <summary>Plays a victory pose on the robot (the paint shop's Victory tab), with its horn when given.</summary>
        public void PlayPose(string id, string horn = null)
        {
            if (_view == null) return;
            _view.Unstage();
            _view.Render(Vec2.Zero, _heading, 1f); // where it stands now, to pose from
            _pose = new VictoryPose(_view, id, _state.Robots[0].Primary?.Def, _fx, null, 99f) { Horn = horn };
        }

        static void RimLight(Transform parent, Vector3 pos, Color c, float intensity)
        {
            var l = new GameObject("Rim Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = 5.5f;
            l.shadows = LightShadows.None;
        }

        /// <summary>
        /// Where the robot stands in a background picture: the ground point (0..1 across and up the picture), a floor
        /// width there as a fraction of the picture's width and that width in metres (sets the robot's size), and the
        /// camera's downward tilt in degrees (matches the painting's eye height).
        /// </summary>
        readonly struct Stage
        {
            public readonly Vector2 Ground;
            public readonly float Width, Metres, Pitch;
            public Stage(float u, float v, float width, float metres, float pitch)
            { Ground = new Vector2(u, v); Width = width; Metres = metres; Pitch = pitch; }
        }

        static Stage? StageFor(string background) => background switch
        {
            // The painted turntable: its top centre, its full width, a 5.2 m deck, eye level a little above it
            "Bg_garage" => new Stage(0.669f, 0.406f, 0.578f, 5.2f, 3f),
            // The arena floor in front of the cage, the robot standing above its name
            "Bg_title" => new Stage(0.5f, 0.3f, 0.55f, 4.8f, 9f),
            _ => null,
        };

        /// <summary>
        /// Turn from a horizontal drag (pixels this frame, called every frame the finger is down). The robot follows the
        /// finger (a swipe across the whole screen is about three quarters of a turn, whatever the screen's resolution) and
        /// after letting go glides on a little and stops; it does not spin by itself again until a few seconds later.
        /// </summary>
        public void Drag(float dx)
        {
            float turn = -dx / Mathf.Max(320f, Screen.width) * 4.7f;
            _heading += turn;
            float v = turn / Mathf.Max(Time.unscaledDeltaTime, 1f / 120f);
            _dragVelocity = Mathf.Lerp(_dragVelocity, v, 0.35f);
            _held = true;
            _turnTo = null;
            _sinceDrag = 0f;
            _spinVelocity = 0f;
        }

        /// <summary>
        /// Frames the robot in the background art (see <see cref="StageFor"/>), or, on other art, so it stands at
        /// <paramref name="viewport"/> (0..1 across and up the screen).
        /// </summary>
        public void Tick(Vector2 viewport, bool autoSpin, string background = null)
        {
            if (_view == null) return;
            if (_held)
            {
                // The finger is up (no Drag this frame): keep a little of its speed, at most half a turn a second
                if (_sinceDrag > 0f) { _held = false; _spinVelocity = Mathf.Clamp(_dragVelocity, -3f, 3f); _dragVelocity = 0f; }
            }
            else
            {
                _heading += _spinVelocity * Time.deltaTime;
                _spinVelocity *= Mathf.Exp(-5f * Time.deltaTime);
                if (Mathf.Abs(_spinVelocity) < 0.02f) _spinVelocity = 0f;
            }
            _sinceDrag += Time.deltaTime;
            if (_turnTo.HasValue)
            {
                float left = Mathf.DeltaAngle(_heading * Mathf.Rad2Deg, _turnTo.Value * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                _heading += left * (1f - Mathf.Exp(-6f * Time.deltaTime));
                if (Mathf.Abs(left) < 0.01f) _turnTo = null;
            }
            // The slow turn on the home screen waits until the player has left the robot alone for a while
            if (autoSpin && _sinceDrag > 4f && _spinVelocity == 0f) _heading += 0.25f * Time.deltaTime;
            var sim = _state.Robots[0];
            sim.Heading = _heading;
            if (_pose != null)
            {
                _pose.Tick(Time.deltaTime);
                if (_pose.Done) { _view.Unstage(); _pose = null; }
            }
            _view.Render(Vec2.Zero, _heading, 1f);
            if (TrailPreview && _pose == null) _view.PreviewTrail(Time.deltaTime);
            _view.PreviewWind = TrailPreview && _pose == null ? 0.75f : 0.2f; // a breeze in the garage, a drive on the flair tabs

            float r = sim.Def.Radius;
            _shadow.localPosition = new Vector3(0f, 0.01f, 0f);
            _shadow.localRotation = Quaternion.Euler(90f, _heading * Mathf.Rad2Deg, 0f);
            _shadow.localScale = new Vector3(r * 3.6f, r * 4f, 1f);

            var stage = StageFor(background);
            if (stage.HasValue) { FrameOnStage(stage.Value); return; }

            // Camera: a little above, looking down at the robot; shifted so the robot lands at the asked spot.
            float dist = 4.2f + r * 2.4f;
            var target = new Vector3(0f, 0.55f, 0f);
            var dir = new Vector3(0f, 0.42f, -1f).normalized;
            var pos = target + dir * dist;
            float halfH = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * dist;
            float halfW = halfH * _cam.aspect;
            var right = Vector3.right;
            var up = Vector3.Cross(-dir, right).normalized; // camera up for a camera facing -dir
            // Move the camera (not the robot) so the robot appears off-centre
            var offset = -right * ((viewport.x - 0.5f) * 2f * halfW) - up * ((viewport.y - 0.5f) * 2f * halfH);
            _cam.transform.SetPositionAndRotation(pos + offset, Quaternion.LookRotation(target - pos, Vector3.up));
        }

        /// <summary>
        /// Puts the camera where the painting's camera was: tilted down by the stage's pitch, far enough back that the
        /// stage's floor width covers the same share of the picture, and slid sideways and up (not turned) so the robot's
        /// ground point lands on the painted spot. The picture fills the screen and is cropped (UiRouter), so picture
        /// coordinates are converted to the screen's first.
        /// </summary>
        void FrameOnStage(Stage st)
        {
            const float picture = 16f / 9f;
            float aspect = _cam.aspect;
            Vector2 p;
            float widthOnScreen;
            if (aspect >= picture)
            {
                float h = aspect / picture; // the picture is taller than the screen: top and bottom cropped
                p = new Vector2(st.Ground.x, 0.5f + (st.Ground.y - 0.5f) * h);
                widthOnScreen = st.Width;
            }
            else
            {
                float w = picture / aspect; // wider than the screen: the sides cropped
                p = new Vector2(0.5f + (st.Ground.x - 0.5f) * w, st.Ground.y);
                widthOnScreen = st.Width * w;
            }
            var rot = Quaternion.Euler(st.Pitch, 0f, 0f);
            Vector3 forward = rot * Vector3.forward, right = rot * Vector3.right, up = rot * Vector3.up;
            float tan = Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float depth = st.Metres / (2f * widthOnScreen * tan * aspect);
            float halfH = tan * depth, halfW = halfH * aspect;
            var pos = -forward * depth - right * ((p.x - 0.5f) * 2f * halfW) - up * ((p.y - 0.5f) * 2f * halfH);
            _cam.transform.SetPositionAndRotation(transform.position + pos, rot);
        }
    }
}
