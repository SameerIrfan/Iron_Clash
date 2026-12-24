using System;
using System.Text;
using System.Threading.Tasks;
using IronClash.Core.Services;
using IronClash.Core.Social;
using UnityEngine;
using UnityEngine.Networking;

namespace IronClash.Client.Flow
{
    /// <summary>
    /// The account service: Unity Authentication for who the player is and Unity Cloud Save for the progress, over their public
    /// web addresses (docs.unity.com, Player Authentication Client API and Cloud Save API). The game holds no secret: Facebook's
    /// is entered in the Unity dashboard, and Unity checks the player's Facebook token with it.
    /// </summary>
    public sealed class CloudAccounts : ICloudAccounts
    {
        const string Players = "https://player-auth.services.api.unity.com", Saves = "https://cloud-save.services.api.unity.com";
        const int TimeoutSeconds = 15;

        readonly string _players, _saves, _project, _key;

        /// <param name="key">Which copy: every kind of build has its own, so a test build's riches never reach a real player's save.</param>
        /// <param name="testHost">Tests only: one address that stands in for both services.</param>
        public CloudAccounts(string project, string key, string testHost = null)
        {
            _project = project;
            _key = key;
            _players = testHost ?? Players;
            _saves = testHost ?? Saves;
        }

#pragma warning disable 649 // filled in by JsonUtility
        [Serializable] sealed class TokenBody { public string token; }
        [Serializable] sealed class SessionBody { public string sessionToken; }
        [Serializable] sealed class LoginAnswer { public string userId, idToken, sessionToken; public int expiresIn; }
        [Serializable] sealed class NewItem { public string key; public CloudCopy value; }
        [Serializable] sealed class ChangedItem { public string key; public CloudCopy value; public string writeLock; }
        [Serializable] sealed class Items { public ChangedItem[] results; }
        [Serializable] sealed class LockAnswer { public string writeLock; }
#pragma warning restore 649

        static string ProviderId(IdentityProvider p) => p switch
        {
            IdentityProvider.Facebook => "facebook.com",
            _ => throw new ArgumentException(p.ToString()),
        };

        string ItemsUrl(CloudLogin l) => $"{_saves}/v1/data/projects/{_project}/players/{UnityWebRequest.EscapeURL(l.PlayerId)}/items";

        public async Task<CloudLogin> SignInAsync(SocialIdentity who)
        {
            try { return Login(await Send("POST", $"{_players}/v1/authentication/external-token/{ProviderId(who.Provider)}", new TokenBody { token = who.AccessToken })); }
            catch (CloudException e) when (e.Problem == CloudProblem.LoginEnded) { throw new CloudException(CloudProblem.Refused, e.Message); } // there was no login to end
        }

        public async Task<CloudLogin> RenewAsync(string sessionToken)
        {
            try { return Login(await Send("POST", $"{_players}/v1/authentication/session-token", new SessionBody { sessionToken = sessionToken })); }
            catch (CloudException e) when (e.Problem == CloudProblem.Refused) { throw new CloudException(CloudProblem.LoginEnded, e.Message); } // it does not know this session
        }

        static CloudLogin Login(string json)
        {
            var a = Parse<LoginAnswer>(json);
            if (string.IsNullOrEmpty(a.userId) || string.IsNullOrEmpty(a.idToken)) throw new CloudException(CloudProblem.TooBusy, "no player in the answer");
            return new CloudLogin { PlayerId = a.userId, IdToken = a.idToken, SessionToken = a.sessionToken, ExpiresIn = a.expiresIn };
        }

        public async Task<StoredCopy> ReadAsync(CloudLogin login)
        {
            string json = await Send("GET", ItemsUrl(login) + "?keys=" + _key, null, login, missingIsFine: true);
            if (json == "") return null;
            // An answer without a list is not an empty account: taking it for one would save over what is there
            var items = Parse<Items>(json).results ?? throw new CloudException(CloudProblem.TooBusy, "no list in the answer");
            var item = Array.Find(items, i => i.key == _key);
            if (item == null) return null;
            if (item.value == null || string.IsNullOrEmpty(item.writeLock)) throw new CloudException(CloudProblem.TooBusy, "no lock in the answer");
            return new StoredCopy { Copy = item.value, Lock = item.writeLock };
        }

        public async Task<string> WriteAsync(CloudLogin login, CloudCopy copy, string writeLock)
        {
            object body = writeLock == null ? new NewItem { key = _key, value = copy } : (object)new ChangedItem { key = _key, value = copy, writeLock = writeLock };
            return Parse<LockAnswer>(await Send("POST", ItemsUrl(login), body, login)).writeLock;
        }

        public async Task DeleteAsync(CloudLogin login)
        {
            await Send("DELETE", ItemsUrl(login), null, login, missingIsFine: true); // everything saved, whatever build saved it
            await Send("DELETE", $"{_players}/v1/users/{UnityWebRequest.EscapeURL(login.PlayerId)}", null, login, missingIsFine: true);
        }

        static T Parse<T>(string json)
        {
            try { return JsonUtility.FromJson<T>(json) ?? throw new CloudException(CloudProblem.TooBusy, "empty answer"); }
            catch (ArgumentException) { throw new CloudException(CloudProblem.TooBusy, "the answer was not the service's"); } // a hotel's Wi-Fi page, for one
        }

        async Task<string> Send(string method, string url, object body, CloudLogin login = null, bool missingIsFine = false)
        {
            using (var r = new UnityWebRequest(url, method, new DownloadHandlerBuffer(), body == null ? null : new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)))))
            {
                r.timeout = TimeoutSeconds;
                r.SetRequestHeader("ProjectId", _project);
                r.SetRequestHeader("Content-Type", "application/json");
                if (login != null) r.SetRequestHeader("Authorization", "Bearer " + login.IdToken);
                await r.SendWebRequest();
                if (r.result == UnityWebRequest.Result.Success) return r.downloadHandler.text;
                if (r.result != UnityWebRequest.Result.ProtocolError) throw new CloudException(CloudProblem.Offline, r.error);
                long code = r.responseCode;
                if (code == 404 && missingIsFine) return "";
                // (Never the answer itself: it may hold a token)
                throw new CloudException(code == 401 ? CloudProblem.LoginEnded : code == 409 ? CloudProblem.Conflict : code == 429 || code >= 500 ? CloudProblem.TooBusy : CloudProblem.Refused,
                    $"{method} {new Uri(url).AbsolutePath.Split('/')[2]}: {code}");
            }
        }
    }
}
