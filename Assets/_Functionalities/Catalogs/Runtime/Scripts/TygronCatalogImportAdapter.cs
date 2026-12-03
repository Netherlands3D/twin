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
            Uri uri = new Uri(localFile.SourceUrl);
            var catalogItem = await TygronCatalog.CreateAsync(uri, storedAuthorization);
            assetLibrary.Import(catalogItem);
            
            if(catalogItem.Uri == null) return null;
            
            //add the new catalog to the data if it wasnt stored already and is authorized meaning data is retrieved
            StoredCatalog storedCatalog = ProjectData.Current.storedCatalogs.FirstOrDefault(stored => localFile.Id == stored.Id && uri == stored.Uri);
            if (catalogItem.StoredAuthorization != null)
            {
                if (storedCatalog == null)
                {
                    storedCatalog = new StoredCatalog(catalogItem.Id, catalogItem.Title, catalogItem.Uri);
                    ProjectData.Current.storedCatalogs.Add(storedCatalog);
                }
            }
            //no authorization was provided so lets see if we can find data from a previous stored catalog to give identification for the user
            else if(storedCatalog != null)
            {
                catalogItem.SetId(catalogItem.Id);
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