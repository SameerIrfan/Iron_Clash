using System;
using System.Collections;
using IronClash.Client.UI;
using IronClash.Core.Economy;
using IronClash.Core.Services;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Ads in the game (the rules: Core's AdRules; showing one safely: AdDesk; README, Appendix A 12). The player asks for one
    /// and gets the prize written on the button, or a rare one comes between leaving a match's results and the menus. Never in
    /// a fight, before one, or before the results. Without an ad network's kit in the build there are no ads and no buttons.
    /// </summary>
    public sealed class Ads : MonoBehaviour
    {
        /// <summary>The ad network's kit; null until it is in the build. Its reports come on the main thread.</summary>
        public static IAdKit Kit;

        public static bool Available => Kit != null && _me != null;
        /// <summary>An ad is up, or about to be: the menus wait.</summary>
        public static bool Busy => _me != null && (_me._starting || _me._desk.Busy);

        static Ads _me;
        /// <summary>Counted matches since the game was opened, and whether the results on screen belong to one.</summary>
        static int _inVisit;
        static bool _counted;

        AdDesk _desk;
        double _clock;
        bool _starting;
        GameObject _cover;
        UnityEngine.UI.Text _words;

        public static void Create(Transform parent)
        {
            _me = new GameObject("Ads").AddComponent<Ads>();
            _me.transform.SetParent(parent, false);
            _me._desk = new AdDesk(() => _me._clock);
            _me.MakeCover();
            _inVisit = 0;
            // Builds for trying things out show a stand-in card instead of a real ad; the store build never does
            bool trial = AutoPlay.Requested ? AutoPlay.AdsLike != null : Application.isEditor || Debug.isDebugBuild || Edition.Playtest;
            if (Kit == null && trial) Kit = TestAds.Create(_me.transform, AutoPlay.AdsLike);
        }

        /// <summary>Dims the menus and takes the taps while an ad is fetched, shown and closed.</summary>
        void MakeCover()
        {
            var safe = UiKit.MakeScreen("AdCover", 900, transform);
            var canvas = (RectTransform)safe.parent;
            var dim = UiKit.Img("Dim", canvas, null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, raycast: true);
            UiKit.Stretch(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.7f);
            dim.transform.SetAsFirstSibling();
            var plate = UiKit.Panel("Plate", safe, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 160f)).rectTransform;
            _words = UiKit.Label("Words", plate, null, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 80f));
            _words.fontStyle = FontStyle.Bold;
            _cover = canvas.gameObject;
            _cover.SetActive(false);
        }

        // ---------- For a prize ----------

        public static bool Ready(AdPrize p) => Available && !Busy && LocalPlayer.AdsLeft(p) > 0 && Kit.Ready(true);

        /// <summary>Shows the ad the player asked for.</summary>
        /// <param name="pay">Gives the prize (called only when it is earned) and says what it was.</param>
        /// <param name="after">The menus are back, prize or not.</param>
        public static void Watch(AdPrize prize, Func<string> pay, Action after)
        {
            if (!Ready(prize)) return;
            string place = prize.ToString().ToLowerInvariant(), got = null;
            bool over = false;
            _me.Cover("ads.moment");
            _me._desk.Show(Kit, true, place, () => _me.Up(false),
                () =>
                {
                    got = pay();
                    if (!over) return;
                    Say(got); // the kit's report came late: the player is back in the menus
                    after?.Invoke();
                },
                result =>
                {
                    over = true;
                    _me.Down();
                    Track(place, result);
                    Say(got ?? L.T(result == AdResult.ClosedEarly ? "ads.closed_early" : "ads.failed"));
                    after?.Invoke();
                });
        }

        static void Say(string text) { if (!string.IsNullOrEmpty(text)) GameFlow.Instance.Router.Toast(text); }

        // ---------- After a match ----------

        /// <summary>A match's results are about to show. Practice, trials, test drives and games with friends do not count.</summary>
        public static void MatchDone(bool counts)
        {
            _counted = counts;
            if (!counts) return;
            _inVisit++;
            LocalPlayer.AdMatchDone();
        }

        /// <summary>
        /// Leaving the results for the menus: an ad first when one may follow this match and is loaded; otherwise straight on.
        /// Play Again never comes here: nobody waits on an ad to fight.
        /// </summary>
        public static void AfterMatch(Action go)
        {
            if (Busy) return;
            if (!_counted || !Available || !LocalPlayer.AdBreakDue(_inVisit) || !Kit.Ready(false)) { go(); return; }
            _me.StartCoroutine(_me.Break(go));
        }

        IEnumerator Break(Action go)
        {
            // Said before it starts, so that it does not come out of nowhere
            _starting = true;
            Cover("ads.break");
            yield return new WaitForSecondsRealtime(0.9f);
            _starting = false;
            _desk.Show(Kit, false, "after_match", () => Up(true), null, result =>
            {
                Down();
                Track("after_match", result);
                go();
            });
        }

        // ---------- ----------

        void Cover(string key)
        {
            _words.text = L.T(key);
            _cover.SetActive(true);
        }

        void Up(bool afterMatch)
        {
            LocalPlayer.AdSeen(afterMatch);
            _words.text = "";
            AudioListener.pause = true; // the ad has its own sound
        }

        void Down()
        {
            _cover.SetActive(false);
            AudioListener.pause = false;
        }

        static void Track(string place, AdResult r) =>
            Stats.Track("ad_end", ("place", place), ("result", r == AdResult.Watched ? "watched" : r == AdResult.ClosedEarly ? "closed" : "failed"));

        void Update()
        {
            _clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f); // stands still while an ad is in front of the game
            _desk.Tick();
        }

        void OnApplicationPause(bool paused) { if (!paused) _desk?.Back(); }
    }
}
