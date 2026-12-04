using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CsvHelper;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.LayerPresets;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.SubObjects;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers.LayerPresets;
using Netherlands3D.Twin.Projects;
using UnityEngine;
using UnityEngine.Events;

namespace Netherlands3D.Dashboarding.DataTypeAdapters
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/CSVImportAdapter", fileName = "CSVImportAdapter", order = 0)]
    public class SubObjectColorCSVImportAdapter : ScriptableObject, IDataTypeAdapter<LayerPresetArgs>
    {
        [SerializeField] private CartesianTileSubObjectColorLayerGameObject layerGameObjectPrefab;
        [SerializeField] private UnityEvent<float> progressEvent = new();

        public bool Supports(LocalFile localFile)
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
            {
                return false;
            }
            
            try
            {
                return new CartesianTileSubObjectColorCsv(localFile.LocalFilePath).IsValid();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException)
            {
                return false;
            }
        }

        public LayerPresetArgs Execute(LocalFile localFile)
        {
            var prefabIdentifier = layerGameObjectPrefab ? layerGameObjectPrefab.PrefabIdentifier : null;
            if (string.IsNullOrEmpty(prefabIdentifier))
            {
                App.Snackbar.DisplayError("De laag voor gebouwkleuren kan niet worden toegevoegd.");
                return null;
            }

            Dictionary<string, Color> colors;
            try
            {
                colors = new CartesianTileSubObjectColorCsv(localFile.LocalFilePath).Read();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException or FormatException)
            {
                App.Snackbar.DisplayError("Dit CSV-bestand met gebouwkleuren kan niet worden ingeladen.");
                return null;
            }

            if (!colors.Values.Any(color => color != Interaction.NO_OVERRIDE_COLOR))
            {
                App.Snackbar.DisplayError("Dit CSV-bestand bevat geen geldige gebouwkleuren.");
                return null;
            }

            var source = AssetUriFactory.CreateProjectAssetUri(localFile.LocalFilePath);
            foreach (var layer in ProjectData.Current.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed)
                    continue;

                var existingPropertyData = layer.GetProperty<CartesianTileSubObjectColorPropertyData>();
                if (existingPropertyData == null)
                    continue;

                existingPropertyData.Data = source;
                existingPropertyData.SetColors(colors);
                if (layer.Name != localFile.FileName)
                    layer.Name = localFile.FileName;

                LogImport(localFile.FileName, colors);
                progressEvent.Invoke(1f);
                return null;
            }

            var propertyData = new CartesianTileSubObjectColorPropertyData { Data = source };
            propertyData.SetColors(colors);
            LogImport(localFile.FileName, colors);
            progressEvent.Invoke(1f);
            return new BuildingColorCsvPreset.Args(localFile.FileName, prefabIdentifier, propertyData);
        }

        private static void LogImport(string fileName, IReadOnlyDictionary<string, Color> colors)
        {
#if UNITY_EDITOR
            var colorCount = colors.Values.Count(color => color != Interaction.NO_OVERRIDE_COLOR);
            Debug.Log($"Gebouwkleuren-CSV '{fileName}' is ingelezen: {colors.Count} BAG-ID's, {colorCount} met een CSV-kleur en {colors.Count - colorCount} zonder CSV-kleur.");
#endif
        }
    }
}
