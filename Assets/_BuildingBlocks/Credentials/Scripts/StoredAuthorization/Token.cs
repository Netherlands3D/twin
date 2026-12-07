using System;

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
        public override string QueryKeyName => "token";
        

        public TygronToken(Uri url, string key, string sessionId) : base(url, key)
        {
            //Domain = new Uri(url.GetLeftPart(UriPartial.Path + ));
        }
    }
}