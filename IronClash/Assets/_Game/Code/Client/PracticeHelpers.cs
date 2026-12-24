using System.Collections.Generic;
using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Practice helpers (Ideas.md), on the floor while training against the dummy: the reach of the player's weapons as a fan
    /// in front of the robot (brighter while the dummy is in reach of the base weapon), and the dummy's hit zones as a ring
    /// round it: front grey, sides amber, rear red, where hits hurt most. The fan and the ring are drawn from the same
    /// numbers the fight uses (weapon range and arc, Simulation's zone arcs).
    /// </summary>
    public sealed class PracticeHelpers : MonoBehaviour
    {
        const float Height = 0.03f;
        static readonly Color Reach = new Color(1f, 0.82f, 0.2f), AddOnReach = new Color(0.35f, 0.8f, 1f);
        static readonly Color Front = new Color(0.92f, 0.94f, 0.97f, 0.6f), Side = new Color(1f, 0.62f, 0.1f, 0.75f), Rear = new Color(1f, 0.12f, 0.08f, 0.9f);
        /// <summary>Degrees left clear between two zones, so the edges between them read.</summary>
        const float Gap = 2f;

        PracticeSession _session;
        MatchState _bound;
        Transform _fan, _addOnFan, _rearFan, _ring;
        Material _fanMat;
        /// <summary>The sparring dummy's reach, red on the floor while it readies a strike and solid as it strikes.</summary>
        Transform _threat;
        Material _threatMat;

        public static PracticeHelpers Create(Transform parent, PracticeSession session)
        {
            var h = new GameObject("PracticeHelpers").AddComponent<PracticeHelpers>();
            h.transform.SetParent(parent, false);
            h._session = session;
            return h;
        }

        void LateUpdate()
        {
            var s = _session.State;
            bool show = s != null && s.Training && !s.IsOver;
            if (!show)
            {
                if (_bound != null) Clear();
                return;
            }
            if (_bound != s) Bind(s);
            var me = _session.View(0);
            var dummy = _session.View(1);
            // On the dodge course only the dummy's warning shows: the reach fan and the hit zones are for fighting it
            bool course = _session.Course != null;
            Place(_fan, course ? null : me);
            Place(_addOnFan, course ? null : me);
            Place(_rearFan, course ? null : me);
            Place(_ring, course ? null : dummy);
            Place(_threat, dummy);
            var spar = _session.Spar;
            if (_threat != null && spar != null)
            {
                float tell = spar.Tell;
                bool live = tell > 0f || spar.Striking;
                _threat.gameObject.SetActive(live && dummy != null);
                // Fills in over the tell, with a quickening pulse; full red as it strikes
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 28f, tell));
                float a = spar.Striking ? 1f : Mathf.Lerp(0.25f, 0.9f, tell) * Mathf.Lerp(0.7f, 1f, pulse);
                _threatMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, a));
            }
            // Brighter while the base weapon would land
            var r = s.Robots[0];
            bool inReach = r.Primary != null && Simulation.InReach(r, s.Robots[1], r.Primary.Def);
            _fanMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, inReach ? 1f : 0.55f));
        }

        static void Place(Transform t, Transform on)
        {
            if (t == null) return;
            t.gameObject.SetActive(on != null);
            if (on == null) return;
            var p = on.position;
            t.SetPositionAndRotation(new Vector3(p.x, Height, p.z), Quaternion.Euler(0f, on.eulerAngles.y, 0f));
        }

        void Bind(MatchState s)
        {
            Clear();
            _bound = s;
            var me = s.Robots[0];
            // The base weapon's reach: from the robot's nose to where its strike ends, across its arc
            if (me.Primary != null)
            {
                var w = me.Primary.Def;
                _fan = Make("Reach", Sector(me.Def.Front, me.Def.Front + w.Range, HalfArc(w.ArcDegrees), new Color(Reach.r, Reach.g, Reach.b, 0.6f)), out _fanMat);
            }
            // The longest reach of the add-on weapons at the front, and of those at the back, as a thin edge
            foreach (bool back in new[] { false, true })
            {
                WeaponDef far = null;
                foreach (var a in me.AddOnWeapons) if (a.Def.Rear == back && (far == null || a.Def.Range > far.Range)) far = a.Def;
                if (far == null) continue;
                float edge = me.Def.Edge(back) + far.Range, mid = back ? 180f : 0f, arc = HalfArc(far.ArcDegrees);
                var line = new MeshParts();
                line.Add(edge - 0.08f, edge, mid - arc, mid + arc, new Color(AddOnReach.r, AddOnReach.g, AddOnReach.b, 0.7f));
                var made = Make("AddOnReach", line.Build(), out _);
                if (back) _rearFan = made; else _addOnFan = made;
            }
            // The dummy's zones, just outside its body
            var dummy = s.Robots[1];
            if (s.Sparring && dummy.Primary != null)
            {
                var dw = dummy.Primary.Def;
                // Out past the robot it would hit, and a little wider than the strike, so it shows round the player
                float reach = dummy.Def.Front + dw.Range + s.Robots[0].Radius * 2f + 0.6f;
                _threat = Make("Threat", Sector(dummy.Radius * 1.1f + 0.5f, reach, Mathf.Min(180f, HalfArc(dw.ArcDegrees) + 22f), new Color(1f, 0.12f, 0.06f, 0.85f)), out _threatMat);
                _threat.gameObject.SetActive(false);
            }
            float inner = dummy.Radius * 1.1f, outer = inner + 0.45f;
            var ring = new MeshParts();
            float front = Simulation.FrontHalfArcDegrees, rear = Simulation.RearHalfArcDegrees;
            ring.Add(inner, outer, -front + Gap, front - Gap, Front);
            ring.Add(inner, outer, front + Gap, 180f - rear - Gap, Side);
            ring.Add(inner, outer, -(180f - rear) + Gap, -front - Gap, Side);
            ring.Add(inner, outer, 180f - rear + Gap, 180f + rear - Gap, Rear);
            _ring = Make("Zones", ring.Build(), out _);
        }

        static float HalfArc(float arcDegrees) => arcDegrees >= 360f ? 180f : arcDegrees * 0.5f;

        static Mesh Sector(float inner, float outer, float halfArc, Color c)
        {
            var m = new MeshParts();
            m.Add(inner, outer, -halfArc, halfArc, c);
            return m.Build();
        }

        Transform Make(string name, Mesh mesh, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            mat = new Material(Greybox.ParticleSmoke);
            mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // seen from either side
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void Clear()
        {
            foreach (Transform c in transform)
            {
                var f = c.GetComponent<MeshFilter>();
                if (f != null) Destroy(f.sharedMesh);
                var r = c.GetComponent<MeshRenderer>();
                if (r != null) Destroy(r.sharedMaterial);
                Destroy(c.gameObject);
            }
            _fan = _addOnFan = _rearFan = _ring = _threat = null;
            _bound = null;
        }

        /// <summary>Flat ring sectors on the floor, built up into one mesh with a colour per sector.</summary>
        internal sealed class MeshParts
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Color> _c = new List<Color>();
            readonly List<int> _t = new List<int>();

            /// <summary>Degrees clockwise from straight ahead (+Z), as headings are.</summary>
            public void Add(float inner, float outer, float fromDeg, float toDeg, Color c)
            {
                int steps = Mathf.Max(2, Mathf.CeilToInt((toDeg - fromDeg) / 6f));
                int start = _v.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float a = Mathf.Lerp(fromDeg, toDeg, i / (float)steps) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    _v.Add(dir * inner);
                    _v.Add(dir * outer);
                    _c.Add(c);
                    _c.Add(new Color(c.r, c.g, c.b, c.a * 0.8f)); // fades a little outwards
                }
                for (int i = 0; i < steps; i++)
                {
                    int k = start + i * 2;
                    _t.Add(k); _t.Add(k + 1); _t.Add(k + 3);
                    _t.Add(k); _t.Add(k + 3); _t.Add(k + 2);
                }
            }

            public Mesh Build()
            {
                var m = new Mesh();
                m.SetVertices(_v);
                m.SetColors(_c);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
