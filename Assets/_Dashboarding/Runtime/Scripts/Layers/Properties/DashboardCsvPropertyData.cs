using System;
using System.IO;
using System.Runtime.Serialization;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Twin.Layers.Properties;
using Newtonsoft.Json;

namespace Netherlands3D.Dashboarding.Layers.Properties
{
    [DataContract(Namespace = "https://netherlands3d.eu/schemas/projects/layers/properties", Name = "DashboardCsv")]
    public sealed class DashboardCsvPropertyData : LayerURLPropertyData, ILayerPropertyDataWithAvailability
    {
        [JsonIgnore] public DashboardData Data { get; private set; }
        internal event Action DataChanged;

        public DashboardCsvPropertyData()
        {
        }

        public DashboardCsvPropertyData(Uri url, DashboardData data) : base(url)
        {
            SetData(data);
        }

        internal void ClearLoadedData() => SetData(null);

        internal void SetData(DashboardData data)
        {
            if (ReferenceEquals(Data, data))
                return;

            Data = data;
            DataChanged?.Invoke();
#if UNITY_EDITOR
            if (data == null || Url == null)
                return;

            var skippedLines = data.SkippedRowCount > 0 ? $" (regels {string.Join(", ", data.SkippedLineNumbers)})" : string.Empty;
            UnityEngine.Debug.Log($"Dashboard-CSV '{Path.GetFileName(Url.LocalPath)}' bevat {data.SourceRowCount} bronrijen, " +
                $"{data.Housing.Count} woonrijen, {data.NonHousing.Count} niet-woonrijen, {data.ProgramChanges.Count} programmawijzigingen " +
                $"en {data.SkippedRowCount} overgeslagen rijen{skippedLines}.");
#endif
        }

        [JsonIgnore] public bool IsAvailable => DashboardingConfigurator.IsDashboardingEnabled;
        public event Action AvailabilityChanged;

        internal void NotifyAvailabilityChanged() => AvailabilityChanged?.Invoke();
    }
}
