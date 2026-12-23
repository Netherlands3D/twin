using System;
using System.Collections;

namespace Netherlands3D.Credentials
{
    public interface IAuthorizationProvider
    {
        bool CanHandle(Uri uri);
        IEnumerator UpgradeToken(Uri domain, string token, Action<StoredAuthorization.StoredAuthorization> onComplete);
    }
}
