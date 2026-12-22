using System;
using Netherlands3D.Credentials;
using Netherlands3D.Services;
using UnityEngine;

namespace Netherlands3D.Tygron
{
    public class TygronService : MonoBehaviour
    {
        private void Start()
        {
            ServiceLocator.GetService<KeyVaultService>().KeyVault.RegisterAuthorizationProvider(new TygronAuthorizationProvider());
        }
    }
}
