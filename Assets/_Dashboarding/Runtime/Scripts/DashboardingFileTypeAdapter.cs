using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingFileTypeAdapter
    {

        internal static bool CanImportCsv()
        {
            if (DashboardingConfigurator.IsDashboardingEnabled)
                return true;

            App.Snackbar.DisplayError("CSV-import is niet beschikbaar.");
            return false;
        }
        
    }
}
