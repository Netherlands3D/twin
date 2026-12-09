using Netherlands3D.Twin.Projects;

namespace Netherlands3D.Dashboarding.Projects
{
    internal sealed class DashboardProjectProtection
    {
        internal static DashboardProjectProtection Instance { get; private set; }

        private readonly ProjectDataHandler projectDataHandler;
        private readonly DashboardBehaviour callbackHost;
        private DashboardProjectSaveController saveController;
        private DashboardProjectLoadController loadController;

        internal DashboardProjectProtection(ProjectDataHandler projectDataHandler, DashboardBehaviour callbackHost)
        {
            this.projectDataHandler = projectDataHandler;
            this.callbackHost = callbackHost;
        }

        internal void Enable()
        {
            Instance = this;
            projectDataHandler.SaveProjectHandler = TrySave;
        }

        internal void Disable()
        {
            if (ReferenceEquals(Instance, this))
                Instance = null;

            if (projectDataHandler.SaveProjectHandler == TrySave)
                projectDataHandler.SaveProjectHandler = null;

            loadController?.Dispose();
            loadController = null;
            saveController?.Dispose();
            saveController = null;
        }

        private bool TrySave(string fileNamePrefix, string fileExtension)
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                return false;

            loadController?.Cancel();
            saveController ??= new DashboardProjectSaveController(projectDataHandler, fileNamePrefix, fileExtension, callbackHost);
            saveController.Show();
            return true;
        }

        internal bool TryOpen(string filePath, string projectFileName)
        {
            if (!DashboardingConfigurator.IsDashboardingEnabled)
                return false;

            loadController ??= new DashboardProjectLoadController(projectDataHandler, projectFileName);
            loadController.Show(filePath);
            return true;
        }

        internal void CompleteDownload(string requestId, bool succeeded)
        {
            saveController?.CompleteDownload(requestId, succeeded);
        }
    }
}
