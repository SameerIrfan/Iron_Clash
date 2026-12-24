using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IronClash.Client.UI;
using IronClash.Client.UI.Screens;
using IronClash.Core.Services;
using IronClash.Core.Social;
using UnityEngine;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// Logging in with Facebook, and saving the progress in the account while the player plays (the rules: Core's PlayerAccount).
    /// Playing as a guest stays possible and complete. The login is offered only when it can work: Facebook's kit is in the build
    /// (it sets <see cref="Facebook"/>) and the project is linked to Unity's services. README, Appendix A 11.
    /// </summary>
    public sealed class Account : MonoBehaviour
    {
        /// <summary>Facebook's login on this device; null until its kit is in the build.</summary>
        public static ISocialSignIn Facebook;

        static string Project => AutoPlay.AccountsHost != null ? "test-project" : Application.cloudProjectId;

        /// <summary>The login can be offered.</summary>
        public static bool Available => Facebook != null && Facebook.IsAvailable && !string.IsNullOrEmpty(Project);
        public static bool LoggedIn => Available && Mine.LoggedIn;
        public static bool LoginEnded => LoggedIn && Mine.Record.LoginEnded;
        public static bool Working => _mine != null && _mine.Working;
        public static string Name => Mine.Record.Name;
        public static AccountChoice Choice => Mine.Choice;
        /// <summary>The save of this start has been compared with the account's (or could not be).</summary>
        public static bool Checked { get; private set; }

        static Account _me;
        static PlayerAccount _mine;
        static string _file;

        /// <summary>The account of the profile being played: the developer's own profile has its own.</summary>
        static PlayerAccount Mine
        {
            get
            {
                if (_mine != null && _file == LocalPlayer.FileName) return _mine;
                _file = LocalPlayer.FileName;
                _mine = new PlayerAccount(new CloudAccounts(Project, CopyKey, AutoPlay.AccountsHost), new Phone(_file), ReadRecord(_file), LocalPlayer.SaveFormat, () => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                return _mine;
            }
        }

        static string CopyKey => DevMode.Unlimited || Edition.AdminBuild ? "progress_admin" : Edition.Playtest ? "progress_playtest" : Debug.isDebugBuild ? "progress_dev" : "progress";

        public static void Create(Transform parent)
        {
            _me = new GameObject("Account").AddComponent<Account>();
            _me.transform.SetParent(parent, false);
            if (AutoPlay.AccountsHost != null)
            {
                var who = AutoPlay.FakeFacebook.Split(':');
                Facebook = new FakeSocialSignIn(IdentityProvider.Facebook, who[0], who[1]) { Identity = { AccessToken = "test:" + who[0] } };
            }
            LocalPlayer.Changed += () => _me._changed = true;
        }

        // ---------- The save on this phone ----------

        sealed class Phone : IPhoneProfile
        {
            readonly string _file;
            public Phone(string file) { _file = file; }

            /// <summary>The developer may switch profiles while an answer is on its way: it must not land in the other one.</summary>
            void Same() { if (LocalPlayer.FileName != _file) throw new InvalidOperationException("another profile is being played"); }

            public string Read() { Same(); return LocalPlayer.AccountCopy(); }
            public bool Replace(string save) { Same(); return LocalPlayer.UseCopy(save); }
            public void StartFresh() { Same(); LocalPlayer.Reset(); }

            /// <summary>Only on screens that hold on to nothing of the old progress.</summary>
            public bool CanReplace
            {
                get
                {
                    var flow = GameFlow.Instance;
                    if (flow == null || flow.Session.State != null) return false;
                    var s = flow.Router.Current;
                    return s is SplashScreen || s is WelcomeScreen || s is HomeScreen || s is SettingsScreen || s is AccountChoiceScreen;
                }
            }

            public ProgressSummary Summarise(string save)
            {
                var s = LocalPlayer.ReadCopy(save);
                if (s == null) return null;
                return new ProgressSummary
                {
                    Name = string.IsNullOrEmpty(s.Name) ? "" : $"{s.Name}#{s.Discriminator:0000}",
                    Level = s.Level,
                    Matches = s.Matches,
                    Wins = s.Wins,
                    Robots = s.Robots.Count,
                    Played = s.TutorialDone || s.Matches > 0,
                    Mark = string.Join(",", s.Matches, s.Level, s.Xp, string.Join("/", s.Balances), string.Join("/", s.Robots.Select(r => r.DefId + r.Level)),
                        s.AddOns.Count, s.Parts?.Count ?? 0, s.InventoryUpgrades, s.Name),
                };
            }

            public void Remember(AccountRecord record)
            {
                string path = RecordPath(_file);
                try
                {
                    if (string.IsNullOrEmpty(record.PlayerId)) File.Delete(path);
                    else File.WriteAllText(path, JsonUtility.ToJson(record, true));
                }
                catch (Exception e) { Debug.LogWarning($"[Account] Could not keep the login: {e.Message}"); }
            }
        }

        /// <summary>The login is kept beside the profile, in the game's private folder.</summary>
        public static string RecordPath(string file) => Path.Combine(Application.persistentDataPath, "account-" + file);

        static AccountRecord ReadRecord(string file)
        {
            try { return File.Exists(RecordPath(file)) ? JsonUtility.FromJson<AccountRecord>(File.ReadAllText(RecordPath(file))) : null; }
            catch (Exception e) { Debug.LogWarning($"[Account] Could not read the login: {e.Message}"); return null; }
        }

        // ---------- Saving while playing ----------

        static readonly float SaveEvery = AutoPlay.AccountsHost != null ? 3f : 60f;
        const float LongestWait = 900f;
        bool _changed = true, _waiting, _quiet;
        float _next;
        int _fails;

        void Update()
        {
            if (!LoggedIn || LoginEnded) { Checked = true; return; }
            if (_quiet || Mine.Working || Time.unscaledTime < _next) return;
            var s = GameFlow.Instance.Router.Current;
            if (Mine.Choice != null)
            {
                if (GameFlow.Instance.Session.State == null && s is HomeScreen) GameFlow.Instance.Router.Push(new AccountChoiceScreen());
                return;
            }
            if (_waiting ? new Phone(_file).CanReplace : _changed) Sync();
        }

        /// <summary>The game goes to the background: save now, it may not come back.</summary>
        void OnApplicationPause(bool paused)
        {
            if (paused && _changed && !_quiet && LoggedIn && !LoginEnded && !Mine.Working && Mine.Choice == null) Sync();
        }

        async void Sync()
        {
            _changed = _waiting = false;
            var account = Mine;
            var r = await account.SyncAsync();
            if (this == null || account != _mine) return; // closed, or another profile
            Log("sync", r);
            Checked = true;
            _next = Time.unscaledTime + SaveEvery;
            switch (r)
            {
                case AccountResult.Done:
                case AccountResult.Saved:
                    _fails = 0;
                    break;
                case AccountResult.Loaded:
                    _fails = 0;
                    if (GameFlow.Instance.Router.Current is SplashScreen) break; // about to open Home with it
                    ShowLoaded();
                    break;
                case AccountResult.NeedsChoice:
                    _next = 0f; // asked on Home
                    break;
                case AccountResult.UpdateNeeded:
                case AccountResult.LoginEnded:
                    _quiet = r == AccountResult.UpdateNeeded;
                    if (GameFlow.Instance.Session.State == null) Say(r);
                    break;
                case AccountResult.Later when !new Phone(_file).CanReplace:
                    _waiting = true; // the account has something newer: taken as soon as the player is back on Home
                    _next = 0f;
                    break;
                default:
                    _changed = true;
                    _next = Time.unscaledTime + Mathf.Min(LongestWait, SaveEvery * (1 << Mathf.Min(_fails++, 4)));
                    break;
            }
        }

        // ---------- What the player presses ----------

        /// <summary>Waits for a save that happens to be under way, rather than turning the player's tap down.</summary>
        static async Task<PlayerAccount> Free()
        {
            while (Mine.Working) await Task.Yield();
            return Mine;
        }

        /// <summary>Logs in and shows what came of it. <paramref name="stayed"/>: the player is still on the screen they pressed it on.</summary>
        public static async void Login(Action stayed)
        {
            var r = await (await Free()).LoginAsync(Facebook);
            Log("login", r);
            Restart();
            var flow = GameFlow.Instance;
            switch (r)
            {
                case AccountResult.Loaded:
                    ShowLoaded();
                    return;
                case AccountResult.Saved:
                case AccountResult.Done:
                    if (!LocalPlayer.Data.TutorialDone) { flow.StartTutorial(); return; }
                    flow.Router.Toast(L.T("account.logged_in", Name));
                    break;
                case AccountResult.NeedsChoice:
                    flow.Router.Push(new AccountChoiceScreen());
                    return;
                case AccountResult.Cancelled:
                    break;
                default:
                    Say(r);
                    break;
            }
            stayed();
        }

        public static async void Choose(bool keepPhone, Action stayed)
        {
            var r = await (await Free()).ChooseAsync(keepPhone);
            Log("choice", r);
            Restart();
            if (r == AccountResult.Loaded) { ShowLoaded(); return; }
            if (r == AccountResult.Saved || r == AccountResult.Done)
            {
                GameFlow.Instance.Router.Reset(new HomeScreen());
                GameFlow.Instance.Router.Toast(L.T("account.logged_in", Name));
                return;
            }
            if (r != AccountResult.NeedsChoice) Say(r);
            stayed();
        }

        /// <summary>Neither yet: a guest stays a guest, someone logged in is asked again at the next start.</summary>
        public static void PutOff()
        {
            Mine.CancelChoice();
            _me._quiet = LoggedIn;
        }

        public static async void Logout(Action stayed)
        {
            var r = await (await Free()).LogoutAsync();
            Log("logout", r);
            if (r == AccountResult.Done) { GameFlow.Instance.Router.Reset(new SplashScreen()); return; }
            if (r == AccountResult.NeedsChoice) { GameFlow.Instance.Router.Push(new AccountChoiceScreen()); return; }
            Say(r);
            stayed();
        }

        /// <summary>After a login that ended: what was not saved in time is lost (the player has been asked).</summary>
        public static void LogoutAnyway()
        {
            Mine.LogoutAnyway();
            GameFlow.Instance.Router.Reset(new SplashScreen());
        }

        public static async void Delete(Action stayed)
        {
            var r = await (await Free()).DeleteAsync();
            Log("delete", r);
            if (r == AccountResult.Done)
            {
                GameFlow.Instance.Router.Reset(new SplashScreen());
                GameFlow.Instance.Router.Toast(L.T("settings.deleted"));
                return;
            }
            Say(r);
            stayed();
        }

        /// <summary>How long ago the account was last brought up to date, for the player.</summary>
        public static string SavedLine
        {
            get
            {
                if (LoginEnded) return L.T("account.ended_note");
                if (Working) return L.T("account.saving");
                long ago = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Mine.Record.SyncedAt;
                if (Mine.Record.SyncedAt == 0) return L.T("account.not_saved");
                return ago < 120 ? L.T("account.saved_now") : ago < 7200 ? L.T("account.saved_minutes", ago / 60) : ago < 172800 ? L.T("account.saved_hours", ago / 3600) : L.T("account.saved_days", ago / 86400);
            }
        }

        static void Restart()
        {
            _me._quiet = _me._waiting = false;
            _me._changed = true;
            _me._fails = 0;
            _me._next = Time.unscaledTime + SaveEvery;
        }

        static void ShowLoaded()
        {
            if (!LocalPlayer.Data.TutorialDone) { GameFlow.Instance.StartTutorial(); return; } // the account's player never got past the First Fight
            GameFlow.Instance.Router.Reset(new HomeScreen());
            GameFlow.Instance.Router.Toast(L.T("account.loaded", LocalPlayer.Tag));
        }

        static void Say(AccountResult r) => GameFlow.Instance.Router.Toast(L.T(r switch
        {
            AccountResult.Offline => "common.offline",
            AccountResult.LoginEnded => "account.ended",
            AccountResult.OtherAccount => "account.other",
            AccountResult.UpdateNeeded => "account.update",
            AccountResult.Later => "account.later",
            _ => "account.failed",
        }));

        static void Log(string what, AccountResult r)
        {
            if (Debug.isDebugBuild || r == AccountResult.Failed) Debug.Log($"[Account] {what}: {r}{(_mine?.LastError != null ? " (" + _mine.LastError + ")" : "")}");
        }
    }
}
