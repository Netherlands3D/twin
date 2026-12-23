using System;
using Netherlands3D.Catalogs;
using Netherlands3D.Services;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI.Panels;
using UnityEngine.Events;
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
        private ICatalogItem item;

        public UnityEvent<ICatalogItem> OnClickItem = new();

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

        private void OnClick(ClickEvent evt)
        {
            if(item is ICatalogWithAuthorization catalogWithAuthorization && catalogWithAuthorization.StoredAuthorization == null) 
            {
                if(propertyPanelBehaviour == null)
                    propertyPanelBehaviour = ServiceLocator.GetService<PropertyPanelBehaviour>();
                propertyPanelBehaviour.SpawnPanel(item);
                return;
            }

            //if we click on the toggle we dont want to pass through it and also click the label.
            //this was done because the trickle down was not working specifically for this element
            if(toggle.worldBound.Contains(evt.position)) return; 
            
            OnClickItem.Invoke(item);
        }

        private void OnPropertyToggleValueChanged(ChangeEvent<bool> evt)
        {
            if(propertyPanelBehaviour == null)
                propertyPanelBehaviour = ServiceLocator.GetService<PropertyPanelBehaviour>();
            if (evt.newValue)
                propertyPanelBehaviour.SpawnPanel(item);
            else
                propertyPanelBehaviour.ClearActivePanel();
        }

        public void SetToggleVisible(bool visible)
        {
            toggle.EnableInClassList(UtilityClassConstants.HIDDEN, !visible);
        }
    }
}