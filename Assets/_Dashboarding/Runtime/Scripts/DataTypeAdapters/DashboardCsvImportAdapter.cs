using System;
using System.IO;
using System.Linq;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin.Layers.LayerPresets;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Dashboarding.DataTypeAdapters
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/Dashboard CSV Import Adapter", fileName = "DashboardCsvImportAdapter")]
    public sealed class DashboardCsvImportAdapter : ScriptableObject, IDataTypeAdapter<LayerPresetResult>
    {
        public bool Supports(LocalFile localFile)
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                return false;

            return DashboardXlsx.IsWorkbook(localFile.LocalFilePath) || string.Equals(Path.GetExtension(localFile.LocalFilePath), ".csv", StringComparison.OrdinalIgnoreCase);
        }

        public LayerPresetResult Execute(LocalFile localFile)
        {
            if (!DashboardingFileTypeAdapter.CanImportCsv(DashboardXlsx.IsWorkbook(localFile.LocalFilePath) ? "XLSX" : "CSV"))
                return null;

            var source = AssetUriFactory.ConvertLocalFileToAssetUri(localFile);
            var existingLayer = ProjectData.Current.RootLayer.GetFlatHierarchy().FirstOrDefault(layer => !layer.IsDisposed && layer.HasProperty<DashboardCsvPropertyData>());
            if (existingLayer != null)
            {
                CsvLayerLoader.Instance.Replace(existingLayer, source, localFile.FileName);
                return new LayerPresetResult();
            }

            CsvLayerLoader.Instance.ImportDashboard(source, localFile.FileName);
            return new LayerPresetResult();
        }
    }
}
