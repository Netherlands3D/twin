using Netherlands3D.UI.ExtensionMethods;
using UnityEngine.UIElements;

namespace Netherlands3D.Dashboarding.UI
{
    [UxmlElement]
    public partial class DashboardHeader : VisualElement
    {
        public DashboardHeader()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");
        }
    }
}
