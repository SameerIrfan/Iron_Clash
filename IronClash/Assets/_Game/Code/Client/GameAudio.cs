using System.Collections.Generic;
using UnityEngine;

namespace IronClash.Client
{
    /// <summary>
    /// All game sound (Phase 7 audio integration). Three groups, each following its setting: music, effects and
    /// interface. Music crossfades between menu and battle tracks and ducks under big moments (Final Blow, finishers).
    /// Effects pan left or right with where they happen on screen. Continuous sounds (saws, flames, engines) are loops
    /// that stay on while something keeps asking for them each frame, and fade out on their own when it stops.
    /// The sounds are recordings from free libraries, cut and blended by ArtSource/audio/build_audio.py into Resources/Audio.
    /// </summary>
    public sealed class GameAudio : MonoBehaviour
    {
        static GameAudio _i;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip[]> _variants = new Dictionary<string, AudioClip[]>();
        AudioSource[] _pool;
        int _next;
        AudioSource _musicA, _musicB;
        string _music;
        float _duckLevel = 1f, _duckNow = 1f, _duckTimer, _musicFade = 1f;

        sealed class LoopVoice
        {
            public AudioSource Source;
            public float Alive;
            public float TargetVolume;
        }
        readonly Dictionary<string, LoopVoice> _loops = new Dictionary<string, LoopVoice>();

        public static void Create(Transform parent)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            _i = go.AddComponent<GameAudio>();
            _i._pool = new AudioSource[16];
            for (int k = 0; k < _i._pool.Length; k++) _i._pool[k] = _i.NewSource(false);
            _i._musicA = _i.NewSource(true);
            _i._musicB = _i.NewSource(true);
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f; // 2D; position comes through panning
            return s;
        }

        AudioClip Clip(string name)
        {
            if (!_clips.TryGetValue(name, out var c))
            {
                c = Resources.Load<AudioClip>("Audio/" + name);
                if (c == null) Debug.LogWarning($"[Audio] Missing sound '{name}'");
                _clips[name] = c;
            }
            return c;
        }

        /// <summary>One of a sound's recorded takes (name, name_2, name_3...), at random, so repeated hits differ.</summary>
        AudioClip Variant(string name)
        {
            if (!_variants.TryGetValue(name, out var takes))
            {
                var list = new List<AudioClip>();
                var first = Clip(name);
                if (first != null) list.Add(first);
                for (int k = 2; k <= 6; k++)
                {
                    var c = Resources.Load<AudioClip>($"Audio/{name}_{k}");
                    if (c == null) break;
                    list.Add(c);
                }
                takes = _variants[name] = list.ToArray();
            }
            return takes.Length == 0 ? null : takes[Random.Range(0, takes.Length)];
        }

        /// <summary>Slow motion: effects and loops play lower and slower by this factor (1 = normal; the interface is never slowed).</summary>
        public static float SlowMo = 1f;

        /// <summary>A one-shot effect. <paramref name="pan"/> is -1 (left) to 1 (right); ui sounds use the interface volume.</summary>
        public static void Play(string name, float volume = 1f, float pitch = 1f, float pan = 0f, bool ui = false)
        {
            if (_i == null) return;
            var clip = _i.Variant(name);
            if (clip == null) return;
            var s = _i._pool[_i._next];
            _i._next = (_i._next + 1) % _i._pool.Length;
            s.clip = clip;
            s.volume = volume * GameSettings.EffectsVolume * (ui ? 0.6f : 1f);
            s.pitch = pitch * (ui ? 1f : SlowMo) * Random.Range(0.97f, 1.03f); // a little variation so repeats don't sound copied
            s.panStereo = Mathf.Clamp(pan, -1f, 1f) * 0.7f;
            s.Play();
        }

        /// <summary>
        /// A robot's horn (flair, README 7m): Resources/Audio/horn_id, made by ArtSource/audio/make_horns.py. "none" and an
        /// unknown or missing horn stay silent.
        /// </summary>
        public static void Horn(string id, float volume = 0.75f, float pan = 0f)
        {
            if (string.IsNullOrEmpty(id) || id == IronClash.Core.Progression.Flair.None || IronClash.Core.Progression.Flair.Horn(id) == null) return;
            Play("horn_" + id, volume, 1f, pan);
            if (_logHorns) Debug.Log($"[Horn] {id} at {volume:0.00}");
        }

        /// <summary>Autoplay notes each horn in its log, to check they sound where they should.</summary>
        static readonly bool _logHorns = AutoPlay.Requested;

        /// <summary>Screen pan for a point in the world (left of screen = left speaker).</summary>
        public static float PanOf(Vector3 world, Camera cam)
        {
            if (cam == null) return 0f;
            var v = cam.WorldToViewportPoint(world);
            return v.z < 0f ? 0f : v.x * 2f - 1f;
        }

        /// <summary>Keeps a looping sound running this frame (call every frame while it should play).</summary>
        public static void Loop(string key, string clip, float volume, float pitch = 1f, float pan = 0f)
        {
            if (_i == null) return;
            if (!_i._loops.TryGetValue(key, out var v))
            {
                var c = _i.Clip(clip);
                if (c == null) return;
                v = new LoopVoice { Source = _i.NewSource(true) };
                v.Source.clip = c;
                v.Source.time = Random.Range(0f, c.length); // start somewhere in the loop so two never phase
                v.Source.volume = 0f;
                v.Source.Play();
                _i._loops[key] = v;
            }
            v.Alive = 0.12f;
            v.TargetVolume = volume;
            v.Source.pitch = pitch * SlowMo;
            v.Source.panStereo = Mathf.Clamp(pan, -1f, 1f) * 0.7f;
        }

        /// <summary>Crossfades to a music track (or silence with null).</summary>
        public static void Music(string name)
        {
            if (_i == null || _i._music == name) return;
            _i._music = name;
            (_i._musicA, _i._musicB) = (_i._musicB, _i._musicA);
            _i._musicA.clip = name != null ? _i.Variant(name) : null; // one of the takes (music_battle, music_battle_2...) at random
            if (_i._musicA.clip != null) _i._musicA.Play();
            _i._musicFade = 0f;
        }

        /// <summary>Lowers the music for a while so a big moment cuts through.</summary>
        public static void Duck(float seconds, float level = 0.3f)
        {
            if (_i == null) return;
            _i._duckLevel = _i._duckTimer > 0f ? Mathf.Min(_i._duckLevel, level) : level;
            _i._duckTimer = Mathf.Max(_i._duckTimer, seconds);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // Music: crossfade over a second, duck, follow the setting
            _musicFade = Mathf.MoveTowards(_musicFade, 1f, dt);
            _duckTimer -= dt;
            float duckTarget = _duckTimer > 0f ? _duckLevel : 1f;
            _duckNow = Mathf.MoveTowards(_duckNow, duckTarget, dt * (duckTarget < _duckNow ? 4f : 1.2f)); // drop fast, recover slowly
            float music = GameSettings.MusicVolume * 0.4f * _duckNow; // music sits under the effects and the crowd
            _musicA.volume = music * _musicFade;
            _musicB.volume = music * (1f - _musicFade);
            if (_musicFade >= 1f && _musicB.isPlaying) _musicB.Stop();

            // Loops: fade in while kept alive, fade out and stop when no longer asked for
            List<string> dead = null;
            foreach (var kv in _loops)
            {
                var v = kv.Value;
                v.Alive -= dt;
                float target = v.Alive > 0f ? v.TargetVolume * GameSettings.EffectsVolume : 0f;
                v.Source.volume = Mathf.MoveTowards(v.Source.volume, target, dt * 4f);
                if (v.Alive <= -0.5f && v.Source.volume <= 0.001f) (dead ??= new List<string>()).Add(kv.Key);
            }
            if (dead != null)
                foreach (var k in dead) { Destroy(_loops[k].Source); _loops.Remove(k); }
        }
    }
}
