using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Layers.LayerTypes;
using Netherlands3D.UI_Toolkit.Scripts;

namespace Netherlands3D.Dashboarding
{
    public class DashboardingConfigurator
    {
        internal static Functionality Dashboarding { get; private set; }
        internal static bool IsDashboardingEnabled => Dashboarding?.IsEnabled == true;

        public static void Initialize(Functionality dashboardingFunctionality)
        {
            LayerTypeSpriteLibrary.RegisterIconByProperty<DashboardCsvPropertyData>(IconImage.CSV);
            LayerTypeSpriteLibrary.RegisterIconByProperty<CartesianTileSubObjectColorPropertyData>(IconImage.CSV);

            Dashboarding = dashboardingFunctionality;
        }
    }
}
