using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace IronClash.Core.Services
{
    /// <summary>Why the account service did not do what was asked.</summary>
    public enum CloudProblem
    {
        Offline,
        /// <summary>The login is no longer valid: the player has to log in again.</summary>
        LoginEnded,
        /// <summary>Another phone saved in between (the write lock did not match).</summary>
        Conflict,
        TooBusy,
        Refused,
    }

    public sealed class CloudException : Exception
    {
        public readonly CloudProblem Problem;
        public CloudException(CloudProblem problem, string detail) : base(detail) { Problem = problem; }
    }

    /// <summary>A login the account service has accepted. Lives in memory only, but for the session token.</summary>
    public sealed class CloudLogin
    {
        public string PlayerId;
        /// <summary>Proves the player in every call; valid for <see cref="ExpiresIn"/> seconds.</summary>
        public string IdToken;
        /// <summary>Renews the login later without asking the player again.</summary>
        public string SessionToken;
        public int ExpiresIn;
    }

    /// <summary>The player's progress as the account keeps it.</summary>
    [Serializable]
    public sealed class CloudCopy
    {
        /// <summary>The save format of the game that wrote it: an older game must not touch a newer copy.</summary>
        public int Format;
        public long SavedAt;
        public string Save;
    }

    /// <summary>A copy together with its write lock, which changes every time any phone saves.</summary>
    public sealed class StoredCopy
    {
        public CloudCopy Copy;
        public string Lock;
    }

    /// <summary>The live account service: accounts by social login, and one saved copy of the progress for each.</summary>
    public interface ICloudAccounts
    {
        Task<CloudLogin> SignInAsync(SocialIdentity who);
        Task<CloudLogin> RenewAsync(string sessionToken);
        /// <summary>Null when the account has nothing saved.</summary>
        Task<StoredCopy> ReadAsync(CloudLogin login);
        /// <summary>Saves over the copy that has this lock (null: there was none) and returns the new lock.</summary>
        Task<string> WriteAsync(CloudLogin login, CloudCopy copy, string writeLock);
        /// <summary>Deletes the saved copy and then the account itself.</summary>
        Task DeleteAsync(CloudLogin login);
    }

    /// <summary>What a save holds, for the player to tell two apart.</summary>
    public sealed class ProgressSummary
    {
        public string Name;
        public int Level, Matches, Wins, Robots;
        public long SavedAt;
        /// <summary>There is something to lose: the First Fight is done.</summary>
        public bool Played;
        /// <summary>Changes only with what a player would miss, not with the bookkeeping of opening the game.</summary>
        public string Mark;
    }

    /// <summary>The progress on this phone.</summary>
    public interface IPhoneProfile
    {
        string Read();
        /// <summary>Null when the text is not a save.</summary>
        ProgressSummary Summarise(string save);
        /// <summary>False in a fight: nothing is swapped under a match.</summary>
        bool CanReplace { get; }
        bool Replace(string save);
        void StartFresh();
        void Remember(AccountRecord record);
    }

    /// <summary>What the phone remembers about the login. Kept beside the save, never inside it.</summary>
    [Serializable]
    public sealed class AccountRecord
    {
        public string PlayerId = "", Provider = "", Name = "", SessionToken = "";
        /// <summary>The account's copy as this phone last saw it, and what the phone's own save was then.</summary>
        public string Lock = "", SyncedHash = "", SyncedMark = "";
        /// <summary>What was last sent. The answer can get lost on a bad connection: this is how the phone knows its own copy again.</summary>
        public string SentHash = "", SentMark = "";
        public long SyncedAt;
        public bool LoginEnded;
    }

    public enum SyncMove { Nothing, Upload, Download, Ask }

    public enum AccountResult
    {
        /// <summary>The phone and the account already agree (or the player is logged out, or deleted).</summary>
        Done,
        Saved,
        Loaded,
        /// <summary>Both hold progress the other does not: <see cref="PlayerAccount.Choice"/> has the two.</summary>
        NeedsChoice,
        Cancelled,
        Offline,
        LoginEnded,
        /// <summary>This phone's progress belongs to another account.</summary>
        OtherAccount,
        /// <summary>The account was last saved by a newer version of the game.</summary>
        UpdateNeeded,
        /// <summary>Not now: in a fight, something else is under way, or the service is busy.</summary>
        Later,
        Failed,
    }

    /// <summary>The two saves the player has to choose between.</summary>
    public sealed class AccountChoice
    {
        public ProgressSummary Phone, Account;
        /// <summary>Came up while logging in, so cancelling it leaves the player a guest.</summary>
        public bool AtLogin;
        internal StoredCopy Stored;
    }

    /// <summary>
    /// Logging in with Facebook (or another network) and keeping the progress in the account. Playing as a guest needs none of
    /// this. Progress belongs to the account: logging out saves it there and leaves the phone with a new player, so two people
    /// can share a phone. Nothing is ever overwritten silently: when the phone and the account both moved on, the player chooses.
    /// </summary>
    public sealed class PlayerAccount
    {
        readonly ICloudAccounts _cloud;
        readonly IPhoneProfile _phone;
        readonly int _format;
        readonly Func<long> _now;
        CloudLogin _login;
        long _renewAt;

        public AccountRecord Record { get; private set; }
        public AccountChoice Choice { get; private set; }
        public bool Working { get; private set; }
        /// <summary>What went wrong last, for the log only.</summary>
        public string LastError { get; private set; }

        public bool LoggedIn => !string.IsNullOrEmpty(Record.PlayerId);
        /// <summary>The phone holds something the account does not have yet.</summary>
        public bool Unsaved => LoggedIn && Hash(_phone.Read()) != Record.SyncedHash;

        public PlayerAccount(ICloudAccounts cloud, IPhoneProfile phone, AccountRecord record, int format, Func<long> now)
        {
            _cloud = cloud;
            _phone = phone;
            Record = record ?? new AccountRecord();
            _format = format;
            _now = now;
        }

        // ---------- What the player does ----------

        public Task<AccountResult> LoginAsync(ISocialSignIn social) => Run(async () =>
        {
            var who = await social.SignInAsync();
            if (who == null) return AccountResult.Cancelled;
            var login = await _cloud.SignInAsync(who);
            if (LoggedIn && Record.PlayerId != login.PlayerId) return AccountResult.OtherAccount;
            bool guest = !LoggedIn;
            if (guest) Record = new AccountRecord { PlayerId = login.PlayerId, Provider = who.Provider.ToString() };
            Record.Name = who.DisplayName ?? "";
            Accept(login);
            return await Compare(guest);
        });

        /// <summary>Brings the phone and the account together. Safe to call at any time.</summary>
        public Task<AccountResult> SyncAsync() => Run(() =>
        {
            if (!LoggedIn) return Task.FromResult(AccountResult.Done);
            if (Record.LoginEnded) return Task.FromResult(AccountResult.LoginEnded);
            return Compare(false);
        });

        public Task<AccountResult> ChooseAsync(bool keepPhone) => Run(async () =>
        {
            var choice = Choice;
            if (choice == null) return AccountResult.Done;
            if (!keepPhone)
            {
                var loaded = Load(choice.Stored);
                if (loaded == AccountResult.Loaded) Choice = null;
                return loaded;
            }
            try { await Save(_phone.Read(), choice.Stored.Lock); }
            catch (CloudException e) when (e.Problem == CloudProblem.Conflict) { return await Compare(choice.AtLogin); } // saved again meanwhile: look again
            Choice = null;
            return AccountResult.Saved;
        });

        /// <summary>Neither: at login the player stays a guest; later on, it is asked again another time.</summary>
        public void CancelChoice()
        {
            if (Choice == null) return;
            bool atLogin = Choice.AtLogin;
            Choice = null;
            if (atLogin) Forget();
        }

        /// <summary>Saves, then leaves the phone with a new player. Without a connection nothing happens, so nothing is lost.</summary>
        public Task<AccountResult> LogoutAsync() => Run(async () =>
        {
            if (!LoggedIn) return AccountResult.Done;
            if (Record.LoginEnded) return AccountResult.LoginEnded;
            if (!_phone.CanReplace) return AccountResult.Later;
            string leaving = _phone.Read();
            var r = await Compare(false);
            if (r != AccountResult.Done && r != AccountResult.Saved && r != AccountResult.Loaded) return r;
            if (r != AccountResult.Loaded && _phone.Read() != leaving || !_phone.CanReplace) return AccountResult.Later; // played on meanwhile
            LogoutAnyway();
            return AccountResult.Done;
        });

        /// <summary>For a login that has ended: what the account does not have is lost, so the player is asked first.</summary>
        public void LogoutAnyway()
        {
            Forget();
            _phone.StartFresh();
        }

        /// <summary>Deletes the account and its progress for good, then the progress on this phone.</summary>
        public Task<AccountResult> DeleteAsync() => Run(async () =>
        {
            if (LoggedIn)
            {
                if (Record.LoginEnded) return AccountResult.LoginEnded;
                if (!_phone.CanReplace) return AccountResult.Later;
                await WithLogin(async l => { await _cloud.DeleteAsync(l); return true; });
            }
            LogoutAnyway();
            return AccountResult.Done;
        });

        // ---------- How it is done ----------

        /// <summary>What to do with a phone and an account that may both have changed.</summary>
        public static SyncMove Decide(bool saved, bool same, bool phonePlayed, bool sawThisCopy, bool sawEarlierCopy, bool phoneChanged, bool phoneProgressed)
        {
            if (!saved) return SyncMove.Upload;
            if (same) return SyncMove.Nothing;
            if (sawThisCopy) return phoneChanged ? SyncMove.Upload : SyncMove.Nothing;
            if (!phonePlayed || (sawEarlierCopy && !phoneProgressed)) return SyncMove.Download;
            return SyncMove.Ask;
        }

        async Task<AccountResult> Compare(bool atLogin)
        {
            for (int tries = 0; ; tries++)
            {
                var stored = await WithLogin(l => _cloud.ReadAsync(l));
                if (stored != null && stored.Copy.Format > _format) return AccountResult.UpdateNeeded;
                var theirs = stored == null ? null : _phone.Summarise(stored.Copy.Save);
                string save = _phone.Read();
                var mine = _phone.Summarise(save);
                string hash = Hash(save);
                Choice = null;
                if (stored != null && stored.Lock != Record.Lock && Record.SentHash != "" && Hash(stored.Copy.Save) == Record.SentHash)
                {
                    // This phone's own copy, whose answer never came
                    Record.Lock = stored.Lock;
                    Record.SyncedHash = Record.SentHash;
                    Record.SyncedMark = Record.SentMark;
                }
                // (A copy that cannot be read counts as none: the phone's own takes its place)
                var move = Decide(theirs != null, stored != null && Hash(stored.Copy.Save) == hash, mine != null && mine.Played,
                    stored != null && stored.Lock == Record.Lock, !string.IsNullOrEmpty(Record.Lock),
                    hash != Record.SyncedHash, mine == null || mine.Mark != Record.SyncedMark);
                switch (move)
                {
                    case SyncMove.Nothing:
                        Synced(save, stored.Lock);
                        return AccountResult.Done;
                    case SyncMove.Download:
                        return Load(stored);
                    case SyncMove.Ask:
                        theirs.SavedAt = stored.Copy.SavedAt;
                        Choice = new AccountChoice { Phone = mine, Account = theirs, AtLogin = atLogin, Stored = stored };
                        return AccountResult.NeedsChoice;
                }
                try
                {
                    await Save(save, stored?.Lock);
                    return AccountResult.Saved;
                }
                catch (CloudException e) when (e.Problem == CloudProblem.Conflict && tries < 2) { } // another phone was quicker: look again
            }
        }

        async Task Save(string save, string writeLock)
        {
            var copy = new CloudCopy { Format = _format, SavedAt = _now(), Save = save };
            Record.SentHash = Hash(save);
            Record.SentMark = _phone.Summarise(save)?.Mark ?? "";
            _phone.Remember(Record);
            Synced(save, await WithLogin(l => _cloud.WriteAsync(l, copy, writeLock)));
        }

        AccountResult Load(StoredCopy stored)
        {
            if (!_phone.CanReplace) return AccountResult.Later;
            if (!_phone.Replace(stored.Copy.Save)) return AccountResult.Failed;
            Synced(_phone.Read(), stored.Lock);
            return AccountResult.Loaded;
        }

        void Synced(string save, string writeLock)
        {
            Record.Lock = writeLock ?? "";
            Record.SyncedHash = Hash(save);
            Record.SyncedMark = _phone.Summarise(save)?.Mark ?? "";
            Record.SyncedAt = _now();
            _phone.Remember(Record);
        }

        void Forget()
        {
            Record = new AccountRecord();
            _login = null;
            Choice = null;
            _phone.Remember(Record);
        }

        void Accept(CloudLogin login)
        {
            _login = login;
            _renewAt = _now() + Math.Max(0, login.ExpiresIn - 60);
            Record.SessionToken = login.SessionToken ?? "";
            Record.LoginEnded = false;
            _phone.Remember(Record);
        }

        async Task Renew()
        {
            try { Accept(await _cloud.RenewAsync(Record.SessionToken)); }
            catch (CloudException e) when (e.Problem == CloudProblem.LoginEnded)
            {
                _login = null;
                Record.LoginEnded = true;
                _phone.Remember(Record);
                throw;
            }
        }

        async Task<T> WithLogin<T>(Func<CloudLogin, Task<T>> go)
        {
            bool renewed = _login == null || _now() >= _renewAt;
            if (renewed) await Renew();
            try { return await go(_login); }
            catch (CloudException e) when (e.Problem == CloudProblem.LoginEnded && !renewed) { await Renew(); } // ended early (or the phone's clock was moved)
            return await go(_login);
        }

        async Task<AccountResult> Run(Func<Task<AccountResult>> go)
        {
            if (Working) return AccountResult.Later;
            Working = true;
            LastError = null;
            try { return await go(); }
            catch (CloudException e)
            {
                LastError = e.Message;
                switch (e.Problem)
                {
                    case CloudProblem.Offline: return AccountResult.Offline;
                    case CloudProblem.LoginEnded: return AccountResult.LoginEnded;
                    case CloudProblem.TooBusy:
                    case CloudProblem.Conflict: return AccountResult.Later;
                    default: return AccountResult.Failed;
                }
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return AccountResult.Failed;
            }
            finally { Working = false; }
        }

        static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""))).Replace("-", "");
        }
    }
}
