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
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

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

            var cam = CameraRig.Create();
            GameAudio.Create(transform);
            var fx = Fx.Create(transform);
            var session = gameObject.AddComponent<PracticeSession>();
            session.Init(fx, cam);
            var hud = gameObject.AddComponent<Hud>();
            hud.Init(session, cam);
            if (AutoPlay.Requested) Flow.LocalPlayer.UseFile("player-autoplay.json", fresh: true); // never touch the real profile
            var flow = gameObject.AddComponent<Flow.GameFlow>();
            flow.Init(session, hud, cam, fx);

            if (AutoPlay.Requested) gameObject.AddComponent<AutoPlay>().Init(flow);
        }
    }
}
