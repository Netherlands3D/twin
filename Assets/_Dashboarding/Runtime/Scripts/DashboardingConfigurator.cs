using Netherlands3D.Twin.Functionalities;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingConfigurator
    {
        internal static Functionality Dashboarding { get; private set; }
        internal static bool IsDashboardingEnabled => Dashboarding?.IsEnabled == true;

        public static void Initialize(Functionality dashboardingFunctionality)
        {
            Dashboarding = dashboardingFunctionality;
        }
    }
}
