using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingProjectDataHandler
    {
        private LayerService layerService;
        private ISaveDialog saveDialog = new DashboardProjectSaveDialog(); 
        private ILoadDialog loadDialog = new DashboardProjectLoadDialog();
        
        public void Enable()
        {
            layerService = App.Layers;
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.AddListener(OnDashboardingEnabled);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.AddListener(OnDashboardingDisabled);
            ProjectData.Current.OnDataChanged.AddListener(OnProjectDataChanged);
            layerService.LayerAdded.AddListener(OnLayerAdded);
            layerService.LayerRemoved.AddListener(OnLayerRemoved);
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }

        public void Disable()
        {
            DashboardingConfigurator.Dashboarding.OnEnableFunctionality.RemoveListener(OnDashboardingEnabled);
            DashboardingConfigurator.Dashboarding.OnDisableFunctionality.RemoveListener(OnDashboardingDisabled);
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

        private void OnDashboardingEnabled()
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                CsvLayerLoader.Instance.CancelAll();
            UpdateCsvAssets(ProjectData.Current);
            
            ServiceLocator.GetService<SaveProjectToolBehaviour>().Dialog = saveDialog;
            ServiceLocator.GetService<OpenProjectToolBehaviour>().Dialog = loadDialog;
        }

        private void OnDashboardingDisabled()
        {
            UpdateCsvAssets(ProjectData.Current);
            var saveBehaviour =  ServiceLocator.GetService<SaveProjectToolBehaviour>();

            if(saveBehaviour.Dialog == saveDialog)
                saveBehaviour.Dialog = null; //todo: this is a bit hacky to check if this is the current save dialog 
            
            var loadBehaviour =  ServiceLocator.GetService<OpenProjectToolBehaviour>();
            if(loadBehaviour.Dialog == loadDialog)
                loadBehaviour.Dialog = null; //todo: this is a bit hacky to check if this is the current save dialog 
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
