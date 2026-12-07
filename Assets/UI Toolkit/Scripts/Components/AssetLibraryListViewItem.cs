using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using Netherlands3D.UI.ExtensionMethods;
using UnityEngine.UIElements;

namespace Netherlands3D.UI.Components
{
    [UxmlElement]
    public partial class AssetLibraryListViewItem : VisualElement
    {
        private Icon icon;
        private Label label;
        private Toggle toggle;

        public string LabelText
        {
            get => label.text;
            set => label.text = value;
        }

        public string Image
        {
            get => icon.Image;
            set => icon.Image = value;
        }     
        
        public AssetLibraryListViewItem()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            icon = this.Q<Icon>();
            label = this.Q<Label>();
            toggle = this.Q<Toggle>("PropertyToggle");
            Image = IconImage.OBJECT;
        }

        public void SetToggleVisible(bool visible)
        {
            toggle.EnableInClassList(UtilityClassConstants.HIDDEN, !visible);
        }
    }
}