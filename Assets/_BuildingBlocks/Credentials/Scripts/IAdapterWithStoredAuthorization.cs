using UnityEngine;

namespace Netherlands3D.Credentials
{
    public interface IAdapterWithStoredAuthorization
    {
        void SetStoredAuthorization(StoredAuthorization.StoredAuthorization storedAuthorization);
    }
}
