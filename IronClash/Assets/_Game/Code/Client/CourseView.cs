using IronClash.Core.Combat;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The dodge course on the arena floor (README 7j): a ring for each gate, in hazard yellow like the arena's markings. The
    /// next gate is bright, with a second ring pulsing out round it; the one after is plain; the rest are faint, so the whole
    /// route can be read at a glance. A chevron in front of the player's robot points the way to the next gate.
    /// </summary>
    public sealed class CourseView : MonoBehaviour
    {
        const float Height = 0.035f;
        static readonly Color Yellow = new Color(1f, 0.82f, 0.2f);

        PracticeSession _session;
        DodgeCourse _bound;
        Transform[] _rings = new Transform[0];
        Material[] _mats = new Material[0];
        Transform _pulse, _arrow;
        Material _pulseMat, _arrowMat;
        int _shown = -1;
        float _flash;

        public static CourseView Create(Transform parent, PracticeSession session)
        {
            var v = new GameObject("CourseView").AddComponent<CourseView>();
            v.transform.SetParent(parent, false);
            v._session = session;
            session.OnCourseGate += _ => v._flash = 1f;
            return v;
        }

        void LateUpdate()
        {
            var course = _session.Course;
            var s = _session.State;
            if (course == null || s == null)
            {
                if (_bound != null) Clear();
                return;
            }
            if (_bound != course) Bind(course);

            int next = course.NextIndex, after = (next + 1) % course.Gates.Length;
            for (int i = 0; i < _rings.Length; i++)
            {
                float a = i == next ? 1f : i == after ? 0.45f : 0.14f;
                _mats[i].SetColor("_BaseColor", new Color(1f, 1f, 1f, a));
                _rings[i].localScale = Vector3.one * (i == next ? 1f + 0.15f * _flash : 1f);
            }
            // The pulse grows out from the next gate and fades, again and again; it jumps to the new gate as one is reached
            if (_shown != next) { _shown = next; _pulse.position = Greybox.World(course.Gates[next], Height); }
            float t = Mathf.Repeat(Time.time * 1.4f, 1f);
            _pulse.localScale = Vector3.one * Mathf.Lerp(1f, 1.6f, t);
            _pulseMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, (1f - t) * 0.8f));
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 3f);

            // The chevron: just ahead of the robot, towards the gate, hidden once the robot is nearly there
            var me = _session.View(0);
            bool point = me != null && !s.IsOver && Vector3.Distance(me.position, Greybox.World(course.Next)) > DodgeCourse.GateRadius + 1.4f;
            _arrow.gameObject.SetActive(point);
            if (point)
            {
                var p = me.position;
                var to = Greybox.World(course.Next) - new Vector3(p.x, 0f, p.z);
                _arrow.SetPositionAndRotation(new Vector3(p.x, Height, p.z), Quaternion.LookRotation(new Vector3(to.x, 0f, to.z), Vector3.up));
                _arrowMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.65f + 0.25f * Mathf.Sin(Time.time * 6f)));
            }
        }

        void Bind(DodgeCourse course)
        {
            Clear();
            _bound = course;
            float r = DodgeCourse.GateRadius;
            _rings = new Transform[course.Gates.Length];
            _mats = new Material[course.Gates.Length];
            for (int i = 0; i < _rings.Length; i++)
            {
                var m = new PracticeHelpers.MeshParts();
                m.Add(r - 0.16f, r, 0f, 360f, Yellow);
                // Four notches outside the ring, like the marks round a target, so a ring reads as a gate and not a puddle
                for (int k = 0; k < 4; k++) m.Add(r + 0.05f, r + 0.3f, k * 90f - 7f, k * 90f + 7f, Yellow);
                _rings[i] = Make("Gate" + i, m.Build(), out _mats[i]);
                _rings[i].position = Greybox.World(course.Gates[i], Height);
            }
            var pulse = new PracticeHelpers.MeshParts();
            pulse.Add(r, r + 0.08f, 0f, 360f, Yellow);
            _pulse = Make("Pulse", pulse.Build(), out _pulseMat);
            // A chevron 1.5 to 2 m ahead of the robot's middle: two arms meeting at the point
            var arrow = new PracticeHelpers.MeshParts();
            arrow.Add(1.55f, 1.95f, -16f, -4f, Yellow);
            arrow.Add(1.55f, 1.95f, 4f, 16f, Yellow);
            arrow.Add(1.85f, 2.15f, -5f, 5f, Yellow);
            _arrow = Make("Arrow", arrow.Build(), out _arrowMat);
            _shown = -1;
        }

        Transform Make(string name, Mesh mesh, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            mat = new Material(Greybox.ParticleSmoke);
            mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return go.transform;
        }

        void Clear()
        {
            foreach (Transform c in transform)
            {
                var f = c.GetComponent<MeshFilter>();
                if (f != null) Destroy(f.sharedMesh);
                var rend = c.GetComponent<MeshRenderer>();
                if (rend != null) Destroy(rend.sharedMaterial);
                Destroy(c.gameObject);
            }
            _pulse = _arrow = null;
            _bound = null;
        }
    }
}
