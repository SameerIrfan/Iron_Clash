using System;
using System.Collections.Generic;
using System.Text;
using IronClash.Core.Numerics;

namespace IronClash.Core.Social
{
    public enum IdentityProvider { Anonymous, GooglePlayGames, Facebook }

    public enum Presence { Offline, Online, InGarage, InMatch }

    /// <summary>Who may send this player a friend request.</summary>
    public enum RequestPolicy { Everyone, FriendsOfFriends, Nobody }

    /// <summary>Where a friend suggestion came from.</summary>
    public enum FriendSource { PlayerTag, RecentOpponent, Facebook, GooglePlayGames, InviteCode }

    [Serializable]
    public sealed class PlayerProfile
    {
        public string PlayerId;
        public PlayerTag Tag;
        public RequestPolicy RequestPolicy = RequestPolicy.Everyone;
        public Presence Presence = Presence.Offline;
        public int Level = 1;
    }

    /// <summary>
    /// Public handle players use to find each other: Name#1234. Names are 3-16 letters, digits or
    /// underscores. Comparison ignores letter case.
    /// </summary>
    [Serializable]
    public struct PlayerTag : IEquatable<PlayerTag>
    {
        public string Name;
        public int Discriminator;

        public const int MinNameLength = 3;
        public const int MaxNameLength = 16;

        public PlayerTag(string name, int discriminator)
        {
            if (!IsValidName(name)) throw new ArgumentException($"Invalid player name '{name}'");
            if (discriminator < 0 || discriminator > 9999) throw new ArgumentOutOfRangeException(nameof(discriminator));
            Name = name;
            Discriminator = discriminator;
        }

        public static bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < MinNameLength || name.Length > MaxNameLength) return false;
            foreach (char c in name)
                if (!(c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            return true;
        }

        public static bool TryParse(string text, out PlayerTag tag)
        {
            tag = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            int hash = text.LastIndexOf('#');
            if (hash <= 0 || hash == text.Length - 1) return false;
            string name = text.Substring(0, hash);
            string digits = text.Substring(hash + 1);
            if (digits.Length != 4 || !int.TryParse(digits, out int disc)) return false;
            if (!IsValidName(name)) return false;
            tag = new PlayerTag(name, disc);
            return true;
        }

        public string Key => Name.ToLowerInvariant() + "#" + Discriminator.ToString("0000");

        public bool Equals(PlayerTag other) => Key == other.Key;
        public override bool Equals(object obj) => obj is PlayerTag t && Equals(t);
        public override int GetHashCode() => Key.GetHashCode();
        public override string ToString() => $"{Name}#{Discriminator:0000}";
    }

    /// <summary>
    /// 6-character code for joining a Friendly Match. Leaves out I, O, 0 and 1 so codes read aloud
    /// or typed from a screenshot are not mistaken.
    /// </summary>
    public static class RoomCode
    {
        public const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const int Length = 6;

        public static string Generate(ref DetRandom rng)
        {
            var sb = new StringBuilder(Length);
            for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Range(0, Alphabet.Length)]);
            return sb.ToString();
        }

        public static string Normalize(string code) => (code ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");

        public static bool IsValid(string code)
        {
            code = Normalize(code);
            if (code.Length != Length) return false;
            foreach (char c in code) if (Alphabet.IndexOf(c) < 0) return false;
            return true;
        }
    }

    [Serializable]
    public sealed class FriendRequest
    {
        public string Id;
        public string FromPlayerId;
        public string ToPlayerId;
        public long CreatedUnix;
        public FriendSource Source;
    }

    /// <summary>Invitation to a private Friendly Match. Expires after a minute.</summary>
    [Serializable]
    public sealed class MatchInvite
    {
        public const int LifetimeSeconds = 60;
        public string Id;
        public string FromPlayerId;
        public string ToPlayerId;
        public string RoomCode;
        public long CreatedUnix;
        public bool IsExpired(long nowUnix) => nowUnix - CreatedUnix > LifetimeSeconds;
    }

    public sealed class FriendSuggestion
    {
        public string PlayerId;
        public PlayerTag Tag;
        public FriendSource Source;
        /// <summary>Name on the external network, e.g. the Facebook display name.</summary>
        public string ExternalName;
    }

    public enum FriendResult
    {
        Ok,
        /// <summary>A matching request already existed in the other direction, so both are now friends.</summary>
        BecameFriends,
        AlreadyFriends,
        AlreadyPending,
        NotFound,
        CannotAddSelf,
        /// <summary>Blocked, or the target's privacy setting refuses. Deliberately not more specific.</summary>
        NotAllowed,
        LimitReached,
    }
}
