using Netherlands3D.Catalogs;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.UI.ExtensionMethods;
using UnityEngine.UIElements;

namespace Netherlands3D.UI.Panels
{
    [UxmlElement]
    [PropertySection(typeof(ICatalogWithAuthorization), PropertySectionCategory.Information)]
    public partial class CatalogPropertySection : VisualElement
    {
        public CatalogPropertySection()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");
        }
    }
}