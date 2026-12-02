using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;

namespace Netherlands3D.Dashboarding
{
    public class DashboardFileTypeAdapter
    {
        private static Functionality dashboardingFunctionality;
        
        public DashboardFileTypeAdapter(Functionality dashboardingFunctionality)
        {
            DashboardFileTypeAdapter.dashboardingFunctionality = dashboardingFunctionality;
        }

        internal static bool CanImportCsv()
        {
            if (dashboardingFunctionality.IsEnabled)
                return true;

            App.Snackbar.DisplayError("CSV-import is niet beschikbaar.");
            return false;
        }
        
    }
}
