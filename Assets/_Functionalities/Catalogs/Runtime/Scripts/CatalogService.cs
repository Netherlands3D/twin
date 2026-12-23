using System;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin.Projects;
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
            fromUrlImporter.RunAdapterChainForCatalog(catalog);
        }

        public void AddFromUrl(Uri uri, StoredAuthorization auth)
        {
            fromUrlImporter.
        }
    }
}
