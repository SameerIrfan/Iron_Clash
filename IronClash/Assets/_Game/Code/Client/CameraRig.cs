using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Angled follow camera (GDD 2.2 option A). Frames the player and opponent together, leaning toward
    /// the player, and pulls back as they separate. Shake is capped so big hits stay readable (GDD 21).
    /// Hits also kick the lens in for a moment. For the Final Blow a cinematic shot (<see cref="Cinematic"/>) takes over:
    /// low, close and circling, on real time so it keeps moving smoothly while the action is in slow motion.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Cam;
        Vector3 _focus;
        float _distance = 15f;
        float _shake, _kick;
        bool _snap = true;
        public const float Fov = 42f;

        static readonly Vector3 ViewDir = new Vector3(0f, 0.78f, -0.62f).normalized;

        // The cinematic shot asked for this frame, where it is now, and how far it has taken over (0..1)
        bool _cinemaAsked;
        Vector3 _cinFocus, _cinPos, _shotFocus;
        float _cinYaw, _cinPitch, _cinDist, _cinRoom, _cinBlend;
        bool _cinFresh = true;

        public static CameraRig Create()
        {
            var go = new GameObject("Camera");
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.fieldOfView = Fov;
            rig.Cam.nearClipPlane = 0.3f;
            rig.Cam.farClipPlane = 120f;
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.07f, 0.075f, 0.09f);
            go.AddComponent<AudioListener>();
            return rig;
        }

        public void Snap() { _snap = true; _cinBlend = 0f; _cinFresh = true; }

        /// <summary>Closer, centred between the robots (the Final Blow).</summary>
        public bool Closeup;

        /// <summary>Camera kick. Scaled by the "reduce screen shake" accessibility setting.</summary>
        public void Shake(float amount) => _shake = Mathf.Min(0.35f, Mathf.Max(_shake, amount * GameSettings.ShakeScale));

        /// <summary>The lens punches in for a moment on a hit (0..1). Also scaled by the screen-shake setting.</summary>
        public void Kick(float amount) => _kick = Mathf.Min(1f, Mathf.Max(_kick, amount * GameSettings.ShakeScale));

        /// <summary>
        /// The cinematic shot for this frame: looking at <paramref name="focus"/> from <paramref name="yaw"/> degrees round
        /// (0 = from the south, the normal camera side), <paramref name="pitch"/> degrees up, <paramref name="distance"/> away.
        /// Ask every frame it should hold; it hands back to the follow camera smoothly once no longer asked for.
        /// </summary>
        /// <param name="room">Half the arena's side: the shot stays inside its walls, going up instead of out, so no post or
        /// fence comes between it and the robots. 0 for a shot that may stand outside.</param>
        public void Cinematic(Vector3 focus, float yaw, float pitch, float distance, float room = 0f)
        {
            _cinRoom = room;
            _cinemaAsked = true;
            _cinFocus = focus;
            _cinYaw = yaw;
            _cinPitch = pitch;
            _cinDist = distance;
        }

        public void Frame(Vector3 player, Vector3 opponent)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var target = Vector3.Lerp(player, opponent, Closeup ? 0.5f : 0.4f);
            float spread = Vector3.Distance(player, opponent);
            float targetDistance = Mathf.Clamp(11f + spread * 0.7f, 13f, 22f);
            if (Closeup) targetDistance = Mathf.Clamp(6f + spread * 0.7f, 8f, 16f);
            // Phones in portrait-ish aspect need a little more distance.
            if (Cam.aspect < 1.6f) targetDistance *= 1.15f;

            float k = _snap ? 1f : 1f - Mathf.Exp(-dt * 4f);
            _focus = Vector3.Lerp(_focus, target, k);
            _distance = Mathf.Lerp(_distance, targetDistance, _snap ? 1f : 1f - Mathf.Exp(-dt * (Closeup ? 4f : 2f)));
            _snap = false;

            var pos = _focus + ViewDir * _distance;
            var look = _focus + Vector3.up * 0.5f;

            // The cinematic shot glides to where it is asked to be, and blends in and out over the follow camera
            _cinBlend = Mathf.MoveTowards(_cinBlend, _cinemaAsked ? 1f : 0f, dt * (_cinemaAsked ? 2.5f : 1.5f));
            if (_cinemaAsked)
            {
                float aspect = Cam.aspect < 1.6f ? 1.15f : 1f;
                var want = _cinFocus + Quaternion.Euler(0f, _cinYaw, 0f) * (Quaternion.Euler(_cinPitch, 0f, 0f) * Vector3.back) * (_cinDist * aspect);
                if (_cinRoom > 0f)
                {
                    float wall = _cinRoom - 0.7f, far = (want - _cinFocus).sqrMagnitude;
                    float x = Mathf.Clamp(want.x, -wall, wall), z = Mathf.Clamp(want.z, -wall, wall);
                    if (x != want.x || z != want.z)
                    {
                        float dx = x - _cinFocus.x, dz = z - _cinFocus.z;
                        want = new Vector3(x, Mathf.Max(want.y, _cinFocus.y + Mathf.Sqrt(Mathf.Max(0f, far - dx * dx - dz * dz))), z);
                    }
                }
                if (_cinFresh) { _cinPos = pos; _shotFocus = look; _cinFresh = false; }
                float g = 1f - Mathf.Exp(-dt * 3f);
                _cinPos = Vector3.Lerp(_cinPos, want, g);
                _shotFocus = Vector3.Lerp(_shotFocus, _cinFocus, 1f - Mathf.Exp(-dt * 5f));
            }
            else if (_cinBlend <= 0f) _cinFresh = true;
            _cinemaAsked = false;
            if (_cinBlend > 0f)
            {
                float b = Mathf.SmoothStep(0f, 1f, _cinBlend);
                pos = Vector3.Lerp(pos, _cinPos, b);
                look = Vector3.Lerp(look, _shotFocus, b);
            }

            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            }
            Cam.fieldOfView = Fov * (1f - 0.08f * _kick * _kick);
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
        }

        public void Overview(Vector3 center)
        {
            _focus = center;
            Cam.fieldOfView = Fov;
            var pos = center + new Vector3(Mathf.Sin(Time.time * 0.15f) * 6f, 0, 0) + ViewDir * 22f;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(center - pos, Vector3.up);
        }
    }
}
