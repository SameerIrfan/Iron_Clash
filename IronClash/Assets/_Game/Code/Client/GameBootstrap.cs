using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Entry point. The main scene holds only this component; everything else is built from code so the
    /// prototype stays easy to change and diff. Replaced by proper scenes and prefabs as art arrives.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>
        /// A small made-up surrounding for metal to reflect: a dark floor, dim walls, a brighter roof with a strip of work
        /// lights. Mipmapped, so rough metal sees it blurred and polished metal sharp.
        /// </summary>
        static Cubemap Workshop()
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "Workshop reflections" };
            var floor = new Color(0.025f, 0.024f, 0.023f);
            var wall = new Color(0.07f, 0.075f, 0.085f);
            var roof = new Color(0.16f, 0.17f, 0.19f);
            var px = new Color[size * size];
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
            {
                if (face == CubemapFace.Unknown) continue;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        Vector3 d = face switch
                        {
                            CubemapFace.PositiveX => new Vector3(1f, -v, -u),
                            CubemapFace.NegativeX => new Vector3(-1f, -v, u),
                            CubemapFace.PositiveY => new Vector3(u, 1f, v),
                            CubemapFace.NegativeY => new Vector3(u, -1f, -v),
                            CubemapFace.PositiveZ => new Vector3(u, -v, 1f),
                            _ => new Vector3(-u, -v, -1f),
                        };
                        d.Normalize();
                        var c = d.y < 0f ? Color.Lerp(wall, floor, Mathf.Clamp01(-d.y * 3f)) : Color.Lerp(wall, roof, Mathf.Clamp01(d.y * 1.6f));
                        // Two rows of work lights across the roof: the highlights that show a surface is metal
                        if (d.y > 0.55f && Mathf.Abs(Mathf.Abs(d.x) - 0.35f) < 0.12f) c += new Color(0.9f, 0.86f, 0.8f) * Mathf.Clamp01((d.y - 0.55f) * 4f);
                        px[y * size + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true, true);
            return cube;
        }

        void Awake()
        {
            Flow.DevMode.StartLog();  // keeps the last errors for the developer tools
            DeviceCheck.Watch();       // gives memory back when Android runs short
            Application.targetFrameRate = 60;
            GameSettings.Apply(); // graphics level (detected on first launch), frame rate
            if (!Debug.isDebugBuild && !AutoPlay.Requested) Debug.unityLogger.filterLogType = LogType.Warning; // the store build logs only what went wrong

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.35f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.14f, 0.13f);
            // What metal reflects outside the arenas (the garage, the menus' robot): a dim workshop, not Unity's default bright
            // sky, which washed every robot out with a white sheen (each arena then reflects itself, ArenaView.CaptureReflections)
            if (ArenaView.ReflectMode != ArenaView.Reflections.Sky)
            {
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = Workshop();
            }

            // Wear masks for the robot shader (ArtSource/tools/make_wear_textures.py)
            Shader.SetGlobalTexture("_IC_WearMap", Resources.Load<Texture2D>("Textures/T_Wear"));
            // The robots' surfaces (ArtImporter.Swatches)
            Shader.SetGlobalTexture("_IC_Swatches", Resources.Load<Texture2DArray>("Textures/T_Swatches"));
            Shader.SetGlobalTexture("_IC_SwatchNormal", Resources.Load<Texture2D>("Textures/T_SwatchNormal"));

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
            else if (Flow.DevMode.Unlimited) Flow.DevMode.SwitchProfile(); // the developer profile (hidden tools, Settings > About)
            Flow.Stats.BeginSession();
            var flow = gameObject.AddComponent<Flow.GameFlow>();
            flow.Init(session, hud, cam, fx);

            if (AutoPlay.Requested) gameObject.AddComponent<AutoPlay>().Init(flow);
        }
    }
}
