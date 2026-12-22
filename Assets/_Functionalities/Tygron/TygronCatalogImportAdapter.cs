using System;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Services;
using Netherlands3D.Twin.Functionalities.Catalogs;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Web.Extensions;
using UnityEngine;
using QueryParameters = KindMen.Uxios.Http.QueryParameters;

namespace Netherlands3D.Tygron
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/TygronCatalogImportAdapter", fileName = "TygronCatalogImportAdapter", order = 0)]
    public class TygronCatalogImportAdapter : ScriptableObject, IDataTypeAdapter<Task<ICatalogItem>>, IAdapterWithStoredAuthorization
    {
        [SerializeField] private AssetLibrary.AssetLibrary assetLibrary;
        
        private StoredAuthorization storedAuthorization;

        public bool Supports(LocalFile localFile)
        {
            return new Uri(localFile.SourceUrl).IsTygron();
        }

        public async Task<ICatalogItem> Execute(LocalFile localFile)
        {
            Uri uri = new Uri(localFile.SourceUrl);
            ICatalogWithAuthorization catalog = null;
            if (storedAuthorization != null)
            {
                catalog = await TygronCatalog.CreateAsync(uri, storedAuthorization);
                //based on session id, do we have this catalog already?
                StoredCatalog storedCatalog = ProjectData.Current.storedCatalogs.FirstOrDefault(stored => catalog.Id == stored.Id); 
                if (storedCatalog != null)
                {
                    //authorize the already present catalog
                    ICatalogItem existingCatalog = await assetLibrary.GetCatalogItem(storedCatalog.Id);
                    if (existingCatalog != null && existingCatalog is ICatalogWithAuthorization catalogWithAuthorization && catalogWithAuthorization.StoredAuthorization == null)
                    {
                        //we want to replace the old catalog as the new one is authorized
                        assetLibrary.Replace(existingCatalog, catalog); 
                    }
                }
                else //catalog was not existing yet so make and import it as new
                {
                    storedCatalog = new StoredCatalog(catalog.Id, catalog.Title, catalog.Uri);
                    ProjectData.Current.storedCatalogs.Add(storedCatalog);
                    assetLibrary.Import(catalog);
                }
            }
            else //loading a catalog from previous session
            {
                var queryParameters = new QueryParameters(uri.Query);
                var catalogId = queryParameters.Consume("sessionId");
                if (string.IsNullOrEmpty(catalogId))
                {
                    Debug.LogError("Missing catalogId in URL.");
                    return null;
                }
                var uriBuilder = new UriBuilder(uri) { Query = queryParameters.ToString() };
                uri = uriBuilder.Uri;
                
                catalog = await TygronCatalog.CreateAsync(uri, storedAuthorization);
                
                //the catalog should be found here! and if so find the right one and populate the tygron catalog
                StoredCatalog storedCatalog = ProjectData.Current.storedCatalogs.FirstOrDefault(stored => catalogId == stored.Id); 
                if (storedCatalog != null)
                {
                    catalog.SetId(storedCatalog.Id);
                    catalog.SetTtile(storedCatalog.Title);
                    assetLibrary.Import(catalog);
                    Debug.Log($"Loading stored catalog | ID: {storedCatalog.Id} | Title: {storedCatalog.Title} | URI: {uri}");
                }
                else
                {
                    Debug.LogError($"cant find the stored catalog with id: {catalogId}");   
                }
            }
            //todo this should be moved to a generic place after importing any catalog
            ServiceLocator.GetService<ToolService>().GetTool(ToolType.AssetLibrary).Open();
            return catalog;
        }

        public void SetStoredAuthorization(StoredAuthorization storedAuthorization)
        {
            this.storedAuthorization = storedAuthorization;
        }
    }
}