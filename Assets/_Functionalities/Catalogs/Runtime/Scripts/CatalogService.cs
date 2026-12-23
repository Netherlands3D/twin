using System;
using System.Threading;
using System.Threading.Tasks;
using Netherlands3D.Catalogs;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Web;
using UnityEngine;

namespace Netherlands3D.Twin.Functionalities.Catalogs
{
    public class CatalogService : MonoBehaviour
    {
        [SerializeField] private DataTypeChain fromUrlImporter;
        
        private void OnEnable()
        {
            ProjectData.Current.OnDataChanged.AddListener(RefreshCatalogs);
        }

        private void OnDisable()
        {
            ProjectData.Current.OnDataChanged.RemoveListener(RefreshCatalogs);
        }

        private void RefreshCatalogs(ProjectData projectData)
        {
            App.Layers.AssetLibrary.InitializeCatalogs();
            ProjectData.Current.LoadCatalogsFromProjectData();
        }
        
        public void AddStoredCatalog(StoredCatalog catalog)
        {
                var uriBuilder = new UriBuilder(catalog.Uri);
                uriBuilder.SetQueryParameter("sessionId", catalog.Id.ToString());
                string url = uriBuilder.Uri.ToString();
                var localFile = new LocalFile
                {
                    SourceUrl = url,
                    LocalFilePath = ""
                };
                var supports = fromUrlImporter.Supports(localFile, out var adapter);
                fromUrlImporter.Execute(adapter, localFile, null);
            }

        public async Task<ICatalogItem> AddFromUrl(Uri uri, StoredAuthorization auth)
        {
            var token = new CancellationTokenSource();
            var localFile = await DataTypeChain.Download(uri, auth, token.Token);
            if (fromUrlImporter.Supports(localFile, out var adapter))
            {
                var task = fromUrlImporter.Execute(adapter, localFile, auth) as Task<ICatalogItem>;
                return await task;
            }
            return null;
        }
    }
}
