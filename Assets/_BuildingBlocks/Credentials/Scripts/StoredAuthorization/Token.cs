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
    public class TygronToken : Token
    {
        public string SessionId { get; }
        public Uri BaseDomain { get; }

        public TygronToken(Uri url, string key, string sessionId) : base(url, key)
        {
            SessionId = sessionId;
            BaseDomain = new Uri(url.GetLeftPart(UriPartial.Path));
            Domain = new Uri($"{url.GetLeftPart(UriPartial.Authority)}/{sessionId}");
        }
    }
}