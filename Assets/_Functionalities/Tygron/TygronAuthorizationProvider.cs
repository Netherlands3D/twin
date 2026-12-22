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
            int sessionId = 0;
            yield return GetTygronSessionId(token, id => sessionId = id);
            onComplete?.Invoke(sessionId > 0 ? new SessionToken(domain, token, sessionId.ToString()) : null);
        }

        //keep the domain fixed to the api with session
        public IEnumerator GetTygronSessionId(string token, Action<int> onComplete)
        {
            var endpoint = new Uri("https://engine.tygron.com/api/session/info/?f=JSON");
            var requestUrl = BuildRequestUrl(endpoint, token);
            int sessionId = 0;

            using (var request = UnityWebRequest.Get(requestUrl))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                    Debug.LogError($"Tygron request failed: {request.error}");
                else
                {
                    var info = JsonUtility.FromJson<TygronSessionInfo>(request.downloadHandler.text);
                    if (info != null && info.id > 0) sessionId = info.id;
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
        private class TygronSessionInfo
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
