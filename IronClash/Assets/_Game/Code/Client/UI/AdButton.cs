using System;
using IronClash.Client.Flow;
using IronClash.Core.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI
{
    /// <summary>
    /// A button that shows an ad for a prize. It always says what it pays, and turns itself off with the reason while no ad is
    /// loaded or the day's are used up. Not made at all in a build without ads.
    /// </summary>
    public sealed class AdButton : MonoBehaviour
    {
        AdPrize _prize;
        Func<string> _offer, _blocked;
        Button _button;
        Text _label;
        float _next;

        /// <param name="offer">What the button says when an ad can be watched.</param>
        /// <param name="blocked">Why not now, for the screen's own reasons, or null.</param>
        public static Button Make(RectTransform parent, AdPrize prize, Func<string> offer, Action watch, Vector2 anchor, Vector2 pos, Vector2 size, Func<string> blocked = null)
        {
            if (!Ads.Available) return null;
            var b = UiKit.MakeButton("Ad", parent, null, watch, anchor, pos, size, "Icon_play");
            var ad = b.gameObject.AddComponent<AdButton>();
            ad._prize = prize;
            ad._offer = offer;
            ad._blocked = blocked;
            ad._button = b;
            ad._label = b.GetComponentInChildren<Text>();
            ad._label.resizeTextForBestFit = true;
            ad._label.resizeTextMaxSize = ad._label.fontSize;
            ad._label.resizeTextMinSize = 16;
            ad._label.verticalOverflow = VerticalWrapMode.Truncate;
            var box = ad._label.rectTransform;
            box.sizeDelta = new Vector2(box.sizeDelta.x, ad._label.fontSize * 1.3f); // one line: longer words get smaller, never a second row
            ad.Refresh();
            return b;
        }

        public void Refresh()
        {
            string why = _blocked?.Invoke() ?? (LocalPlayer.AdsLeft(_prize) <= 0 ? L.T("ads.tomorrow") : Ads.Busy || Ads.Ready(_prize) ? null : L.T("ads.none"));
            string text = why ?? _offer();
            if (_label.text != text) _label.text = text;
            if (_button.interactable != (why == null)) UiKit.SetEnabled(_button, why == null);
            _next = Time.unscaledTime + 0.5f;
        }

        void Update() { if (Time.unscaledTime >= _next) Refresh(); }
    }
}
