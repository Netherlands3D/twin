using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingFileTypeAdapter
    {

        internal static bool CanImportCsv(string format = "CSV")
        {
            if (DashboardingConfigurator.IsDashboardingEnabled)
                return true;

            App.Snackbar.DisplayError($"{format}-import is niet beschikbaar.");
            return false;
        }

    }
}
