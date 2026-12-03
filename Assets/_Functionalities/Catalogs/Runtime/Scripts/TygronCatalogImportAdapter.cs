using System;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Events;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Twin.Functionalities.Catalogs
{
    [CreateAssetMenu(
        menuName = "Netherlands3D/Adapters/TygronCatalogImportAdapter",
        fileName = "TygronCatalogImportAdapter",
        order = 0
    )]
    public class TygronCatalogImportAdapter : ScriptableObject, IDataTypeAdapter<Task<ICatalogItem>>, IAdapterWithStoredAuthorization
    {
        [SerializeField] private AssetLibrary.AssetLibrary assetLibrary;
        [SerializeField] private TriggerEvent openAssetLibrary;
        
        private StoredAuthorization storedAuthorization;

        public bool Supports(LocalFile localFile)
        {
            return TygronCatalog.IsTygronUrl(localFile.SourceUrl);
        }

        public async Task<ICatalogItem> Execute(LocalFile localFile)
        {
            var catalogItem = await TygronCatalog.CreateAsync(new Uri(localFile.SourceUrl), storedAuthorization);
            assetLibrary.Import(catalogItem);
            
            if(catalogItem.Uri == null) return null;
            
            StoredCatalog storedCatalog = ProjectData.Current.storedCatalogs.FirstOrDefault(stored => stored.Id == catalogItem.Id && stored.Uri == catalogItem.Uri);
            if (catalogItem.StoredAuthorization != null)
            {
                if (storedCatalog == null)
                {
                    storedCatalog = new StoredCatalog(catalogItem.Id, catalogItem.Title, catalogItem.Uri);
                    ProjectData.Current.storedCatalogs.Add(storedCatalog);
                }
            }
            else if(storedCatalog != null)
            {
                catalogItem.SetTtile(storedCatalog.Title);
            }
            openAssetLibrary.Invoke();
            return catalogItem;
        }

        public void SetStoredAuthorization(StoredAuthorization storedAuthorization)
        {
            this.storedAuthorization = storedAuthorization;
        }
    }
}