using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Angled follow camera (GDD 2.2 option A). Frames the player and opponent together, leaning toward
    /// the player, and pulls back as they separate. Shake is capped so big hits stay readable (GDD 21).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Cam;
        Vector3 _focus;
        float _distance = 15f;
        float _shake;
        bool _snap = true;

        static readonly Vector3 ViewDir = new Vector3(0f, 0.78f, -0.62f).normalized;

        public static CameraRig Create()
        {
            var go = new GameObject("Camera");
            var rig = go.AddComponent<CameraRig>();
            rig.Cam = go.AddComponent<Camera>();
            rig.Cam.fieldOfView = 42f;
            rig.Cam.nearClipPlane = 0.3f;
            rig.Cam.farClipPlane = 120f;
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.07f, 0.075f, 0.09f);
            go.AddComponent<AudioListener>();
            return rig;
        }

        public void Snap() => _snap = true;

        /// <summary>Camera kick. Scaled by the "reduce screen shake" accessibility setting.</summary>
        public void Shake(float amount) => _shake = Mathf.Min(0.35f, Mathf.Max(_shake, amount * GameSettings.ShakeScale));

        public void Frame(Vector3 player, Vector3 opponent)
        {
            var target = Vector3.Lerp(player, opponent, 0.4f);
            float spread = Vector3.Distance(player, opponent);
            float targetDistance = Mathf.Clamp(11f + spread * 0.7f, 13f, 22f);
            // Phones in portrait-ish aspect need a little more distance.
            if (Cam.aspect < 1.6f) targetDistance *= 1.15f;

            float k = _snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 4f);
            _focus = Vector3.Lerp(_focus, target, k);
            _distance = Mathf.Lerp(_distance, targetDistance, _snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 2f));
            _snap = false;

            var pos = _focus + ViewDir * _distance;
            if (_shake > 0f)
            {
                pos += Random.insideUnitSphere * _shake;
                _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 1.5f);
            }
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(_focus - pos + Vector3.up * 0.5f, Vector3.up);
        }

        public void Overview(Vector3 center)
        {
            _focus = center;
            var pos = center + new Vector3(Mathf.Sin(Time.time * 0.15f) * 6f, 0, 0) + ViewDir * 22f;
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(center - pos, Vector3.up);
        }
    }
}
