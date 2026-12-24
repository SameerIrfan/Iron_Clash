using IronClash.Core.Combat;
using IronClash.Core.Data;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// The ghost raced on a dodge course (README 7j): the player's own robot as a see-through shape, driving its best run (blue)
    /// or, until it has one, the gold pace (gold). It touches nothing. It is placed by the clock used, hits counted, so being
    /// level with it means being level on the score. It fades out close to the player's robot, which must always be easy to see.
    /// </summary>
    public sealed class GhostView : MonoBehaviour
    {
        static readonly Color Best = new Color(0.35f, 0.82f, 1f), Pace = new Color(1f, 0.76f, 0.18f);
        /// <summary>After a hit the ghost has three seconds in hand: it catches up on them this many times faster than it drives.</summary>
        const float Surge = 8f;

        PracticeSession _session;
        CourseGhost _bound;
        Transform _robot;
        Material _mat;
        float _clock;

        public static GhostView Create(Transform parent, PracticeSession session)
        {
            var v = new GameObject("GhostView").AddComponent<GhostView>();
            v.transform.SetParent(parent, false);
            v._session = session;
            return v;
        }

        void LateUpdate()
        {
            var ghost = _session.Course != null && _session.State != null ? _session.Setup.Ghost : null;
            if (ghost != _bound)
            {
                Clear();
                if (ghost != null) Build(ghost);
            }
            if (_bound == null) return;
            var s = _session.State;
            float now = s.Phase == MatchPhase.Countdown ? 0f : _session.Course.Clock(s);
            _clock = Mathf.MoveTowards(_clock, now, Time.deltaTime * Surge);
            _bound.At(_clock, out var pos, out float heading);
            _robot.SetPositionAndRotation(Greybox.World(pos), Quaternion.Euler(0f, heading * Mathf.Rad2Deg, 0f));
            var me = _session.View(0);
            float near = me == null ? 9f : Vector3.Distance(me.position, _robot.position);
            float fade = Mathf.InverseLerp(0.7f, 2.4f, near);
            _robot.gameObject.SetActive(fade > 0.01f && !s.IsOver);
            _mat.SetFloat("_Fade", fade);
        }

        void Build(CourseGhost ghost)
        {
            _bound = ghost;
            _clock = 0f;
            var setup = _session.Setup;
            var loadout = MatchSetup.Loadout(setup.PlayerRobot, setup.PlayerAddOns);
            var sim = Simulation.CreateMatch(Arenas.ScrapYard, loadout, loadout, 1).Robots[0];
            var view = RobotView.Create(sim, PracticeSession.PlayerPaint, _session.Effects, transform);
            _robot = view.transform;
            _robot.name = "Ghost";
            _mat = new Material(Resources.Load<Shader>("Shaders/Ghost"));
            _mat.SetColor("_Color", setup.GhostIsBest ? Best : Pace);
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer)) { r.enabled = false; continue; }
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = _mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            _robot.gameObject.SetActive(false); // until it is placed
        }

        void Clear()
        {
            if (_robot != null) Destroy(_robot.gameObject);
            if (_mat != null) Destroy(_mat);
            _robot = null;
            _mat = null;
            _bound = null;
        }
    }
}
