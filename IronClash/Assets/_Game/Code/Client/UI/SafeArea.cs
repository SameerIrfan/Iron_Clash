using UnityEngine;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Fits its RectTransform to the device's safe area (notches, punch-holes, rounded corners, gesture bars) and keeps
    /// following it when the orientation or window changes. Backgrounds go outside it; buttons and text go inside.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        Rect _applied;
        Vector2Int _screen;

        void OnEnable() => Apply();
        void Update()
        {
            if (UnityEngine.Screen.safeArea != _applied || _screen.x != UnityEngine.Screen.width || _screen.y != UnityEngine.Screen.height) Apply();
        }

        void Apply()
        {
            var safe = UnityEngine.Screen.safeArea;
            _applied = safe;
            _screen = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            if (_screen.x <= 0 || _screen.y <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(safe.xMin / _screen.x, safe.yMin / _screen.y);
            rt.anchorMax = new Vector2(safe.xMax / _screen.x, safe.yMax / _screen.y);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
