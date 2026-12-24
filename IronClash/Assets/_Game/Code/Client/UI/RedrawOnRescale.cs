using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// Draws a canvas's labels again when it is shown at another scale than it last drew them at (the window resized, a phone
    /// turned, the game starting at another size than last time). Unity letters a label only when its text or settings
    /// change, and a canvas switched off (the battle HUD in the menus) letters nothing, so a label whose text stays the same
    /// ("ROUND 1" every fight) would otherwise keep lettering made for the old size, stretched to the new one. A label given
    /// its text while the canvas is off is lettered as if the scale were 1, so they are all drawn again when it comes back on.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public sealed class RedrawOnRescale : MonoBehaviour
    {
        Canvas _canvas;
        float _scale = -1f;

        void Awake() => _canvas = GetComponent<Canvas>();

        void LateUpdate()
        {
            if (!_canvas.enabled) { _scale = -1f; return; }
            float scale = _canvas.scaleFactor;
            if (Mathf.Approximately(scale, _scale)) return;
            _scale = scale;
            foreach (var t in GetComponentsInChildren<Text>(true)) t.SetAllDirty();
        }
    }
}
