using System;
using System.Collections.Generic;
using System.Linq;

namespace IronClash.Core.Social
{
    public enum LinkResult
    {
        Linked,
        AlreadyLinkedHere,
        /// <summary>This Google or Facebook identity already belongs to a different IRON CLASH account.</summary>
        Conflict,
        /// <summary>The account already has a different identity from the same provider.</summary>
        ProviderAlreadyLinked,
        NotFound,
    }

    public enum UnlinkResult { Unlinked, NotLinked, WouldLoseAccess }

    /// <summary>
    /// Maps sign-in identities (Google Play Games, Facebook) to IRON CLASH accounts and enforces the
    /// linking rules from the workflow's Social section. The live version is UGS Authentication; this
    /// registry backs the local stand-in and documents the expected behaviour in tests.
    /// </summary>
    public sealed class AccountRegistry
    {
        readonly Dictionary<string, string> _identityToPlayer = new Dictionary<string, string>();
        readonly Dictionary<string, Dictionary<IdentityProvider, string>> _playerIdentities =
            new Dictionary<string, Dictionary<IdentityProvider, string>>();
        int _next = 1;

        static string Key(IdentityProvider p, string externalId) => p + ":" + externalId;

        /// <summary>Creates a new anonymous account, as happens on first launch.</summary>
        public string CreateAnonymous()
        {
            string id = "p" + (_next++).ToString("000000");
            _playerIdentities[id] = new Dictionary<IdentityProvider, string>();
            return id;
        }

        public bool Exists(string playerId) => _playerIdentities.ContainsKey(playerId);

        /// <summary>Signs in with a social identity. Returns the existing account or null if none is linked.</summary>
        public string FindByIdentity(IdentityProvider provider, string externalId) =>
            _identityToPlayer.TryGetValue(Key(provider, externalId), out var pid) ? pid : null;

        public IReadOnlyDictionary<IdentityProvider, string> IdentitiesOf(string playerId) =>
            _playerIdentities.TryGetValue(playerId, out var ids) ? ids : new Dictionary<IdentityProvider, string>();

        public LinkResult Link(string playerId, IdentityProvider provider, string externalId, out string conflictingPlayerId)
        {
            conflictingPlayerId = null;
            if (provider == IdentityProvider.Anonymous || string.IsNullOrEmpty(externalId)) throw new ArgumentException("Social provider and id required");
            if (!_playerIdentities.TryGetValue(playerId, out var ids)) return LinkResult.NotFound;

            var owner = FindByIdentity(provider, externalId);
            if (owner == playerId) return LinkResult.AlreadyLinkedHere;
            if (owner != null)
            {
                conflictingPlayerId = owner;
                return LinkResult.Conflict;
            }
            if (ids.ContainsKey(provider)) return LinkResult.ProviderAlreadyLinked;

            ids[provider] = externalId;
            _identityToPlayer[Key(provider, externalId)] = playerId;
            return LinkResult.Linked;
        }

        /// <summary>
        /// Resolves a conflict by keeping one account's progress. The identity moves to the kept account;
        /// the other account loses that identity (it is not deleted, so a mistake can be undone by support).
        /// </summary>
        public void ResolveConflict(IdentityProvider provider, string externalId, string keepPlayerId, string otherPlayerId)
        {
            string key = Key(provider, externalId);
            if (_playerIdentities.TryGetValue(otherPlayerId, out var otherIds) && otherIds.TryGetValue(provider, out var ext) && ext == externalId)
                otherIds.Remove(provider);
            if (_playerIdentities.TryGetValue(keepPlayerId, out var keepIds))
            {
                if (keepIds.TryGetValue(provider, out var old)) _identityToPlayer.Remove(Key(provider, old));
                keepIds[provider] = externalId;
                _identityToPlayer[key] = keepPlayerId;
            }
        }

        /// <summary>Unlinking the only sign-in method would leave the account unrecoverable, so it is refused.</summary>
        public UnlinkResult Unlink(string playerId, IdentityProvider provider)
        {
            if (!_playerIdentities.TryGetValue(playerId, out var ids) || !ids.TryGetValue(provider, out var ext)) return UnlinkResult.NotLinked;
            if (ids.Count == 1) return UnlinkResult.WouldLoseAccess;
            ids.Remove(provider);
            _identityToPlayer.Remove(Key(provider, ext));
            return UnlinkResult.Unlinked;
        }
    }

    /// <summary>
    /// Turns a friend list from Facebook or Google Play Games into in-game suggestions: only people who
    /// also play, minus existing friends, pending requests and anyone blocked either way.
    /// </summary>
    public static class FriendImport
    {
        public sealed class ExternalFriend
        {
            public string ExternalId;
            public string DisplayName;
        }

        public static List<FriendSuggestion> Suggestions(
            string playerId, IdentityProvider provider, IEnumerable<ExternalFriend> externalFriends,
            AccountRegistry accounts, FriendGraph graph)
        {
            var source = provider == IdentityProvider.Facebook ? FriendSource.Facebook : FriendSource.GooglePlayGames;
            var pendingOut = new HashSet<string>(graph.Outgoing(playerId).Select(r => r.ToPlayerId));
            var result = new List<FriendSuggestion>();
            var seen = new HashSet<string>();

            foreach (var ef in externalFriends)
            {
                string pid = accounts.FindByIdentity(provider, ef.ExternalId);
                if (pid == null || pid == playerId || !seen.Add(pid)) continue;
                if (graph.AreFriends(playerId, pid) || pendingOut.Contains(pid)) continue;
                if (graph.HasBlocked(playerId, pid) || graph.HasBlocked(pid, playerId)) continue;
                var profile = graph.Get(pid);
                if (profile == null) continue;
                result.Add(new FriendSuggestion { PlayerId = pid, Tag = profile.Tag, Source = source, ExternalName = ef.DisplayName });
            }
            return result;
        }
    }
}
