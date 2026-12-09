using System;
using Netherlands3D.Catalogs;
using Netherlands3D.Services;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI.Panels;
using UnityEngine.UIElements;

namespace Netherlands3D.UI.Components
{
    [UxmlElement]
    public partial class AssetLibraryListViewItem : VisualElement
    {
        private Icon icon;
        private Label label;
        private Toggle toggle;
        private PropertyPanelBehaviour propertyPanelBehaviour;
        private Type panelType;
        private ICatalogItem item;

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

        public void SetPanelType(Type panelType)
        {
            this.panelType = panelType;
        }

        public void SetCatalogItem(ICatalogItem item)
        {
            this.item = item;
        }
        
        public AssetLibraryListViewItem()
        {
            this.CloneComponentTree("Components");
            this.AddComponentStylesheet("Components");

            icon = this.Q<Icon>();
            label = this.Q<Label>();
            toggle = this.Q<Toggle>("PropertyToggle");
            Image = IconImage.OBJECT;
            toggle.RegisterValueChangedCallback(OnPropertyToggleValueChanged);
            RegisterCallback<ClickEvent>(OnClick);
        }

        private async void OnClick(ClickEvent evt)
        {
            switch (item)
            {
                case ICatalog catalog:
                {                  
                    // if(catalog is ICatalogWithAuthorization catalogWithAuthorization)
                    //     if (catalogWithAuthorization.StoredAuthorization == null)
                    //         listView.EmptyText = "vereist authorisatie";
                    //     else
                    //         listView.SetEmptyTextToDefault();
                            
                    //await OpenFolder(catalog.Title, await catalog.BrowseAsync());
                    break;
                }

                case ICatalogItemCollection collection:
                {
                    //await OpenFolder(item.Title, collection);
                    break;
                }
            }
        }

        private void OnPropertyToggleValueChanged(ChangeEvent<bool> evt)
        {
            if(propertyPanelBehaviour == null)
                propertyPanelBehaviour = ServiceLocator.GetService<PropertyPanelBehaviour>();
            if (evt.newValue)
                propertyPanelBehaviour.SpawnPanel(panelType);
            else
                propertyPanelBehaviour.ClearActivePanel();
        }

        public void SetToggleVisible(bool visible)
        {
            toggle.EnableInClassList(UtilityClassConstants.HIDDEN, !visible);
        }
    }
}