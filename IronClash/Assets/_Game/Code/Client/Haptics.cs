using UnityEngine;

namespace IronClash.Client
{
    /// <summary>Short taps of the phone's motor, stronger for harder hits. Off with the setting; nothing on a PC.</summary>
    public static class Haptics
    {
        const float Spacing = 0.07f; // closer together they blur into one buzz
        static float _last = -1f;
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject _motor;
        static AndroidJavaClass _effects;
        static bool _ready, _plain;
#endif

        /// <summary>Strength 0 to 1: a tick to a thump.</summary>
        public static void Pulse(float strength)
        {
            if (!GameSettings.Haptics || Time.unscaledTime - _last < Spacing) return;
            _last = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            strength = Mathf.Clamp01(strength);
            if (!_plain)
                try
                {
                    if (!_ready)
                    {
                        _ready = true;
                        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                            _motor = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                        _effects = new AndroidJavaClass("android.os.VibrationEffect");
                    }
                    long milliseconds = (long)Mathf.Lerp(12f, 55f, strength);
                    int amplitude = Mathf.RoundToInt(Mathf.Lerp(70f, 255f, strength));
                    using (var effect = _effects.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude))
                        _motor.Call("vibrate", effect);
                    return;
                }
                catch (System.Exception e)
                {
                    _plain = true;
                    Debug.LogWarning("[Haptics] " + e.Message);
                }
            if (strength > 0.6f) Handheld.Vibrate(); // the long system buzz: only for the big moments
#elif UNITY_IOS && !UNITY_EDITOR
            if (strength > 0.6f) Handheld.Vibrate();
#endif
        }
    }
}
