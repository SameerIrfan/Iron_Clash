using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Entry point. The main scene holds only this component; everything else is built from code so the
    /// prototype stays easy to change and diff. Replaced by proper scenes and prefabs as art arrives.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 60;
            GameSettings.Apply(); // graphics level (detected on first launch), frame rate
            if (!Debug.isDebugBuild && !AutoPlay.Requested) Debug.unityLogger.filterLogType = LogType.Warning; // the store build logs only what went wrong

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.35f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.13f);

            // Wear masks for the robot shader (ArtSource/tools/make_wear_textures.py)
            Shader.SetGlobalTexture("_IC_WearMap", Resources.Load<Texture2D>("Textures/T_Wear"));

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.color = new Color(1f, 0.95f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            // Taps and clicks reach the menus' buttons only through an EventSystem. There was none: every automated run pressed
            // buttons from code, so the first real tap on a menu (Name your robot team, phone, 6 Dec 2026) did nothing
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var events = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
                events.transform.SetParent(transform, false);
                events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }

            var cam = CameraRig.Create();
            GameAudio.Create(transform);
            var fx = Fx.Create(transform);
            var session = gameObject.AddComponent<PracticeSession>();
            session.Init(fx, cam);
            var hud = gameObject.AddComponent<Hud>();
            hud.Init(session, cam);
            if (!AutoPlay.Requested || AutoPlay.TuningPath != null) Flow.TuningFile.Load(AutoPlay.TuningPath); // before anything shows a number
            if (AutoPlay.Requested) Flow.LocalPlayer.PrototypeGrantAll = !AutoPlay.NewPlayer; // in release builds too
            if (AutoPlay.Requested) Flow.LocalPlayer.UseFile(AutoPlay.ProfileFile, fresh: !AutoPlay.KeepProfile); // never touch the real profile
            if (AutoPlay.Requested) Flow.Stats.UseFile(AutoPlay.EventsFile, fresh: !AutoPlay.KeepProfile);
            Flow.Stats.BeginSession();
            var flow = gameObject.AddComponent<Flow.GameFlow>();
            flow.Init(session, hud, cam, fx);

            if (AutoPlay.Requested) gameObject.AddComponent<AutoPlay>().Init(flow);
        }
    }
}
