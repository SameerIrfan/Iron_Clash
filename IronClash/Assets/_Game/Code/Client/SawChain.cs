using System.Collections.Generic;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// A chainsaw's running chain. The model brings the chain as a part of its own (CHAIN0_48: 48 links) with four marks for the
    /// ring it lies on (ArtSource/blender/saw_chain.py); the robot shader carries every link round it (_CHAIN), so here there is
    /// one number to move: how far the chain has run.
    /// </summary>
    public sealed class SawChain
    {
        const string Prefix = "CHAIN";
        /// <summary>Metres a second: ticking over, and cutting.</summary>
        const float Idle = 0.6f, Cutting = 1.6f;
        /// <summary>The most a frame may move it, in links: past half a link the eye sees it stand still or run backwards.</summary>
        const float MostAFrame = 0.4f;

        static readonly int MidId = Shader.PropertyToID("_ChainMid"), AlongId = Shader.PropertyToID("_ChainAlong"),
            OutId = Shader.PropertyToID("_ChainOut"), AcrossId = Shader.PropertyToID("_ChainAcross");

        readonly Renderer _renderer;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly Vector3 _mid;
        readonly float _link, _round;
        float _speed, _run;

        public float Speed => _speed;

        /// <summary>How many links a part's name gives it; 0 when it is no chain.</summary>
        public static int Links(string part)
        {
            int at = part.IndexOf('_');
            return part.StartsWith(Prefix) && at > 0 && int.TryParse(part.Substring(at + 1), out int n) ? n : 0;
        }

        /// <summary>The chains of a model (IronCrusher's saw has two bars).</summary>
        public static List<SawChain> Find(Transform model)
        {
            var found = new List<SawChain>();
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                int links = Links(r.name);
                if (links == 0) continue;
                string name = r.name.Substring(0, r.name.IndexOf('_') + 1);
                Transform Mark(string end) => r.transform.parent.Find(name + end);
                if (Mark("A") == null || Mark("B") == null || Mark("V") == null || Mark("H") == null)
                {
                    Debug.LogError($"[IronClash] {model.name}: {r.name} does not say where its ring lies");
                    continue;
                }
                Vector3 At(string end) => r.transform.InverseTransformPoint(Mark(end).position);
                found.Add(new SawChain(r, links, At("A"), At("B"), At("V"), At("H")));
            }
            return found;
        }

        SawChain(Renderer renderer, int links, Vector3 a, Vector3 b, Vector3 pin, Vector3 side)
        {
            _renderer = renderer;
            _mid = (a + b) * 0.5f;
            var along = b - a;
            var to = pin - a;
            float straight = new Vector2(along.x, along.z).magnitude; // a bar that slopes is a level one pushed up as it goes
            _round = 2f * straight + 2f * Mathf.PI * to.magnitude;
            _link = _round / links;
            renderer.GetPropertyBlock(_block);
            _block.SetVector(AlongId, With(along / straight, straight));
            _block.SetVector(OutId, With(to, _link));
            _block.SetVector(AcrossId, side - a);
            Show();
        }

        static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

        /// <summary>Runs the chain for a frame. It takes a moment to come up to speed and to run down.</summary>
        public void Run(bool on, bool cutting)
        {
            if (_renderer == null) return;
            float dt = Time.deltaTime;
            _speed = Mathf.MoveTowards(_speed, !on ? 0f : cutting ? Cutting : Idle, dt * (cutting ? 10f : 3f));
            if (_speed <= 0f || dt <= 0f) return;
            _run = Mathf.Repeat(_run + Mathf.Min(_speed * dt, _link * MostAFrame), _round);
            _renderer.GetPropertyBlock(_block); // the robot's wear and hit flash are in it as well
            Show();
        }

        void Show()
        {
            _block.SetVector(MidId, With(_mid, _run));
            _renderer.SetPropertyBlock(_block);
        }
    }
}
