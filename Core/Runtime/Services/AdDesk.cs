using System;

namespace IronClash.Core.Services
{
    /// <summary>What an ad kit reports about the ad it was asked to show.</summary>
    public enum AdEvent { Shown, Earned, Closed, Failed }

    public enum AdResult { Watched, ClosedEarly, Failed }

    /// <summary>An ad network's kit. It loads ads ahead by itself; nothing about the player is handed to it.</summary>
    public interface IAdKit
    {
        /// <summary>An ad is loaded and can start at once.</summary>
        bool Ready(bool prize);
        /// <summary>Shows one. <paramref name="prize"/>: an ad the player asked for (it reports Earned); otherwise the one after a match.</summary>
        void Show(bool prize, string place, Action<AdEvent> report);
    }

    /// <summary>
    /// Shows one ad at a time and always hands the game back, whatever the kit does: an ad that never comes up, a kit that
    /// throws or forgets to report. A prize that was earned is paid once, even when its report comes late.
    /// </summary>
    public sealed class AdDesk
    {
        /// <summary>Seconds an ad gets to come up, the longest one may stay, and how long its report may lag behind.</summary>
        public const double ComeUp = 6, Longest = 180, Lag = 2;

        readonly Func<double> _clock;
        Showing _now;

        sealed class Showing
        {
            public bool Prize, Up, Earned, Closed, Over;
            public double Until;
            public Action Seen, Pay;
            public Action<AdResult> Ended;
        }

        public AdDesk(Func<double> clock) { _clock = clock; }

        public bool Busy => _now != null;

        /// <param name="seen">It is on the screen.</param>
        /// <param name="pay">The prize is earned (once at most, before <paramref name="ended"/> unless the report was late).</param>
        /// <param name="ended">The game goes on. Always called, once.</param>
        public bool Show(IAdKit kit, bool prize, string place, Action seen, Action pay, Action<AdResult> ended)
        {
            if (Busy) return false;
            var s = _now = new Showing { Prize = prize, Until = _clock() + ComeUp, Seen = seen, Pay = pay, Ended = ended };
            try
            {
                if (!kit.Ready(prize)) End(s, AdResult.Failed);
                else kit.Show(prize, place, e => Report(s, e));
            }
            catch (Exception) { End(s, AdResult.Failed); }
            return true;
        }

        void Report(Showing s, AdEvent e)
        {
            switch (e)
            {
                case AdEvent.Shown: Up(s); break;
                case AdEvent.Earned:
                    if (!s.Prize || s.Earned) return;
                    Up(s);
                    s.Earned = true;
                    s.Pay?.Invoke();
                    if (s.Closed) End(s, AdResult.Watched);
                    break;
                case AdEvent.Closed:
                    if (s.Closed) return;
                    s.Closed = true;
                    if (!s.Prize || s.Earned) End(s, AdResult.Watched);
                    else s.Until = _clock() + Lag; // some kits report the prize just after closing
                    break;
                case AdEvent.Failed: End(s, s.Earned ? AdResult.Watched : AdResult.Failed); break;
            }
        }

        void Up(Showing s)
        {
            if (s.Up) return;
            s.Up = true;
            s.Until = _clock() + Longest;
            s.Seen?.Invoke();
        }

        /// <summary>Call every frame.</summary>
        public void Tick()
        {
            if (_now == null || _clock() < _now.Until) return;
            End(_now, _now.Earned ? AdResult.Watched : _now.Closed ? AdResult.ClosedEarly : AdResult.Failed);
        }

        /// <summary>The game is back in front: the ad is gone, so its report is due.</summary>
        public void Back()
        {
            if (_now != null && _now.Up) _now.Until = Math.Min(_now.Until, _clock() + Lag);
        }

        void End(Showing s, AdResult result)
        {
            if (s.Over) return;
            s.Over = true;
            if (_now == s) _now = null;
            s.Ended?.Invoke(result);
        }
    }
}
