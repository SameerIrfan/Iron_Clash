using UnityEngine;

namespace IronClash.Client
{
    /// <summary>Low graphics has no real shadows: a soft dark disc keeps a robot on the ground instead, for one draw call.</summary>
    public sealed class GroundShadow : MonoBehaviour
    {
        const float Height = 0.014f; // over the painted logo, under the hazard glow

        static Material _mat;
        Transform _disc;

        public static void Add(RobotView robot)
        {
            var s = robot.gameObject.AddComponent<GroundShadow>();
            var go = Greybox.Primitive(PrimitiveType.Quad);
            go.name = "GroundShadow";
            if (_mat == null)
            {
                _mat = new Material(Resources.Load<Shader>("Shaders/ContactShadow")) { renderQueue = 3001 };
                _mat.SetFloat("_Strength", 0.8f);
            }
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s._disc = go.transform;
            s._disc.SetParent(robot.transform.parent, false);
            s._disc.localScale = Vector3.one * (robot.Radius * 2.9f);
            s._disc.rotation = Quaternion.Euler(90f, 0f, 0f);
            s.Refresh();
        }

        void OnEnable() => GameSettings.Changed += Refresh;
        void OnDisable() => GameSettings.Changed -= Refresh;

        void Refresh()
        {
            if (_disc != null) _disc.gameObject.SetActive(GameSettings.GraphicsQuality == GameSettings.Quality.Low);
        }

        void LateUpdate()
        {
            var p = transform.position;
            _disc.position = new Vector3(p.x, Height, p.z);
        }

        void OnDestroy()
        {
            if (_disc != null) Destroy(_disc.gameObject);
        }
    }
}
