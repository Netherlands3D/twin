using System;
using System.IO;
using System.Linq;
using CsvHelper;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.LayerPresets;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers.LayerPresets;
using Netherlands3D.Twin.Projects;
using UnityEngine;
using UnityEngine.Events;

namespace Netherlands3D.Dashboarding.DataTypeAdapters
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/CSVImportAdapter", fileName = "CSVImportAdapter", order = 0)]
    public class SubObjectColorCSVImportAdapter : ScriptableObject, IDataTypeAdapter<LayerPresetResult>
    {
        [SerializeField] private CartesianTileSubObjectColorLayerGameObject layerGameObjectPrefab;
        [SerializeField] private UnityEvent<float> progressEvent = new();

        public bool Supports(LocalFile localFile)
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                return false;

            try
            {
                return new CartesianTileSubObjectColorCsv(localFile.LocalFilePath).IsValid();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException)
            {
                return false;
            }
        }

        public LayerPresetResult Execute(LocalFile localFile)
        {
            if (!DashboardingFileTypeAdapter.CanImportCsv())
                return null;

            var prefabIdentifier = layerGameObjectPrefab ? layerGameObjectPrefab.PrefabIdentifier : null;
            if (string.IsNullOrEmpty(prefabIdentifier))
            {
                App.Snackbar.DisplayError("De laag voor gebouwkleuren kan niet worden toegevoegd.");
                return null;
            }

            var source = AssetUriFactory.CreateProjectAssetUri(localFile.LocalFilePath);
            var existingLayer = ProjectData.Current.RootLayer.GetFlatHierarchy().FirstOrDefault(layer => !layer.IsDisposed && layer.HasProperty<CartesianTileSubObjectColorPropertyData>());
            if (existingLayer != null)
            {
                CsvLayerLoader.Instance.Replace(existingLayer, source, localFile.FileName, progressEvent.Invoke);
                return new LayerPresetResult();
            }

            return new LayerPresetResult
            {
                parent = new BuildingColorCsvPreset.Args(localFile.FileName, prefabIdentifier, new CartesianTileSubObjectColorPropertyData { Data = source, ImportProgress = progressEvent.Invoke })
            };
        }
    }
}
