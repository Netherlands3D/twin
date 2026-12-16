using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingProjectDataHandler
    {
        private LayerService layerService;
        
        public void Enable()
        {
            layerService = App.Layers;
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.AddListener(OnDashboardingChanged);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.AddListener(OnDashboardingChanged);
            ProjectData.Current.OnDataChanged.AddListener(OnProjectDataChanged);
            layerService.LayerAdded.AddListener(OnLayerAdded);
            layerService.LayerRemoved.AddListener(OnLayerRemoved);
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }

        public void Disable()
        {
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.RemoveListener(OnDashboardingChanged);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.RemoveListener(OnDashboardingChanged);
            ProjectData.Current.OnDataChanged.RemoveListener(OnProjectDataChanged);
            layerService.LayerAdded.RemoveListener(OnLayerAdded);
            layerService.LayerRemoved.RemoveListener(OnLayerRemoved);
            layerService = null;
        }
        
        private void OnLayerAdded(LayerData layer)
        {
            if (DashboardingConfigurator.IsDashboardingEnabled)
                CsvLayerLoader.Instance.Load(layer);
        }

        private void OnLayerRemoved(LayerData layer, bool isRemovalRoot) => CsvLayerLoader.Instance.Cancel(layer);

        private void OnProjectDataChanged(ProjectData project)
        {
            CsvLayerLoader.Instance.CancelAll();
            UpdateCsvAssets(project);
        }

        private void OnDashboardingChanged()
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                CsvLayerLoader.Instance.CancelAll();
            UpdateCsvAssets(ProjectData.Current);
        }

        private void UpdateCsvAssets(ProjectData project)
        {
            var enabled = DashboardingConfigurator.IsDashboardingEnabled;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed) continue;
                
                var dashboard = layer.GetProperty<DashboardCsvPropertyData>();
                if (dashboard == null) continue;

                layer.IsAvailable = enabled;
                if (!enabled)
                {
                    dashboard.ClearLoadedData();
                }
                else
                {
                    CsvLayerLoader.Instance.Load(layer);
                }
            }
        }
    }
}
