using System;
using IronClash.Client.UI;
using IronClash.Core.Services;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The stand-in for an ad in test builds: a card that says what it is, counts down and closes. Autoplay's -ads makes it
    /// misbehave as real kits do: none (nothing loaded), fail, stuck (never comes up), silent (closes without a word), late
    /// (the prize is reported after closing).
    /// </summary>
    public sealed class TestAds : MonoBehaviour, IAdKit
    {
        const float PrizeSeconds = 5f, BreakSeconds = 3f;

        string _like;
        GameObject _card;
        Text _count;
        Button _close;
        float _left;
        bool _prize, _earned;
        Action<AdEvent> _report;

        public static TestAds Create(Transform parent, string like)
        {
            var ads = new GameObject("TestAds").AddComponent<TestAds>();
            ads.transform.SetParent(parent, false);
            ads._like = like ?? "good";
            return ads;
        }

        public bool Ready(bool prize) => _like != "none";

        public void Show(bool prize, string place, Action<AdEvent> report)
        {
            Debug.Log($"[TestAds] {place} ({_like})");
            if (_like == "fail") { report(AdEvent.Failed); return; }
            if (_like == "stuck") return;
            _prize = prize;
            _earned = false;
            _report = report;
            _left = prize ? PrizeSeconds : BreakSeconds;

            var safe = UiKit.MakeScreen("TestAd", 950, transform);
            _card = safe.parent.gameObject;
            var back = UiKit.Img("Back", (RectTransform)safe.parent, "Bg_shop", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(back.rectTransform);
            back.color = new Color(0.45f, 0.45f, 0.5f);
            back.transform.SetAsFirstSibling();
            var p = UiKit.Panel("Panel", safe, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 460f)).rectTransform;
            var title = UiKit.Label("Title", p, "ads.test.title", 60, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1000f, 90f));
            title.fontStyle = FontStyle.Bold;
            title.color = UiKit.Hazard;
            UiKit.Label("Body", p, "ads.test.body", 30, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(960f, 110f));
            _count = UiKit.Label("Count", p, null, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(960f, 60f));
            _count.color = UiKit.Muted;
            _close = UiKit.IconButton("CloseAd", safe, "Icon_close", Close, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(100f, 100f));
            if (!prize) UiKit.SetEnabled(_close, false); // as a real one: the after-match ad can be closed after a few seconds
            report(AdEvent.Shown);
            Count();
        }

        void Count() => _count.text = _left <= 0f ? L.T(_prize ? "ads.test.earned" : "ads.test.close") : L.T(_prize ? "ads.test.prize_in" : "ads.test.close_in", Mathf.CeilToInt(_left));

        void Update()
        {
            if (_card == null || _left <= 0f) return;
            _left -= Time.unscaledDeltaTime;
            Count();
            if (_left > 0f) return;
            UiKit.SetEnabled(_close, true);
            if (!_prize) return;
            _earned = true;
            if (_like != "late") _report(AdEvent.Earned);
        }

        void Close()
        {
            Destroy(_card);
            _card = null;
            if (_like == "silent") return;
            _report(AdEvent.Closed);
            if (_like == "late" && _earned) Invoke(nameof(Late), 4f);
        }

        void Late() => _report(AdEvent.Earned);
    }
}
