using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IronClash.Core.Social;

namespace IronClash.Core.Services
{
    /// <summary>Identity returned by a social sign-in SDK (Google Play Games or Facebook).</summary>
    public sealed class SocialIdentity
    {
        public IdentityProvider Provider;
        public string ExternalId;
        public string DisplayName;
        /// <summary>Token the backend verifies with Google or Facebook. Never trusted on its own by the client.</summary>
        public string AccessToken;
    }

    /// <summary>
    /// One social network the player can connect. Live versions wrap the Google Play Games and Facebook
    /// SDKs; the local version returns fixed test data so the flow can be built without any account.
    /// </summary>
    public interface ISocialSignIn
    {
        IdentityProvider Provider { get; }
        bool IsAvailable { get; }
        Task<SocialIdentity> SignInAsync();
        /// <summary>Friends on that network who also play IRON CLASH and agreed to share it.</summary>
        Task<IReadOnlyList<FriendImport.ExternalFriend>> GetFriendsWhoPlayAsync();
    }

    public sealed class LinkOutcome
    {
        public LinkResult Result;
        public string ConflictingPlayerId;
        public SocialIdentity Identity;
    }

    public interface IAuthService
    {
        string PlayerId { get; }
        bool IsSignedIn { get; }
        Task<string> SignInAnonymouslyAsync();
        /// <summary>Signs in with a social identity, creating or restoring the account it belongs to.</summary>
        Task<string> SignInWithAsync(ISocialSignIn social);
        Task<LinkOutcome> LinkAsync(ISocialSignIn social);
        Task ResolveConflictAsync(LinkOutcome conflict, bool keepCurrentAccount);
        Task<UnlinkResult> UnlinkAsync(IdentityProvider provider);
        IReadOnlyDictionary<IdentityProvider, string> LinkedIdentities { get; }
    }

    public sealed class FriendView
    {
        public string PlayerId;
        public PlayerTag Tag;
        public Presence Presence;
        public int Level;
    }

    public interface IFriendsService
    {
        Task<IReadOnlyList<FriendView>> GetFriendsAsync();
        Task<IReadOnlyList<FriendRequest>> GetIncomingAsync();
        Task<IReadOnlyList<FriendRequest>> GetOutgoingAsync();
        Task<FriendResult> SendRequestByTagAsync(PlayerTag tag);
        Task<FriendResult> SendRequestAsync(string playerId, FriendSource source);
        Task<FriendResult> AcceptAsync(string requestId);
        Task<FriendResult> DeclineAsync(string requestId);
        Task<FriendResult> CancelAsync(string requestId);
        Task<FriendResult> RemoveAsync(string friendId);
        Task<FriendResult> BlockAsync(string playerId);
        Task<FriendResult> UnblockAsync(string playerId);
        Task SetRequestPolicyAsync(RequestPolicy policy);
        Task<IReadOnlyList<FriendSuggestion>> GetSuggestionsAsync(ISocialSignIn social);
    }

    /// <summary>
    /// In-process stand-in for the backend (accounts, profiles, friends). Used in the editor, in tests
    /// and in offline builds until the live services are configured.
    /// </summary>
    public sealed class LocalBackend
    {
        public readonly AccountRegistry Accounts = new AccountRegistry();
        public readonly FriendGraph Friends = new FriendGraph();
        readonly Random _random = new Random(1234);
        public Func<long> Clock = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public string CreatePlayer(string name)
        {
            string id = Accounts.CreateAnonymous();
            PlayerTag tag;
            do { tag = new PlayerTag(name, _random.Next(0, 10000)); } while (Friends.FindByTag(tag) != null);
            Friends.AddPlayer(new PlayerProfile { PlayerId = id, Tag = tag, Presence = Presence.Online });
            return id;
        }
    }

    public sealed class LocalAuthService : IAuthService
    {
        readonly LocalBackend _backend;
        readonly string _defaultName;
        public string PlayerId { get; private set; }
        public bool IsSignedIn => PlayerId != null;

        public LocalAuthService(LocalBackend backend, string defaultName = "Pilot")
        {
            _backend = backend;
            _defaultName = defaultName;
        }

        public IReadOnlyDictionary<IdentityProvider, string> LinkedIdentities =>
            PlayerId == null ? new Dictionary<IdentityProvider, string>() : _backend.Accounts.IdentitiesOf(PlayerId);

        public Task<string> SignInAnonymouslyAsync()
        {
            PlayerId ??= _backend.CreatePlayer(_defaultName);
            return Task.FromResult(PlayerId);
        }

        public async Task<string> SignInWithAsync(ISocialSignIn social)
        {
            var identity = await social.SignInAsync();
            var existing = _backend.Accounts.FindByIdentity(identity.Provider, identity.ExternalId);
            if (existing != null)
            {
                PlayerId = existing;
                return PlayerId;
            }
            PlayerId = _backend.CreatePlayer(SafeName(identity.DisplayName));
            _backend.Accounts.Link(PlayerId, identity.Provider, identity.ExternalId, out _);
            return PlayerId;
        }

        public async Task<LinkOutcome> LinkAsync(ISocialSignIn social)
        {
            if (PlayerId == null) throw new InvalidOperationException("Sign in first");
            var identity = await social.SignInAsync();
            var result = _backend.Accounts.Link(PlayerId, identity.Provider, identity.ExternalId, out var other);
            return new LinkOutcome { Result = result, ConflictingPlayerId = other, Identity = identity };
        }

        public Task ResolveConflictAsync(LinkOutcome conflict, bool keepCurrentAccount)
        {
            if (conflict?.Result != LinkResult.Conflict) throw new ArgumentException("Not a conflict");
            string keep = keepCurrentAccount ? PlayerId : conflict.ConflictingPlayerId;
            string other = keepCurrentAccount ? conflict.ConflictingPlayerId : PlayerId;
            _backend.Accounts.ResolveConflict(conflict.Identity.Provider, conflict.Identity.ExternalId, keep, other);
            PlayerId = keep;
            return Task.CompletedTask;
        }

        public Task<UnlinkResult> UnlinkAsync(IdentityProvider provider) =>
            Task.FromResult(_backend.Accounts.Unlink(PlayerId, provider));

        static string SafeName(string displayName)
        {
            var chars = (displayName ?? "").Where(c => char.IsLetterOrDigit(c) && c < 128).Take(PlayerTag.MaxNameLength).ToArray();
            var name = new string(chars);
            return PlayerTag.IsValidName(name) ? name : "Pilot";
        }
    }

    public sealed class LocalFriendsService : IFriendsService
    {
        readonly LocalBackend _backend;
        readonly IAuthService _auth;

        public LocalFriendsService(LocalBackend backend, IAuthService auth)
        {
            _backend = backend;
            _auth = auth;
        }

        string Me => _auth.PlayerId ?? throw new InvalidOperationException("Sign in first");
        FriendGraph G => _backend.Friends;
        long Now => _backend.Clock();

        public Task<IReadOnlyList<FriendView>> GetFriendsAsync()
        {
            IReadOnlyList<FriendView> list = G.FriendsOf(Me)
                .Select(id => G.Get(id))
                .Select(p => new FriendView { PlayerId = p.PlayerId, Tag = p.Tag, Presence = p.Presence, Level = p.Level })
                .OrderByDescending(f => f.Presence != Presence.Offline)
                .ThenBy(f => f.Tag.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return Task.FromResult(list);
        }

        public Task<IReadOnlyList<FriendRequest>> GetIncomingAsync() => Task.FromResult((IReadOnlyList<FriendRequest>)G.Incoming(Me).ToList());
        public Task<IReadOnlyList<FriendRequest>> GetOutgoingAsync() => Task.FromResult((IReadOnlyList<FriendRequest>)G.Outgoing(Me).ToList());

        public Task<FriendResult> SendRequestByTagAsync(PlayerTag tag)
        {
            var target = G.FindByTag(tag);
            return Task.FromResult(target == null ? FriendResult.NotFound : G.SendRequest(Me, target.PlayerId, FriendSource.PlayerTag, Now));
        }

        public Task<FriendResult> SendRequestAsync(string playerId, FriendSource source) => Task.FromResult(G.SendRequest(Me, playerId, source, Now));
        public Task<FriendResult> AcceptAsync(string requestId) => Task.FromResult(G.Accept(Me, requestId));
        public Task<FriendResult> DeclineAsync(string requestId) => Task.FromResult(G.Decline(Me, requestId));
        public Task<FriendResult> CancelAsync(string requestId) => Task.FromResult(G.Cancel(Me, requestId));
        public Task<FriendResult> RemoveAsync(string friendId) => Task.FromResult(G.Remove(Me, friendId));
        public Task<FriendResult> BlockAsync(string playerId) => Task.FromResult(G.Block(Me, playerId));
        public Task<FriendResult> UnblockAsync(string playerId) => Task.FromResult(G.Unblock(Me, playerId));

        public Task SetRequestPolicyAsync(RequestPolicy policy)
        {
            G.Get(Me).RequestPolicy = policy;
            return Task.CompletedTask;
        }

        public async Task<IReadOnlyList<FriendSuggestion>> GetSuggestionsAsync(ISocialSignIn social)
        {
            if (!_backend.Accounts.IdentitiesOf(Me).ContainsKey(social.Provider)) return Array.Empty<FriendSuggestion>();
            var external = await social.GetFriendsWhoPlayAsync();
            return FriendImport.Suggestions(Me, social.Provider, external, _backend.Accounts, G);
        }
    }

    /// <summary>Test double for Google Play Games or Facebook sign-in.</summary>
    public sealed class FakeSocialSignIn : ISocialSignIn
    {
        public IdentityProvider Provider { get; }
        public bool IsAvailable => true;
        public SocialIdentity Identity;
        public List<FriendImport.ExternalFriend> Friends = new List<FriendImport.ExternalFriend>();

        public FakeSocialSignIn(IdentityProvider provider, string externalId, string displayName)
        {
            Provider = provider;
            Identity = new SocialIdentity { Provider = provider, ExternalId = externalId, DisplayName = displayName, AccessToken = "local-test" };
        }

        public Task<SocialIdentity> SignInAsync() => Task.FromResult(Identity);
        public Task<IReadOnlyList<FriendImport.ExternalFriend>> GetFriendsWhoPlayAsync() =>
            Task.FromResult((IReadOnlyList<FriendImport.ExternalFriend>)Friends);
    }
}
