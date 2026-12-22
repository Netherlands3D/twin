using System;
using Netherlands3D.Credentials;
using Netherlands3D.Services;
using UnityEngine;

namespace Netherlands3D.Tygron
{
    public class TygronService : MonoBehaviour
    {
        public TygronAuthorizationProvider Provider => provider;
        
        private TygronAuthorizationProvider provider;
        
        private void Start()
        {
            provider = new TygronAuthorizationProvider();
            ServiceLocator.GetService<KeyVaultService>().KeyVault.RegisterAuthorizationProvider(provider);
        }
    }
}
