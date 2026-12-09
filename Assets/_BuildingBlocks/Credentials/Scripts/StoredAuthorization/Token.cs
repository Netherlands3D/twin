using System;
using Netherlands3D.Web;

namespace Netherlands3D.Credentials.StoredAuthorization
{
    [Serializable]
    public class Token : QueryStringAuthorization
    {
        public override string QueryKeyName => "token";

        public Token(Uri url, string key) : base(url, key)
        {
        }
    }
    
    [Serializable]
    public class SessionToken : Token
    {
        public string SessionId { get; }
        public Uri BaseDomain { get; }

        public SessionToken(Uri url, string key, string sessionId) : base(url, key)
        {
            SessionId = sessionId;
            BaseDomain = new Uri(url.GetLeftPart(UriPartial.Path));
            Domain = MakeSessionDomain(url, sessionId);
        }

        public static Uri MakeSessionDomain(Uri uri, string sessionId)
        {
            return new Uri($"{uri.GetLeftPart(UriPartial.Authority)}/{sessionId}");
        }
    }
}