using System.Linq;
using System.Threading.Tasks;
using IronClash.Core.Numerics;
using IronClash.Core.Services;
using IronClash.Core.Social;
using NUnit.Framework;

namespace IronClash.Core.Tests
{
    [TestFixture]
    public class PlayerTagTests
    {
        [TestCase("Iron_Duke#0042", true)]
        [TestCase("abc#1234", true)]
        [TestCase("ab#1234", false)]
        [TestCase("NoHash1234", false)]
        [TestCase("Bad Name#1234", false)]
        [TestCase("Name#12", false)]
        [TestCase("Name#12345", false)]
        [TestCase("ThisNameIsWayTooLong#1234", false)]
        public void Parse(string text, bool ok) => Assert.That(PlayerTag.TryParse(text, out _), Is.EqualTo(ok));

        [Test]
        public void Tags_compare_without_case()
        {
            PlayerTag.TryParse("Iron_Duke#0042", out var a);
            PlayerTag.TryParse("iron_duke#0042", out var b);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a.ToString(), Is.EqualTo("Iron_Duke#0042"));
        }
    }

    [TestFixture]
    public class RoomCodeTests
    {
        [Test]
        public void Generated_codes_are_valid_and_avoid_confusing_characters()
        {
            var rng = new DetRandom(5);
            for (int i = 0; i < 500; i++)
            {
                string code = RoomCode.Generate(ref rng);
                Assert.That(RoomCode.IsValid(code), code);
                Assert.That(code.IndexOfAny(new[] { 'I', 'O', '0', '1' }), Is.EqualTo(-1));
            }
        }

        [Test]
        public void Typed_codes_are_normalised()
        {
            Assert.That(RoomCode.IsValid(" ab3-k9x "), Is.True, "spaces, dash and lower case are cleaned up");
            Assert.That(RoomCode.IsValid("ab3-k9xz"), Is.False, "7 characters");
            Assert.That(RoomCode.IsValid("ab1k9x"), Is.False, "contains 1");
        }
    }

    [TestFixture]
    public class FriendGraphTests
    {
        FriendGraph _g;

        [SetUp]
        public void SetUp()
        {
            _g = new FriendGraph();
            foreach (var (id, name) in new[] { ("a", "Alpha"), ("b", "Bravo"), ("c", "Charlie"), ("d", "Delta") })
                _g.AddPlayer(new PlayerProfile { PlayerId = id, Tag = new PlayerTag(name, 1) });
        }

        string Req(string from, string to) => _g.Outgoing(from).Single(r => r.ToPlayerId == to).Id;

        [Test]
        public void Request_then_accept_makes_friends_both_ways()
        {
            Assert.That(_g.SendRequest("a", "b", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.Ok));
            Assert.That(_g.Accept("b", Req("a", "b")), Is.EqualTo(FriendResult.Ok));
            Assert.That(_g.AreFriends("a", "b") && _g.AreFriends("b", "a"));
            Assert.That(_g.Incoming("b"), Is.Empty);
        }

        [Test]
        public void Only_the_recipient_can_accept()
        {
            _g.SendRequest("a", "b", FriendSource.PlayerTag, 0);
            Assert.That(_g.Accept("a", Req("a", "b")), Is.EqualTo(FriendResult.NotFound));
        }

        [Test]
        public void Requests_both_ways_become_friends_immediately()
        {
            _g.SendRequest("a", "b", FriendSource.PlayerTag, 0);
            Assert.That(_g.SendRequest("b", "a", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.BecameFriends));
            Assert.That(_g.AreFriends("a", "b"));
        }

        [Test]
        public void Duplicate_and_self_requests_are_refused()
        {
            _g.SendRequest("a", "b", FriendSource.PlayerTag, 0);
            Assert.That(_g.SendRequest("a", "b", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.AlreadyPending));
            Assert.That(_g.SendRequest("a", "a", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.CannotAddSelf));
        }

        [Test]
        public void Decline_and_cancel_remove_the_request()
        {
            _g.SendRequest("a", "b", FriendSource.PlayerTag, 0);
            Assert.That(_g.Decline("b", Req("a", "b")), Is.EqualTo(FriendResult.Ok));
            _g.SendRequest("a", "c", FriendSource.PlayerTag, 0);
            Assert.That(_g.Cancel("a", Req("a", "c")), Is.EqualTo(FriendResult.Ok));
            Assert.That(_g.Outgoing("a"), Is.Empty);
        }

        [Test]
        public void Blocking_ends_friendship_and_stops_requests_both_ways()
        {
            _g.SendRequest("a", "b", FriendSource.PlayerTag, 0);
            _g.Accept("b", Req("a", "b"));
            _g.Block("b", "a");
            Assert.That(_g.AreFriends("a", "b"), Is.False);
            Assert.That(_g.SendRequest("a", "b", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.NotAllowed));
            Assert.That(_g.SendRequest("b", "a", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.NotAllowed));
            _g.Unblock("b", "a");
            Assert.That(_g.SendRequest("a", "b", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.Ok));
        }

        [Test]
        public void Nobody_policy_refuses_all_requests()
        {
            _g.Get("b").RequestPolicy = RequestPolicy.Nobody;
            Assert.That(_g.SendRequest("a", "b", FriendSource.Facebook, 0), Is.EqualTo(FriendResult.NotAllowed));
        }

        [Test]
        public void Friends_of_friends_policy_needs_a_mutual_friend_or_a_social_link()
        {
            _g.Get("c").RequestPolicy = RequestPolicy.FriendsOfFriends;
            Assert.That(_g.SendRequest("a", "c", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.NotAllowed));
            Assert.That(_g.SendRequest("a", "c", FriendSource.Facebook, 0), Is.EqualTo(FriendResult.Ok));

            // b is friends with both a and d... d -> c needs b to be c's friend.
            _g.SendRequest("b", "c", FriendSource.Facebook, 0);
            _g.Accept("c", Req("b", "c"));
            _g.SendRequest("d", "b", FriendSource.PlayerTag, 0);
            _g.Accept("b", Req("d", "b"));
            Assert.That(_g.SendRequest("d", "c", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.Ok));
        }

        [Test]
        public void Friend_limit_is_enforced()
        {
            var g = new FriendGraph();
            g.AddPlayer(new PlayerProfile { PlayerId = "me", Tag = new PlayerTag("Me_Me", 1) });
            for (int i = 0; i < FriendGraph.MaxFriends; i++)
            {
                string id = "f" + i;
                g.AddPlayer(new PlayerProfile { PlayerId = id, Tag = new PlayerTag("Friend" + i, 1) });
                g.SendRequest(id, "me", FriendSource.PlayerTag, 0);
                g.Accept("me", g.Incoming("me").Single().Id);
            }
            g.AddPlayer(new PlayerProfile { PlayerId = "late", Tag = new PlayerTag("Late", 1) });
            Assert.That(g.SendRequest("late", "me", FriendSource.PlayerTag, 0), Is.EqualTo(FriendResult.LimitReached));
        }
    }

    [TestFixture]
    public class AccountTests
    {
        [Test]
        public void Linking_and_restoring_on_a_new_phone()
        {
            var reg = new AccountRegistry();
            string me = reg.CreateAnonymous();
            Assert.That(reg.Link(me, IdentityProvider.Facebook, "fb-1", out _), Is.EqualTo(LinkResult.Linked));
            Assert.That(reg.Link(me, IdentityProvider.GooglePlayGames, "g-1", out _), Is.EqualTo(LinkResult.Linked));
            Assert.That(reg.FindByIdentity(IdentityProvider.Facebook, "fb-1"), Is.EqualTo(me));
            Assert.That(reg.FindByIdentity(IdentityProvider.GooglePlayGames, "g-1"), Is.EqualTo(me));
        }

        [Test]
        public void Identity_on_another_account_is_a_conflict_until_resolved()
        {
            var reg = new AccountRegistry();
            string old = reg.CreateAnonymous();
            reg.Link(old, IdentityProvider.Facebook, "fb-1", out _);
            string fresh = reg.CreateAnonymous();
            Assert.That(reg.Link(fresh, IdentityProvider.Facebook, "fb-1", out var other), Is.EqualTo(LinkResult.Conflict));
            Assert.That(other, Is.EqualTo(old));

            reg.ResolveConflict(IdentityProvider.Facebook, "fb-1", keepPlayerId: fresh, otherPlayerId: old);
            Assert.That(reg.FindByIdentity(IdentityProvider.Facebook, "fb-1"), Is.EqualTo(fresh));
            Assert.That(reg.IdentitiesOf(old).ContainsKey(IdentityProvider.Facebook), Is.False);
        }

        [Test]
        public void Cannot_unlink_the_only_sign_in_method()
        {
            var reg = new AccountRegistry();
            string me = reg.CreateAnonymous();
            reg.Link(me, IdentityProvider.Facebook, "fb-1", out _);
            Assert.That(reg.Unlink(me, IdentityProvider.Facebook), Is.EqualTo(UnlinkResult.WouldLoseAccess));
            reg.Link(me, IdentityProvider.GooglePlayGames, "g-1", out _);
            Assert.That(reg.Unlink(me, IdentityProvider.Facebook), Is.EqualTo(UnlinkResult.Unlinked));
        }
    }

    [TestFixture]
    public class SocialServiceFlowTests
    {
        [Test]
        public async Task Facebook_friends_who_play_appear_as_suggestions_and_can_be_added()
        {
            var backend = new LocalBackend { Clock = () => 1000 };

            // Sam already plays and has linked Facebook.
            var samAuth = new LocalAuthService(backend, "Sam");
            var samFb = new FakeSocialSignIn(IdentityProvider.Facebook, "fb-sam", "Sam Rivers");
            await samAuth.SignInWithAsync(samFb);

            // Alex installs, plays anonymously, then connects Facebook.
            var alexAuth = new LocalAuthService(backend, "Alex");
            await alexAuth.SignInAnonymouslyAsync();
            var alexFb = new FakeSocialSignIn(IdentityProvider.Facebook, "fb-alex", "Alex Kim");
            alexFb.Friends.Add(new FriendImport.ExternalFriend { ExternalId = "fb-sam", DisplayName = "Sam Rivers" });
            alexFb.Friends.Add(new FriendImport.ExternalFriend { ExternalId = "fb-not-playing", DisplayName = "Pat" });
            var link = await alexAuth.LinkAsync(alexFb);
            Assert.That(link.Result, Is.EqualTo(LinkResult.Linked));

            var alexFriends = new LocalFriendsService(backend, alexAuth);
            var suggestions = await alexFriends.GetSuggestionsAsync(alexFb);
            Assert.That(suggestions.Count, Is.EqualTo(1));
            Assert.That(suggestions[0].ExternalName, Is.EqualTo("Sam Rivers"));

            Assert.That(await alexFriends.SendRequestAsync(suggestions[0].PlayerId, FriendSource.Facebook), Is.EqualTo(FriendResult.Ok));
            var samFriends = new LocalFriendsService(backend, samAuth);
            var incoming = await samFriends.GetIncomingAsync();
            Assert.That(await samFriends.AcceptAsync(incoming.Single().Id), Is.EqualTo(FriendResult.Ok));

            Assert.That((await alexFriends.GetFriendsAsync()).Single().PlayerId, Is.EqualTo(samAuth.PlayerId));
            Assert.That(await alexFriends.GetSuggestionsAsync(alexFb), Is.Empty, "already friends");
        }

        [Test]
        public async Task Add_friend_by_player_tag()
        {
            var backend = new LocalBackend();
            var a = new LocalAuthService(backend, "Alpha");
            var b = new LocalAuthService(backend, "Bravo");
            await a.SignInAnonymouslyAsync();
            await b.SignInAnonymouslyAsync();
            var bTag = backend.Friends.Get(b.PlayerId).Tag;

            var friends = new LocalFriendsService(backend, a);
            Assert.That(await friends.SendRequestByTagAsync(bTag), Is.EqualTo(FriendResult.Ok));
            PlayerTag.TryParse("Nobody#0000", out var missing);
            Assert.That(await friends.SendRequestByTagAsync(missing), Is.EqualTo(FriendResult.NotFound));
        }

        [Test]
        public async Task Signing_in_with_google_on_a_new_phone_restores_the_same_account()
        {
            var backend = new LocalBackend();
            var phone1 = new LocalAuthService(backend, "Alpha");
            await phone1.SignInAnonymouslyAsync();
            var google = new FakeSocialSignIn(IdentityProvider.GooglePlayGames, "g-123", "Alpha");
            await phone1.LinkAsync(google);

            var phone2 = new LocalAuthService(backend, "Alpha");
            await phone2.SignInWithAsync(google);
            Assert.That(phone2.PlayerId, Is.EqualTo(phone1.PlayerId));
        }
    }
}
