using System;
using System.Collections;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.Web.Extensions;
using UnityEngine;
using UnityEngine.Networking;

namespace Netherlands3D.Tygron
{
    public class TygronAuthorizationProvider : IAuthorizationProvider
    {
        public bool CanHandle(Uri uri)
        {
            return uri.IsTygron();
        }

        public IEnumerator UpgradeToken(Uri domain, string token, Action<StoredAuthorization> onComplete)
        {
            string sessionId = null;
            yield return GetTygronSessionId(token, id => sessionId = id);
            onComplete?.Invoke(string.IsNullOrEmpty(sessionId) == false ? new SessionToken(domain, token, sessionId) : new FailedOrUnsupported(domain));
        }

        //keep the domain fixed to the api with session
        private IEnumerator GetTygronSessionId(string token, Action<string> onComplete)
        {
            var endpoint = new Uri("https://engine.tygron.com/api/session/info/?f=JSON");
            var requestUrl = BuildRequestUrl(endpoint, token);
            string sessionId = null;

            using (var request = UnityWebRequest.Get(requestUrl))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                    Debug.LogError($"Tygron request failed: {request.error}");
                else
                {
                    var info = JsonUtility.FromJson<TygronSessionInfo>(request.downloadHandler.text);
                    if (info != null && info.id > 0) sessionId = info.id.ToString();
                    else Debug.LogError("Tygron authentication failed!");
                }
            }

            onComplete?.Invoke(sessionId);
        }
        
        private string BuildRequestUrl(Uri uri, string token)
        {
            var builder = new UriBuilder(uri);
            var query = builder.Query.TrimStart('?');
            if (!string.IsNullOrEmpty(query)) query += "&";
            query += $"token=" + $"{Uri.EscapeDataString(token)}";
            builder.Query = query;
            return builder.Uri.ToString();
        }
        
        [Serializable]
        public class TygronSessionInfo
        {
            public int id;
            public string name;
            public string projectDomain;
            public string language;
            public string state;
            public string type;
            public int clients;
            public float loaded;
        }
    }
}
