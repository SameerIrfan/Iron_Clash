using System;
using System.Collections.Generic;
using System.Linq;

namespace IronClash.Core.Social
{
    /// <summary>
    /// Friendship rules: requests, acceptance, blocking, privacy and limits. Pure logic with in-memory
    /// storage. The local stand-in service uses it directly; the live service (UGS Friends) enforces
    /// the same rules, and these tests document the behaviour we expect from it.
    /// </summary>
    public sealed class FriendGraph
    {
        public const int MaxFriends = 200;
        public const int MaxPendingOutgoing = 50;

        readonly Dictionary<string, PlayerProfile> _players = new Dictionary<string, PlayerProfile>();
        readonly Dictionary<string, HashSet<string>> _friends = new Dictionary<string, HashSet<string>>();
        readonly Dictionary<string, HashSet<string>> _blocked = new Dictionary<string, HashSet<string>>();
        readonly List<FriendRequest> _requests = new List<FriendRequest>();
        int _nextRequestId = 1;

        public void AddPlayer(PlayerProfile p)
        {
            _players[p.PlayerId] = p;
            if (!_friends.ContainsKey(p.PlayerId)) _friends[p.PlayerId] = new HashSet<string>();
            if (!_blocked.ContainsKey(p.PlayerId)) _blocked[p.PlayerId] = new HashSet<string>();
        }

        public PlayerProfile Get(string playerId) => _players.TryGetValue(playerId, out var p) ? p : null;

        public PlayerProfile FindByTag(PlayerTag tag) => _players.Values.FirstOrDefault(p => p.Tag.Equals(tag));

        public IReadOnlyCollection<string> FriendsOf(string playerId) =>
            _friends.TryGetValue(playerId, out var f) ? (IReadOnlyCollection<string>)f : Array.Empty<string>();

        public bool AreFriends(string a, string b) => _friends.TryGetValue(a, out var f) && f.Contains(b);

        public bool HasBlocked(string blocker, string target) => _blocked.TryGetValue(blocker, out var b) && b.Contains(target);

        public IEnumerable<FriendRequest> Incoming(string playerId) => _requests.Where(r => r.ToPlayerId == playerId);
        public IEnumerable<FriendRequest> Outgoing(string playerId) => _requests.Where(r => r.FromPlayerId == playerId);

        public FriendResult SendRequest(string from, string to, FriendSource source, long nowUnix)
        {
            if (from == to) return FriendResult.CannotAddSelf;
            var target = Get(to);
            if (Get(from) == null || target == null) return FriendResult.NotFound;
            if (AreFriends(from, to)) return FriendResult.AlreadyFriends;
            if (HasBlocked(from, to) || HasBlocked(to, from)) return FriendResult.NotAllowed;

            // A request already waiting the other way means both want it: become friends now.
            var reverse = _requests.FirstOrDefault(r => r.FromPlayerId == to && r.ToPlayerId == from);
            if (reverse != null)
            {
                if (FriendsOf(from).Count >= MaxFriends || FriendsOf(to).Count >= MaxFriends) return FriendResult.LimitReached;
                _requests.Remove(reverse);
                Link(from, to);
                return FriendResult.BecameFriends;
            }

            if (_requests.Any(r => r.FromPlayerId == from && r.ToPlayerId == to)) return FriendResult.AlreadyPending;
            if (!PolicyAllows(target, from, source)) return FriendResult.NotAllowed;
            if (FriendsOf(from).Count >= MaxFriends || FriendsOf(to).Count >= MaxFriends) return FriendResult.LimitReached;
            if (Outgoing(from).Count() >= MaxPendingOutgoing) return FriendResult.LimitReached;

            _requests.Add(new FriendRequest
            {
                Id = "fr" + _nextRequestId++, FromPlayerId = from, ToPlayerId = to, CreatedUnix = nowUnix, Source = source
            });
            return FriendResult.Ok;
        }

        bool PolicyAllows(PlayerProfile target, string from, FriendSource source)
        {
            switch (target.RequestPolicy)
            {
                case RequestPolicy.Everyone:
                    return true;
                case RequestPolicy.FriendsOfFriends:
                    // Being friends on Facebook or Play Games already is a real-world connection, so it counts.
                    if (source == FriendSource.Facebook || source == FriendSource.GooglePlayGames) return true;
                    return FriendsOf(target.PlayerId).Any(mutual => AreFriends(mutual, from));
                default:
                    return false;
            }
        }

        public FriendResult Accept(string playerId, string requestId)
        {
            var req = _requests.FirstOrDefault(r => r.Id == requestId && r.ToPlayerId == playerId);
            if (req == null) return FriendResult.NotFound;
            if (FriendsOf(req.FromPlayerId).Count >= MaxFriends || FriendsOf(playerId).Count >= MaxFriends) return FriendResult.LimitReached;
            _requests.Remove(req);
            Link(req.FromPlayerId, playerId);
            return FriendResult.Ok;
        }

        public FriendResult Decline(string playerId, string requestId)
        {
            int removed = _requests.RemoveAll(r => r.Id == requestId && r.ToPlayerId == playerId);
            return removed > 0 ? FriendResult.Ok : FriendResult.NotFound;
        }

        public FriendResult Cancel(string playerId, string requestId)
        {
            int removed = _requests.RemoveAll(r => r.Id == requestId && r.FromPlayerId == playerId);
            return removed > 0 ? FriendResult.Ok : FriendResult.NotFound;
        }

        public FriendResult Remove(string playerId, string friendId)
        {
            if (!AreFriends(playerId, friendId)) return FriendResult.NotFound;
            _friends[playerId].Remove(friendId);
            _friends[friendId].Remove(playerId);
            return FriendResult.Ok;
        }

        /// <summary>Blocking ends any friendship and pending requests between the two, both ways.</summary>
        public FriendResult Block(string playerId, string targetId)
        {
            if (playerId == targetId) return FriendResult.CannotAddSelf;
            if (Get(targetId) == null) return FriendResult.NotFound;
            _blocked[playerId].Add(targetId);
            if (AreFriends(playerId, targetId)) Remove(playerId, targetId);
            _requests.RemoveAll(r => (r.FromPlayerId == playerId && r.ToPlayerId == targetId) ||
                                     (r.FromPlayerId == targetId && r.ToPlayerId == playerId));
            return FriendResult.Ok;
        }

        public FriendResult Unblock(string playerId, string targetId) =>
            _blocked.TryGetValue(playerId, out var b) && b.Remove(targetId) ? FriendResult.Ok : FriendResult.NotFound;

        void Link(string a, string b)
        {
            _friends[a].Add(b);
            _friends[b].Add(a);
        }
    }
}
