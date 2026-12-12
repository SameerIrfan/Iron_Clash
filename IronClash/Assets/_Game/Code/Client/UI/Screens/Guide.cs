using IronClash.Client.Flow;
using IronClash.Core.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace IronClash.Client.UI.Screens
{
    /// <summary>
    /// The new player's next step (first repair, upgrade, paint job, match) as a card along the bottom left. It follows
    /// the profile by itself, takes the player to the right screen, and can be closed for good.
    /// </summary>
    public sealed class GuideCard : MonoBehaviour
    {
        UiScreen _screen;
        RectTransform _root;
        float _width;
        FirstStep _shown;
        bool _waiting;

        public static void Add(UiScreen screen, float width)
        {
            if (LocalPlayer.NextStep == FirstStep.None) return;
            var rt = UiKit.Rect("GuideCard", screen.Root, Vector2.zero, new Vector2(30f, 30f), new Vector2(width, 150f));
            var card = rt.gameObject.AddComponent<GuideCard>();
            card._screen = screen;
            card._root = rt;
            card._width = width;
            card.Refresh();
            LocalPlayer.Changed += card.Refresh;
        }

        void OnDestroy() => LocalPlayer.Changed -= Refresh;

        void Refresh()
        {
            var step = LocalPlayer.NextStep;
            bool waiting = step == FirstStep.Play && LocalPlayer.InRepair(LocalPlayer.SelectedRobot);
            if (step == _shown && waiting == _waiting) return;
            _shown = step;
            _waiting = waiting;
            Hub.Clear(_root);
            if (step == FirstStep.None) return;
            string key = "guide." + step.ToString().ToLowerInvariant();
            var p = UiKit.Img("Panel", _root, "Slice_tab-selected", Vector2.zero, Vector2.zero, new Vector2(_width, 150f), raycast: true).rectTransform;
            bool here = IsHere(step);
            float text = _width - (here ? 120f : 320f);
            Hub.Small(p, L.T("guide.step", (int)step, FirstSteps.Count), 20, new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(text, 28f), UiKit.Muted, TextAnchor.MiddleLeft);
            Hub.Small(p, L.T(key), 28, new Vector2(0f, 1f), new Vector2(28f, -40f), new Vector2(text, 38f), UiKit.Hazard, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Hub.Small(p, L.T(key + (here ? ".here" : waiting ? ".wait" : ".why"), LocalPlayer.SelectedRobot.Def.Name), 21, new Vector2(0f, 1f), new Vector2(28f, -78f), new Vector2(text, 60f), UiKit.TextColour, TextAnchor.UpperLeft);
            if (!here) UiKit.MakeButton("GuideGo", p, "guide.go", Go, new Vector2(1f, 0.5f), new Vector2(-92f, 0f), new Vector2(190f, 92f), primary: true);
            UiKit.IconButton("GuideClose", p, "Icon_close", LocalPlayer.EndGuide, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(64f, 64f));
        }

        bool IsHere(FirstStep step) =>
            step == FirstStep.Repair ? _screen is WorkshopScreen : (step == FirstStep.Upgrade || step == FirstStep.Paint) && _screen is GarageScreen;

        void Go()
        {
            var r = _screen.Router;
            if (!(_screen is HomeScreen)) r.Reset(new HomeScreen());
            r.Push(_shown == FirstStep.Repair ? new WorkshopScreen() : _shown == FirstStep.Play ? new ModeSelectScreen() : (UiScreen)new GarageScreen());
        }
    }

    /// <summary>A pulsing frame around the button the guide wants pressed; it goes when that step is done.</summary>
    public sealed class GuideMark : MonoBehaviour
    {
        const float Thick = 6f;
        FirstStep _step;
        CanvasGroup _group;

        public static void Add(Transform button, FirstStep step)
        {
            if (LocalPlayer.NextStep != step) return;
            var target = (RectTransform)button;
            var rt = UiKit.Rect("GuideMark", target, new Vector2(0.5f, 0.5f), Vector2.zero, target.sizeDelta + new Vector2(16f, 16f));
            var mark = rt.gameObject.AddComponent<GuideMark>();
            mark._step = step;
            mark._group = rt.gameObject.AddComponent<CanvasGroup>();
            mark._group.blocksRaycasts = mark._group.interactable = false;
            float w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            Bar(rt, new Vector2(0.5f, 1f), new Vector2(w, Thick));
            Bar(rt, new Vector2(0.5f, 0f), new Vector2(w, Thick));
            Bar(rt, new Vector2(0f, 0.5f), new Vector2(Thick, h));
            Bar(rt, new Vector2(1f, 0.5f), new Vector2(Thick, h));
            LocalPlayer.Changed += mark.Refresh;
        }

        static void Bar(RectTransform rt, Vector2 anchor, Vector2 size) => UiKit.Img("Bar", rt, null, anchor, Vector2.zero, size).color = UiKit.Hazard;

        void Refresh() => gameObject.SetActive(LocalPlayer.NextStep == _step);

        void Update() => _group.alpha = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f));

        void OnDestroy() => LocalPlayer.Changed -= Refresh;
    }
}
