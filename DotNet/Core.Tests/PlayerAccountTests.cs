using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using IronClash.Core.Services;
using IronClash.Core.Social;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    /// <summary>Logging in with Facebook and keeping the progress in the account (PlayerAccount).</summary>
    [TestFixture]
    public class PlayerAccountTests
    {
        /// <summary>The account service in memory, with everything that can go wrong with it.</summary>
        sealed class Cloud : ICloudAccounts
        {
            public readonly Dictionary<string, string> Players = new Dictionary<string, string>(); // Facebook id to player
            public readonly Dictionary<string, StoredCopy> Saved = new Dictionary<string, StoredCopy>();
            public readonly HashSet<string> Ended = new HashSet<string>(); // session tokens
            public bool Offline, TokensDead, LoseAnswer;
            public Action BeforeWrite;
            public int Renewals, Writes;
            int _n;

            void Reach() { if (Offline) throw new CloudException(CloudProblem.Offline, "no connection"); }

            CloudLogin New(string player) => new CloudLogin { PlayerId = player, IdToken = "id" + ++_n, SessionToken = player + ":" + _n, ExpiresIn = 3600 };

            public async Task<CloudLogin> SignInAsync(SocialIdentity who)
            {
                await Task.Yield();
                Reach();
                if (!Players.TryGetValue(who.ExternalId, out var p)) Players[who.ExternalId] = p = "p" + ++_n;
                TokensDead = false;
                return New(p);
            }

            public async Task<CloudLogin> RenewAsync(string sessionToken)
            {
                await Task.Yield();
                Reach();
                Renewals++;
                if (Ended.Contains(sessionToken)) throw new CloudException(CloudProblem.LoginEnded, "session");
                TokensDead = false;
                return New(sessionToken.Split(':')[0]);
            }

            void Check(CloudLogin l) { Reach(); if (TokensDead) throw new CloudException(CloudProblem.LoginEnded, "token"); }

            public async Task<StoredCopy> ReadAsync(CloudLogin l)
            {
                await Task.Yield();
                Check(l);
                return Saved.TryGetValue(l.PlayerId, out var s) ? new StoredCopy { Copy = s.Copy, Lock = s.Lock } : null;
            }

            public async Task<string> WriteAsync(CloudLogin l, CloudCopy copy, string writeLock)
            {
                await Task.Yield();
                Check(l);
                var before = BeforeWrite;
                BeforeWrite = null;
                before?.Invoke();
                if (Saved.TryGetValue(l.PlayerId, out var s) && writeLock != null && s.Lock != writeLock) throw new CloudException(CloudProblem.Conflict, "lock");
                Writes++;
                Saved[l.PlayerId] = new StoredCopy { Copy = copy, Lock = "lock" + ++_n };
                if (LoseAnswer) { LoseAnswer = false; throw new CloudException(CloudProblem.Offline, "timed out"); }
                return "lock" + _n;
            }

            public async Task DeleteAsync(CloudLogin l)
            {
                await Task.Yield();
                Check(l);
                Saved.Remove(l.PlayerId);
                foreach (var k in new List<string>(Players.Keys)) if (Players[k] == l.PlayerId) Players.Remove(k);
            }

            /// <summary>Another phone saves this.</summary>
            public void SaveFromElsewhere(string player, string save, int format = 1) =>
                Saved[player] = new StoredCopy { Copy = new CloudCopy { Format = format, SavedAt = 500, Save = save }, Lock = "other" + ++_n };
        }

        /// <summary>A phone whose save is "name/matches/opened": the last part is bookkeeping no player would miss.</summary>
        sealed class Phone : IPhoneProfile
        {
            public string Save = "new/0/0";
            public bool Fighting;
            public AccountRecord Kept = new AccountRecord();
            public string Read() => Save;
            public bool CanReplace => !Fighting;
            public ProgressSummary Summarise(string s)
            {
                var p = (s ?? "").Split('/');
                if (p.Length != 3) return null;
                int m = int.Parse(p[1]);
                return new ProgressSummary { Name = p[0], Matches = m, Played = m > 0, Mark = p[0] + m };
            }
            public bool Replace(string s) { Save = s; return true; }
            public void StartFresh() => Save = "new/0/0";
            public void Remember(AccountRecord r) => Kept = r;
        }

        Cloud _cloud;
        Phone _phone;
        long _time;
        PlayerAccount _account;

        static ISocialSignIn Facebook(string id = "fb-sam", string name = "Sam") => new FakeSocialSignIn(IdentityProvider.Facebook, id, name);
        PlayerAccount On(Phone phone) => new PlayerAccount(_cloud, phone, phone.Kept, 1, () => _time);
        string CloudSave => _cloud.Saved[_account.Record.PlayerId].Copy.Save;

        [SetUp]
        public void Setup()
        {
            _cloud = new Cloud();
            _phone = new Phone();
            _time = 1000;
            _account = On(_phone);
        }

        [Test]
        public async Task A_guests_progress_moves_into_a_new_account()
        {
            _phone.Save = "sam/12/0";
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Saved));
            Assert.That(CloudSave, Is.EqualTo("sam/12/0"));
            Assert.That(_phone.Save, Is.EqualTo("sam/12/0"), "the phone keeps what it had");
            Assert.That(_account.LoggedIn, Is.True);
            Assert.That(_account.Record.Name, Is.EqualTo("Sam"));
            Assert.That(_account.Unsaved, Is.False);
        }

        [Test]
        public async Task Logging_in_on_a_new_phone_brings_the_progress_back()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var newPhone = new Phone();
            Assert.That(await On(newPhone).LoginAsync(Facebook()), Is.EqualTo(AccountResult.Loaded));
            Assert.That(newPhone.Save, Is.EqualTo("sam/12/0"));
        }

        [Test]
        public async Task Two_different_saves_are_the_players_choice([Values] bool keepPhone)
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var other = new Phone { Save = "guest/3/0" };
            var there = On(other);
            Assert.That(await there.LoginAsync(Facebook()), Is.EqualTo(AccountResult.NeedsChoice));
            Assert.That(there.Choice.Phone.Name, Is.EqualTo("guest"));
            Assert.That(there.Choice.Account.Name, Is.EqualTo("sam"));
            Assert.That(there.Choice.Account.SavedAt, Is.EqualTo(1000));
            Assert.That((other.Save, CloudSave), Is.EqualTo(("guest/3/0", "sam/12/0")), "nothing changes before the choice");

            Assert.That(await there.ChooseAsync(keepPhone), Is.EqualTo(keepPhone ? AccountResult.Saved : AccountResult.Loaded));
            string kept = keepPhone ? "guest/3/0" : "sam/12/0";
            Assert.That((other.Save, CloudSave), Is.EqualTo((kept, kept)));
            Assert.That(there.Choice, Is.Null);
            Assert.That(await there.SyncAsync(), Is.EqualTo(AccountResult.Done));
        }

        [Test]
        public async Task Cancelling_the_choice_at_login_leaves_a_guest_and_both_saves()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var other = new Phone { Save = "guest/3/0" };
            var there = On(other);
            await there.LoginAsync(Facebook());
            there.CancelChoice();
            Assert.That(there.LoggedIn, Is.False);
            Assert.That(other.Kept.PlayerId, Is.Empty);
            Assert.That((other.Save, CloudSave), Is.EqualTo(("guest/3/0", "sam/12/0")));
        }

        [Test]
        public async Task Cancelling_facebook_changes_nothing()
        {
            _phone.Save = "sam/12/0";
            Assert.That(await _account.LoginAsync(new FakeSocialSignIn(IdentityProvider.Facebook, "x", "x") { Identity = null }), Is.EqualTo(AccountResult.Cancelled));
            Assert.That(_account.LoggedIn, Is.False);
            Assert.That(_cloud.Players, Is.Empty);
        }

        [Test]
        public async Task Progress_is_saved_after_play_and_loaded_on_the_other_phone()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var tablet = new Phone();
            var onTablet = On(tablet);
            await onTablet.LoginAsync(Facebook());

            _phone.Save = "sam/13/0";
            Assert.That(_account.Unsaved, Is.True);
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
            Assert.That(await onTablet.SyncAsync(), Is.EqualTo(AccountResult.Loaded));
            Assert.That(tablet.Save, Is.EqualTo("sam/13/0"));
            int writes = _cloud.Writes;
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Done));
            Assert.That(_cloud.Writes, Is.EqualTo(writes), "nothing new, nothing sent");
        }

        [Test]
        public async Task Only_opening_the_game_on_the_other_phone_asks_nothing()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var tablet = new Phone();
            var onTablet = On(tablet);
            await onTablet.LoginAsync(Facebook());
            _phone.Save = "sam/13/0";
            await _account.SyncAsync();
            tablet.Save = "sam/12/7"; // opened, not played
            Assert.That(await onTablet.SyncAsync(), Is.EqualTo(AccountResult.Loaded));
            Assert.That(tablet.Save, Is.EqualTo("sam/13/0"));
        }

        [Test]
        public async Task Playing_on_both_phones_offline_asks_which_to_keep()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            var tablet = new Phone();
            var onTablet = On(tablet);
            await onTablet.LoginAsync(Facebook());
            _phone.Save = "sam/13/0";
            tablet.Save = "sam/20/0";
            await _account.SyncAsync();
            Assert.That(await onTablet.SyncAsync(), Is.EqualTo(AccountResult.NeedsChoice));
            onTablet.CancelChoice();
            Assert.That(onTablet.LoggedIn, Is.True, "putting it off does not log out");
            Assert.That((tablet.Save, CloudSave), Is.EqualTo(("sam/20/0", "sam/13/0")));
        }

        [Test]
        public async Task Another_phone_saving_at_the_same_moment_is_not_overwritten()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            string player = _account.Record.PlayerId;
            _phone.Save = "sam/13/0";
            _cloud.BeforeWrite = () => _cloud.SaveFromElsewhere(player, "sam/30/0");
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.NeedsChoice));
            Assert.That(CloudSave, Is.EqualTo("sam/30/0"));

            _cloud.BeforeWrite = () => _cloud.SaveFromElsewhere(player, "sam/31/0"); // and again while choosing
            Assert.That(await _account.ChooseAsync(true), Is.EqualTo(AccountResult.NeedsChoice));
            Assert.That(CloudSave, Is.EqualTo("sam/31/0"));
        }

        [Test]
        public async Task A_save_whose_answer_got_lost_is_known_again()
        {
            _phone.Save = "sam/12/0";
            _cloud.LoseAnswer = true;
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Offline));
            Assert.That(CloudSave, Is.EqualTo("sam/12/0"), "it did arrive");
            _account = On(_phone);
            _phone.Save = "sam/13/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved), "no question about the player's own copy");
            _phone.Save = "sam/14/0";
            _cloud.LoseAnswer = true;
            await _account.SyncAsync();
            _phone.Save = "sam/15/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
            Assert.That(CloudSave, Is.EqualTo("sam/15/0"));
        }

        [Test]
        public async Task Without_a_connection_nothing_is_lost()
        {
            _cloud.Offline = true;
            _phone.Save = "sam/12/0";
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Offline));
            Assert.That(_account.LoggedIn, Is.False);
            _cloud.Offline = false;
            await _account.LoginAsync(Facebook());

            _cloud.Offline = true;
            _phone.Save = "sam/13/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Offline));
            Assert.That(await _account.LogoutAsync(), Is.EqualTo(AccountResult.Offline));
            Assert.That(await _account.DeleteAsync(), Is.EqualTo(AccountResult.Offline));
            Assert.That(_account.LoggedIn, Is.True);
            Assert.That(_phone.Save, Is.EqualTo("sam/13/0"));
            _cloud.Offline = false;
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
        }

        [Test]
        public async Task Logging_out_saves_and_the_next_player_starts_new()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            _phone.Save = "sam/13/0";
            Assert.That(await _account.LogoutAsync(), Is.EqualTo(AccountResult.Done));
            Assert.That(_phone.Save, Is.EqualTo("new/0/0"));
            Assert.That(_phone.Kept.SessionToken, Is.Empty);

            // A brother's account on the same phone gets nothing of Sam's
            Assert.That(await _account.LoginAsync(Facebook("fb-max", "Max")), Is.EqualTo(AccountResult.Saved));
            Assert.That(CloudSave, Is.EqualTo("new/0/0"));
            await _account.LogoutAsync();
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Loaded));
            Assert.That(_phone.Save, Is.EqualTo("sam/13/0"));
        }

        [Test]
        public async Task The_login_lasts_and_renews_itself()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            _account = On(_phone); // the game was closed
            _phone.Save = "sam/13/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
            Assert.That(_cloud.Renewals, Is.EqualTo(1));
            _time += 3600;
            _phone.Save = "sam/14/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
            Assert.That(_cloud.Renewals, Is.EqualTo(2));
            _cloud.TokensDead = true; // refused before its time
            _phone.Save = "sam/15/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Saved));
            Assert.That(_cloud.Renewals, Is.EqualTo(3));
        }

        [Test]
        public async Task A_login_that_ended_keeps_the_progress_until_the_player_is_back()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            _account = On(_phone);
            _cloud.Ended.Add(_phone.Kept.SessionToken);
            _phone.Save = "sam/13/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.LoginEnded));
            Assert.That(await _account.LogoutAsync(), Is.EqualTo(AccountResult.LoginEnded), "13 would be lost");
            Assert.That(await _account.DeleteAsync(), Is.EqualTo(AccountResult.LoginEnded));
            Assert.That(await _account.LoginAsync(Facebook("fb-max", "Max")), Is.EqualTo(AccountResult.OtherAccount));
            Assert.That(_phone.Save, Is.EqualTo("sam/13/0"));
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Saved));
            Assert.That(CloudSave, Is.EqualTo("sam/13/0"));
        }

        [Test]
        public async Task A_newer_games_save_is_left_alone()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            _cloud.SaveFromElsewhere(_account.Record.PlayerId, "sam/40/0", format: 2);
            _phone.Save = "sam/13/0";
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.UpdateNeeded));
            Assert.That((_phone.Save, CloudSave), Is.EqualTo(("sam/13/0", "sam/40/0")));
        }

        [Test]
        public async Task Nothing_is_swapped_in_a_fight()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            _cloud.SaveFromElsewhere(_account.Record.PlayerId, "sam/40/0");
            _phone.Fighting = true;
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Later));
            Assert.That(await _account.LogoutAsync(), Is.EqualTo(AccountResult.Later));
            Assert.That(_phone.Save, Is.EqualTo("sam/12/0"));
            _phone.Fighting = false;
            Assert.That(await _account.SyncAsync(), Is.EqualTo(AccountResult.Loaded));
        }

        [Test]
        public async Task Deleting_removes_the_account_its_save_and_the_phones()
        {
            _phone.Save = "sam/12/0";
            await _account.LoginAsync(Facebook());
            Assert.That(await _account.DeleteAsync(), Is.EqualTo(AccountResult.Done));
            Assert.That(_cloud.Players, Is.Empty);
            Assert.That(_cloud.Saved, Is.Empty);
            Assert.That(_phone.Save, Is.EqualTo("new/0/0"));
            Assert.That(_account.LoggedIn, Is.False);
        }

        [Test]
        public async Task A_second_tap_while_working_does_nothing()
        {
            _phone.Save = "sam/12/0";
            var first = _account.LoginAsync(Facebook());
            Assert.That(await _account.LoginAsync(Facebook()), Is.EqualTo(AccountResult.Later));
            Assert.That(await first, Is.EqualTo(AccountResult.Saved));
            Assert.That(_cloud.Players.Count, Is.EqualTo(1));
        }

        /// <summary>Two phones, thousands of random plays, syncs, dropped connections and restarts: a match played is only ever
        /// missing from the account and both phones when the player chose the other save.</summary>
        [Test]
        public async Task Two_phones_never_lose_a_match_unless_the_player_chose_so([Range(1, 20)] int seed)
        {
            var rnd = new Random(seed);
            var phones = new[] { new Phone { Save = "sam/1/0" }, new Phone() };
            var on = new[] { On(phones[0]), On(phones[1]) };
            await on[0].LoginAsync(Facebook());
            await on[1].LoginAsync(Facebook());
            string player = on[0].Record.PlayerId;
            int best = 1; // the most matches on any save the player still wants
            for (int step = 0; step < 300; step++)
            {
                int i = rnd.Next(2);
                _cloud.Offline = rnd.Next(5) == 0;
                _cloud.LoseAnswer = rnd.Next(6) == 0;
                switch (rnd.Next(5))
                {
                    case 0:
                        int m = phones[i].Summarise(phones[i].Save).Matches + 1;
                        phones[i].Save = $"sam/{m}/0";
                        best = Math.Max(best, m);
                        break;
                    case 1: phones[i].Save = phones[i].Save.Substring(0, phones[i].Save.LastIndexOf('/')) + "/" + rnd.Next(100); break;
                    case 2: on[i] = On(phones[i]); break;
                    default:
                        if (await on[i].SyncAsync() == AccountResult.NeedsChoice)
                        {
                            // Always keeps the longer one
                            bool phone = on[i].Choice.Phone.Matches >= on[i].Choice.Account.Matches;
                            await on[i].ChooseAsync(phone);
                        }
                        break;
                }
                int most = Math.Max(_phone.Summarise(_cloud.Saved[player].Copy.Save).Matches,
                    Math.Max(phones[0].Summarise(phones[0].Save).Matches, phones[1].Summarise(phones[1].Save).Matches));
                Assert.That(most, Is.EqualTo(best), "step " + step);
            }
        }
    }
}
