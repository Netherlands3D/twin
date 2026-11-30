using System;
using System.Threading.Tasks;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Events;
using UnityEngine;

namespace Netherlands3D.Twin.Functionalities.Catalogs
{
    [CreateAssetMenu(
        menuName = "Netherlands3D/Adapters/TygronCatalogImportAdapter",
        fileName = "TygronCatalogImportAdapter",
        order = 0
    )]
    public class TygronCatalogImportAdapter : ScriptableObject, IDataTypeAdapter<Task<ICatalogItem>>
    {
        [SerializeField] private AssetLibrary.AssetLibrary assetLibrary;
        [SerializeField] private TriggerEvent openAssetLibrary;

        public bool Supports(LocalFile localFile)
        {
            return TygronCatalog.IsTygronUrl(localFile.SourceUrl);
        }

        public async Task<ICatalogItem> Execute(LocalFile localFile)
        {
            var catalogItem = await TygronCatalog.CreateAsync(new Uri(localFile.SourceUrl));

            assetLibrary.Import(catalogItem);

            openAssetLibrary.Invoke();

            return catalogItem;
        }
    }
}