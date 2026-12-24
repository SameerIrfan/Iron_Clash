using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// Entry point. The main scene holds only this component; everything else is built from code so the
    /// prototype stays easy to change and diff. Replaced by proper scenes and prefabs as art arrives.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        /// <summary>The robot shader's shared textures, kept loaded (see Awake).</summary>
        static Texture _wearMap, _swatches, _swatchNormal, _robotView;

        /// <summary>
        /// The robots look as in the owner's Blender files: the robot shader fills their light up to his studio's and shows the
        /// result through his view transform, from a table (ArtSource/blender/bake_robot_view.py). Without it their sides got a
        /// fifth of the light they have there, and the colours came out dark and dull (23 Dec 2026).
        /// </summary>
        static void StudioLook()
        {
            const int steps = 32;
            var table = Resources.Load<TextAsset>("Textures/RobotView");
            if (table == null || table.bytes.Length != steps * steps * steps * 3 || !SystemInfo.supports3DTextures) return;
            if (_robotView == null)
            {
                var bytes = table.bytes;
                var px = new Color32[steps * steps * steps];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(bytes[i * 3], bytes[i * 3 + 1], bytes[i * 3 + 2], 255);
                var view = new Texture3D(steps, steps, steps, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                {
                    name = "Robot view", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
                };
                view.SetPixels32(px);
                view.Apply(false, true);
                _robotView = view;
            }
            Shader.SetGlobalTexture("_IC_RobotView", _robotView);
            Shader.SetGlobalFloat("_IC_StudioOn", 1f);
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= TurnStudio;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += TurnStudio;
        }

        /// <summary>
        /// The studio stands round every camera as it does round the owner's. His looks down on the robots from 31 degrees; a
        /// lower one (the garage, the home screen, victory poses) sees mostly their sides, which get little light in his studio,
        /// so it brings a soft light of its own, the more the lower it is.
        /// </summary>
        static void TurnStudio(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
        {
            const float ownerPitch = 31f, fill = 0.9f;
            var ahead = cam.transform.forward;
            float pitch = Mathf.Asin(Mathf.Clamp(-ahead.y, -1f, 1f)) * Mathf.Rad2Deg;
            var flat = new Vector2(ahead.x, ahead.z);
            if (flat.sqrMagnitude < 1e-4f) { var up = cam.transform.up; flat = new Vector2(up.x, up.z); } // straight down
            flat.Normalize();
            Shader.SetGlobalVector("_IC_StudioCam", new Vector4(flat.x, flat.y, fill * Mathf.Clamp01((ownerPitch - pitch) / 25f), 0f));
        }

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

            // Wear masks for the robot shader (ArtSource/tools/make_wear_textures.py) and the robots' surfaces (ArtImporter.Swatches).
            // Held here as well: a shader's global texture is not a reference, so freeing memory after a fight
            // (Resources.UnloadUnusedAssets) threw them away and every later fight drew the robots untextured, with white
            // tyres, plain steel and no wear (21 Dec 2026)
            _wearMap = Resources.Load<Texture2D>("Textures/T_Wear");
            _swatches = Resources.Load<Texture2DArray>("Textures/T_Swatches");
            _swatchNormal = Resources.Load<Texture2D>("Textures/T_SwatchNormal");
            Shader.SetGlobalTexture("_IC_WearMap", _wearMap);
            Shader.SetGlobalTexture("_IC_Swatches", _swatches);
            Shader.SetGlobalTexture("_IC_SwatchNormal", _swatchNormal);
            StudioLook();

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
