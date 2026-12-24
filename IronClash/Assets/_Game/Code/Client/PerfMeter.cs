using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Measures a battle against the performance budgets (workflow Appendix B). Autoplay with -perf logs one line a match;
    /// the counters only exist in development builds. Frame times are this machine's, the counts are the same on a phone.
    /// </summary>
    public sealed class PerfMeter : MonoBehaviour
    {
        const float Megabyte = 1024f * 1024f;

        /// <summary>One counter: the worst and the average frame.</summary>
        sealed class Counter
        {
            public string Name;
            public ProfilerRecorder Recorder;
            public long Worst;
            double _sum;
            int _frames;

            public void Sample()
            {
                if (!Recorder.Valid) return;
                long v = Recorder.LastValue;
                if (v > Worst) Worst = v;
                _sum += v;
                _frames++;
            }

            public double Mean => _frames == 0 ? 0 : _sum / _frames;
            public void Clear() { Worst = 0; _sum = 0; _frames = 0; }
        }

        readonly List<Counter> _counters = new List<Counter>();
        readonly List<float> _frames = new List<float>();
        int _worstParticles, _worstLights, _tick;

        public static PerfMeter Create(Transform parent)
        {
            var m = new GameObject("PerfMeter").AddComponent<PerfMeter>();
            m.transform.SetParent(parent, false);
            return m;
        }

        void Awake()
        {
            Add(ProfilerCategory.Render, "Draw Calls Count");
            Add(ProfilerCategory.Render, "SetPass Calls Count");
            Add(ProfilerCategory.Render, "Triangles Count");
            Add(ProfilerCategory.Render, "Shadow Casters Count");
            Add(ProfilerCategory.Memory, "Total Used Memory");
            Add(ProfilerCategory.Memory, "Gfx Used Memory");
            Add(ProfilerCategory.Memory, "Texture Memory");
            Add(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void Add(ProfilerCategory category, string name) =>
            _counters.Add(new Counter { Name = name, Recorder = ProfilerRecorder.StartNew(category, name) });

        void OnDestroy()
        {
            foreach (var c in _counters) c.Recorder.Dispose();
        }

        /// <summary>Starts measuring again, for the next match.</summary>
        public void Begin()
        {
            foreach (var c in _counters) c.Clear();
            _frames.Clear();
            _worstParticles = _worstLights = 0;
        }

        public void Sample()
        {
            foreach (var c in _counters) c.Sample();
            _frames.Add(Time.unscaledDeltaTime);
            if (_tick++ % 10 != 0) return; // looking through the scene is slow, and would show in the frame times
            int live = 0;
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) live += ps.particleCount;
            _worstParticles = Mathf.Max(_worstParticles, live);
            _worstLights = Mathf.Max(_worstLights, FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.enabled));
        }

        static long Triangles(Mesh m, int level)
        {
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i, level) / 3;
            return n;
        }

        /// <summary>What is on screen right now: mesh groups by name with their draws (one per submesh) and triangles (close up; levels: at each distance), the heaviest first.</summary>
        public static string Breakdown()
        {
            var groups = new Dictionary<string, (int renderers, int draws, long tris, int shadows)>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.isVisible) continue;
                var f = r.GetComponent<MeshFilter>();
                long tris = 0;
                if (f != null && f.sharedMesh != null)
                    for (int i = 0; i < f.sharedMesh.subMeshCount; i++) tris += f.sharedMesh.GetIndexCount(i, 0) / 3;
                var t = r.transform;
                string name = t.name;
                for (int up = 0; up < 2 && t.parent != null; up++) { t = t.parent; name = t.name + "/" + name; }
                if (f != null && f.sharedMesh != null && f.sharedMesh.lodCount > 1)
                    name += " (levels " + string.Join(" ", Enumerable.Range(0, f.sharedMesh.lodCount).Select(l => Triangles(f.sharedMesh, l))) + ")";
                groups.TryGetValue(name, out var g);
                int n = r.sharedMaterials.Length;
                bool casts = r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
                groups[name] = (g.renderers + 1, g.draws + n, g.tris + tris, g.shadows + (casts ? n : 0));
            }
            var total = groups.Values.Aggregate((r: 0, d: 0, t: 0L, s: 0), (a, g) => (a.r + g.renderers, a.d + g.draws, a.t + g.tris, a.s + g.shadows));
            return $"{total.r} renderers, {total.d} draws, {total.s} shadow draws, {total.t} tris\n" +
                   string.Join("\n", groups.OrderByDescending(g => g.Value.draws).Take(60).Select(g => $"  {g.Key}: {g.Value.renderers}r {g.Value.draws}d {g.Value.shadows}s {g.Value.tris}t"));
        }

        /// <summary>
        /// Autoplay's -perfparts: what each part of the picture costs, by hiding it for a few frames and counting the draws
        /// without it: every canvas, the particles, the arena, the robots, then the other meshes.
        /// </summary>
        public System.Collections.IEnumerator Parts(System.Action<string> done)
        {
            var draws = _counters.First(c => c.Name == "Draw Calls Count").Recorder;
            var passes = _counters.First(c => c.Name == "SetPass Calls Count").Recorder;
            var lines = new List<string>();
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas).ToList();
            var renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None).ToList();
            bool Under<T>(Renderer r) where T : Component => r.GetComponentInParent<T>() != null;
            var groups = new List<(string name, List<Behaviour> canvas, List<Renderer> meshes)>();
            foreach (var c in canvases) groups.Add(("UI " + c.name, new List<Behaviour> { c }, null));
            groups.Add(("particles", null, renderers.Where(r => r is ParticleSystemRenderer).ToList()));
            groups.Add(("arena", null, renderers.Where(r => !(r is ParticleSystemRenderer) && Under<ArenaView>(r)).ToList()));
            groups.Add(("robots", null, renderers.Where(r => !(r is ParticleSystemRenderer) && Under<RobotView>(r)).ToList()));
            groups.Add(("other meshes", null, renderers.Where(r => !(r is ParticleSystemRenderer) && !Under<ArenaView>(r) && !Under<RobotView>(r)).ToList()));
            foreach (var (name, canvas, meshes) in groups)
            {
                long[] sum = new long[4];
                for (int pass = 0; pass < 2; pass++)
                {
                    bool hide = pass == 1;
                    if (hide) { canvas?.ForEach(c => c.gameObject.layer = 31); meshes?.ForEach(r => { if (r != null) r.forceRenderingOff = true; }); }
                    var groupsOff = new List<CanvasGroup>();
                    if (hide && canvas != null) foreach (var c in canvas) { var g = c.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0f; groupsOff.Add(g); }
                    yield return null; yield return null; yield return null;
                    for (int i = 0; i < 4; i++) { sum[pass * 2] += draws.LastValue; sum[pass * 2 + 1] += passes.LastValue; yield return null; }
                    if (hide) { canvas?.ForEach(c => c.gameObject.layer = 5); meshes?.ForEach(r => { if (r != null) r.forceRenderingOff = false; }); }
                    foreach (var g in groupsOff) Destroy(g);
                }
                float d = (sum[0] - sum[2]) / 4f, p = (sum[1] - sum[3]) / 4f;
                if (Mathf.Abs(d) >= 1f) lines.Add($"  {name}: {d:0} draws, {p:0} setpass (of {sum[0] / 4f:0}, {sum[1] / 4f:0})");
            }
            done("What each part costs\n" + string.Join("\n", lines));
        }

        public string Report()
        {
            if (_frames.Count == 0) return "no frames";
            var sorted = _frames.OrderByDescending(f => f).ToList();
            float worst = sorted.Take(Mathf.Max(1, sorted.Count / 100)).Average();
            string Of(string name, float scale, string format)
            {
                var c = _counters.First(x => x.Name == name);
                return $"{(c.Mean / scale).ToString(format)}/{(c.Worst / scale).ToString(format)}";
            }
            return $"frames={_frames.Count} ms={1000f * _frames.Average():0.00} worst1%={1000f * worst:0.00} " +
                   $"draws={Of("Draw Calls Count", 1f, "0")} setpass={Of("SetPass Calls Count", 1f, "0")} tris={Of("Triangles Count", 1000f, "0.0")}k " +
                   $"shadowcasters={Of("Shadow Casters Count", 1f, "0")} particles={_worstParticles} lights={_worstLights} " +
                   $"memory={Of("Total Used Memory", Megabyte, "0")}MB gfx={Of("Gfx Used Memory", Megabyte, "0")}MB " +
                   $"textures={Of("Texture Memory", Megabyte, "0")}MB garbage={Of("GC Allocated In Frame", 1024f, "0.0")}KB (mean/worst)";
        }
    }
}
