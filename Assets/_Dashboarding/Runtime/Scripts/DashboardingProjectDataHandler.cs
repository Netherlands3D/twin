using System;
using System.IO;
using CsvHelper;
using ICSharpCode.SharpZipLib.Zip;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Projects.ExtensionMethods;
using UnityEngine;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingProjectDataHandler
    {
        private ProjectDataHandler projectDataHandler;
        
        public DashboardingProjectDataHandler(ProjectDataHandler projectDataHandler)
        {
            this.projectDataHandler = projectDataHandler;
        }
        
        public void Enable()
        {
            AddFunctionalityListeners();
            AddProjectDataListener();
        }

        public void Disable()
        {
            RemoveFunctionalityListeners();
            RemoveProjectDataListeners();
        }

        private void AddFunctionalityListeners()
        {
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.AddListener(HandleDashboardingFunctionalityEnabled);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.AddListener(HandleDashboardingFunctionalityDisabled);
        }

        private void HandleDashboardingFunctionalityEnabled()
        {
            OnDashboardingChanged();
        }

        private void HandleDashboardingFunctionalityDisabled()
        {
            OnDashboardingChanged();
        }

        private void RemoveFunctionalityListeners()
        {
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.RemoveListener(HandleDashboardingFunctionalityEnabled);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.RemoveListener(HandleDashboardingFunctionalityDisabled);
        }

        private void AddProjectDataListener()
        {
            projectDataHandler.OnLoadCompleted.AddListener(HandleProjectDataLoadCompleted);
            projectDataHandler.OnLoadFailed.AddListener(HandleProjectDataLoadFailed);
        }
        
        private void HandleProjectDataLoadCompleted(ProjectData projectData)
        {
            //TODO: Check if zp can be null
            ZipFile zp = null;
            UpdateCsvAssets(projectData, zp);
        }
        
        private void HandleProjectDataLoadFailed()
        {
            UpdateCsvAssets(ProjectData.Current);
        }

        private void RemoveProjectDataListeners()
        {
            projectDataHandler.OnLoadCompleted.RemoveListener(HandleProjectDataLoadCompleted);
            projectDataHandler.OnLoadFailed.RemoveListener(HandleProjectDataLoadFailed);
        }
        
        private void OnDashboardingChanged()
        {
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }
        
        private void UpdateCsvAssets(ProjectData project, ZipFile archive = null)
        {
            var enabled = DashboardingConfigurator.IsDashboardingEnabled;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed)
                    continue;
                
                var dashboardCsv = layer.GetProperty<DashboardCsvPropertyData>();
                if (dashboardCsv != null)
                {
                    if (archive != null)
                        dashboardCsv.HasLocalSource = HasCsvAsset(archive, layer.Name, "Dashboard-CSV", dashboardCsv.Url);

                    if (!enabled)
                        dashboardCsv.ClearLoadedData();
                    else if (dashboardCsv.HasLocalSource && dashboardCsv.Data == null)
                        LoadCsvAsset(layer.Name, "Dashboard-CSV", dashboardCsv.LoadFromProjectAsset);
                }
                
                var buildingColorCsv = layer.GetProperty<CartesianTileSubObjectColorPropertyData>();
                if (buildingColorCsv != null)
                {
                    if (archive != null)
                        buildingColorCsv.HasLocalSource = HasCsvAsset(archive, layer.Name, "Gebouwkleuren-CSV", buildingColorCsv.Data);

                    if (!enabled)
                        buildingColorCsv.ClearLoadedColors();
                    else if (buildingColorCsv.HasLocalSource && buildingColorCsv.Colors == null)
                        LoadCsvAsset(layer.Name, "Gebouwkleuren-CSV", buildingColorCsv.LoadFromProjectAsset);
                }
            }
        }
        
        private static bool HasCsvAsset(ZipFile archive, string layerName, string sourceType, Uri uri)
        {
            if (uri != null && uri.IsStoredInProject() && archive.GetEntry(uri.LocalPath.TrimStart('/', '\\')) is { IsFile: true })
                return true;

            Debug.LogWarning($"{sourceType} voor laag '{layerName}' ontbreekt in het projectbestand.");
            return false;
        }

        private static void LoadCsvAsset(string layerName, string sourceType, Action load)
        {
            try
            {
                load();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException or FormatException)
            {
                Debug.LogWarning($"{sourceType} voor laag '{layerName}' kon niet worden ingelezen ({exception.GetType().Name}).");
            }
        }
        
    }
}
