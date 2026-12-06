using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingProjectDataHandler
    {
        private readonly ProjectDataHandler projectDataHandler;
        private LayerService layerService;

        public DashboardingProjectDataHandler(ProjectDataHandler projectDataHandler)
        {
            this.projectDataHandler = projectDataHandler;
        }

        public void Enable()
        {
            layerService = App.Layers;
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.AddListener(OnDashboardingChanged);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.AddListener(OnDashboardingChanged);
            projectDataHandler.OnLoadStarted.AddListener(OnLoadStarted);
            projectDataHandler.OnLoadCompleted.AddListener(UpdateCsvAssets);
            projectDataHandler.OnLoadFailed.AddListener(OnDashboardingChanged);
            layerService.LayerAdded.AddListener(OnLayerAdded);
            layerService.LayerRemoved.AddListener(OnLayerRemoved);
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }

        public void Disable()
        {
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.RemoveListener(OnDashboardingChanged);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.RemoveListener(OnDashboardingChanged);
            projectDataHandler.OnLoadStarted.RemoveListener(OnLoadStarted);
            projectDataHandler.OnLoadCompleted.RemoveListener(UpdateCsvAssets);
            projectDataHandler.OnLoadFailed.RemoveListener(OnDashboardingChanged);
            layerService.LayerAdded.RemoveListener(OnLayerAdded);
            layerService.LayerRemoved.RemoveListener(OnLayerRemoved);
            layerService = null;
        }

        private void OnLoadStarted() => CsvLayerLoader.Instance.CancelAll();

        private void OnLayerAdded(LayerData layer)
        {
            if (DashboardingConfigurator.IsDashboardingEnabled)
                CsvLayerLoader.Instance.Load(layer);
        }

        private void OnLayerRemoved(LayerData layer, bool isRemovalRoot) => CsvLayerLoader.Instance.Cancel(layer);

        private void OnDashboardingChanged()
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                CsvLayerLoader.Instance.CancelAll();
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }

        private void UpdateCsvAssets(ProjectData project)
        {
            var enabled = DashboardingConfigurator.IsDashboardingEnabled;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed) continue;

                var dashboard = layer.GetProperty<DashboardCsvPropertyData>();
                var buildingColors = layer.GetProperty<CartesianTileSubObjectColorPropertyData>();
                if (!enabled)
                {
                    dashboard?.ClearLoadedData();
                    buildingColors?.ClearLoadedColors();
                }
                else
                {
                    CsvLayerLoader.Instance.Load(layer);
                }
                dashboard?.NotifyAvailabilityChanged();
                buildingColors?.NotifyAvailabilityChanged();
            }
        }
    }
}
