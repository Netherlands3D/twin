using System;
using System.IO;
using CsvHelper;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Dashboarding.Layers.Properties;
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
            UpdateCsvAssets(projectData);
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
        
        private void UpdateCsvAssets(ProjectData project)
        {
            var enabled = DashboardingConfigurator.IsDashboardingEnabled;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed)
                    continue;
                
                var dashboardCsv = layer.GetProperty<DashboardCsvPropertyData>();
                if (dashboardCsv != null)
                {
                    if (!enabled)
                        dashboardCsv.ClearLoadedData();
                    else if (dashboardCsv.Data == null)
                        LoadCsvAsset(layer.Name, "Dashboard-CSV", dashboardCsv.Url, path =>
                        {
                            using var reader = File.OpenText(path);
                            dashboardCsv.SetData(DashboardCsv.Read(reader));
                        });

                    dashboardCsv.NotifyAvailabilityChanged();
                }
                
                var buildingColorCsv = layer.GetProperty<CartesianTileSubObjectColorPropertyData>();
                if (buildingColorCsv != null)
                {
                    if (!enabled)
                        buildingColorCsv.ClearLoadedColors();
                    else if (buildingColorCsv.Colors == null)
                        LoadCsvAsset(layer.Name, "Gebouwkleuren-CSV", buildingColorCsv.Data, path =>
                            buildingColorCsv.SetColors(new CartesianTileSubObjectColorCsv(path).Read()));

                    buildingColorCsv.NotifyAvailabilityChanged();
                }
            }
        }
        
        private static void LoadCsvAsset(string layerName, string sourceType, Uri uri, Action<string> load)
        {
            try
            {
                var path = uri != null && uri.IsStoredInProject() ? AssetUriFactory.GetLocalPath(uri) : null;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    Debug.LogWarning($"{sourceType} voor laag '{layerName}' is niet lokaal beschikbaar.");
                    return;
                }

                load(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException or FormatException)
            {
                Debug.LogWarning($"{sourceType} voor laag '{layerName}' kon niet worden ingelezen ({exception.GetType().Name}).");
            }
        }
        
    }
}
