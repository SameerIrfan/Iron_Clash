using System;
using IronClash.Client.Flow;
using IronClash.Core.Services;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The very first screen of a new player, once Facebook login works: log in (and get an earlier player back) or play as a
    /// guest. A guest can log in later, in Settings.
    /// </summary>
    public sealed class WelcomeScreen : UiScreen
    {
        public override string Background => "Bg_title";
        public override bool TopBar => false;
        public override bool OnBack() => false;

        public override void Build()
        {
            foreach (Transform c in Root) UnityEngine.Object.Destroy(c.gameObject);
            UiKit.Img("Logo", Root, "Logo", Centre, new Vector2(0f, 230f), new Vector2(740f, 382f));
            FacebookButton.Make(Root, Centre, new Vector2(0f, -90f), new Vector2(620f, 120f), () => Account.Login(() => { if (Router.Current == this) Build(); }));
            UiKit.MakeButton("Guest", Root, "account.guest", () => GameFlow.Instance.StartTutorial(), Centre, new Vector2(0f, -235f), new Vector2(620f, 110f));
            UiKit.Label("Why", Root, "account.why", 26, TextAnchor.UpperCenter, Centre, new Vector2(0f, -370f), new Vector2(1100f, 110f));
        }
    }

    /// <summary>
    /// "Continue with Facebook": Facebook's wording and blue (its login button rules) in the game's own button frame. Facebook's
    /// logo may only be its official file, so there is none until that comes with the kit.
    /// </summary>
    public static class FacebookButton
    {
        static readonly Color Blue = new Color32(0x18, 0x77, 0xF2, 0xFF);

        public static void Make(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, Action login)
        {
            Button b = null;
            b = UiKit.MakeButton("Facebook", parent, "account.facebook", () =>
            {
                b.interactable = false; // one login at a time, and the player sees that it is under way
                b.GetComponentInChildren<Text>().text = L.T("account.connecting");
                login();
            }, anchor, pos, size);
            var rt = (RectTransform)b.transform;
            var fill = UiKit.Img("Blue", rt, null, new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(48f, 30f));
            fill.color = Blue;
            fill.rectTransform.SetAsFirstSibling();
            b.GetComponentInChildren<Text>().color = Color.white;
        }
    }

    /// <summary>
    /// This phone and the account each hold progress the other does not: the player sees both and keeps one. Nothing is
    /// replaced before they have confirmed it.
    /// </summary>
    public sealed class AccountChoiceScreen : UiScreen
    {
        public override string Background => "Bg_crew";
        public override bool TopBar => false;
        bool _busy;

        public override void Build()
        {
            foreach (Transform c in Root) UnityEngine.Object.Destroy(c.gameObject);
            var choice = Account.Choice;
            if (choice == null) return;
            var title = UiKit.Label("Title", Root, "account.choose", 50, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1500f, 70f));
            title.fontStyle = FontStyle.Bold;
            UiKit.Label("Hint", Root, "account.choose_hint", 28, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -145f), new Vector2(1500f, 50f));
            Card("Phone", choice.Phone, -430f, "account.this_phone", true);
            Card("Account", choice.Account, 430f, "account.your_account", false);
            UiKit.MakeButton("NotNow", Root, choice.AtLogin ? "account.stay_guest" : "account.decide_later", () => Router.Back(), new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(460f, 100f));
        }

        void Card(string name, ProgressSummary p, float x, string titleKey, bool phone)
        {
            var card = UiKit.Panel(name, Root, Centre, new Vector2(x, -10f), new Vector2(800f, 600f)).rectTransform;
            var t = UiKit.Label("Title", card, titleKey, 36, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(700f, 50f));
            t.fontStyle = FontStyle.Bold;
            t.color = UiKit.Hazard;
            var who = UiKit.Label("Name", card, null, 32, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(700f, 46f));
            who.text = p.Name == "" ? L.T("account.no_name") : p.Name;
            var rows = new (string key, string value)[]
            {
                ("account.level", p.Level.ToString("N0")),
                ("profile.matches", p.Matches.ToString("N0")),
                ("profile.wins", p.Wins.ToString("N0")),
                ("profile.robots", p.Robots.ToString("N0")),
                ("account.last_saved", phone ? L.T("account.today") : Day(p.SavedAt)),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var k = UiKit.Label("Key" + i, card, rows[i].key, 28, TextAnchor.MiddleLeft, TopLeft, new Vector2(70f, -160f - i * 56f), new Vector2(360f, 50f));
                k.color = UiKit.Muted;
                var v = UiKit.Label("Value" + i, card, null, 30, TextAnchor.MiddleRight, TopRight, new Vector2(-70f, -160f - i * 56f), new Vector2(300f, 50f));
                v.text = rows[i].value;
                v.fontStyle = FontStyle.Bold;
            }
            UiKit.MakeButton("Keep" + name, card, "account.keep", () =>
            {
                if (_busy) return;
                Router.Confirm(L.T(phone ? "account.confirm_phone" : "account.confirm_account"), "account.keep", () =>
                {
                    if (_busy) return;
                    _busy = true;
                    Account.Choose(phone, () => { _busy = false; if (Router.Current == this) Build(); });
                });
            }, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(420f, 100f), primary: true);
        }

        static string Day(long unix)
        {
            var d = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
            if (d.Date == DateTime.Now.Date) return L.T("account.today");
            return L.T("calendar.date", d.Day, L.T("calendar.month." + d.Month));
        }

        public override bool OnBack()
        {
            if (_busy) return false;
            Account.PutOff();
            return true;
        }
    }
}
