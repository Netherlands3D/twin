using System;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Twin.Layers.LayerTypes;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI_Toolkit.Scripts;
using Netherlands3D.UI_Toolkit.Scripts.Panels;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.Web.Extensions;
using UnityEngine;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using ListView = Netherlands3D.UI.Components.ListView;

namespace Netherlands3D.UI.Panels
{
    [UxmlElement, InspectorPanel]
    public partial class AssetLibraryPanel : BaseInspectorContentPanel
    {
        public override string Title => "Bibliotheek";
        
        private AssetLibrary.AssetLibrary assetLibrary;
        private ListView listView;
        private Breadcrumb breadcrumb;
        private Button importButton;
        
        public AssetLibraryPanel(){}
        public AssetLibraryPanel(AssetLibrary.AssetLibrary assetLibrary) : this()
        {
            this.assetLibrary = assetLibrary;
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            listView = this.Q<ListView>();
            breadcrumb = this.Q<Breadcrumb>();
            importButton = this.Q<Button>("ImportButton");
            importButton.RegisterCallback<ClickEvent>(ImportAssets);
           

            // Virtualization and selection
            listView.virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
            listView.selectionType = SelectionType.Multiple;

            listView.makeItem = MakeListViewItem;
            listView.bindItem = BindListViewItem;
            listView.unbindItem = UnBindListViewItem;
            breadcrumb.CrumbClicked += OnBreadcrumbClicked;

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                LoadCatalog(assetLibrary.Catalog);
            });
            listView.selectionChanged += objects =>
            {
                var items = listView.itemsSource.Cast<ICatalogItem>().ToList();

                var validIndices = listView.selectedIndices
                    .Where(i => IsImportable(items[i]))
                    .ToList();

                if (validIndices.Count != listView.selectedIndices.Count())
                {
                    listView.SetSelection(validIndices);
                    return;
                }

                UpdateImportButton();
            };
        }

        public async void LoadCatalog(ICatalog catalog)
        {
            breadcrumb.ClearCrumbs();
            listView.ClearSelection();

            // TODO: Until we officially support pagination - set the page limit to the max of 1000
            var pagination = new Pagination(0, 1000);
            
            var catalogItemCollection = await catalog.BrowseAsync(pagination);
            await OpenFolder("Bibliotheek", catalogItemCollection);
        }

        private async Task OpenFolder(string title, ICatalogItemCollection catalogItemCollection)
        {
            breadcrumb.AddCrumb(title, catalogItemCollection);
            listView.ClearSelection();
            await LoadItemsIntoListView(catalogItemCollection);
        }

        private async void OnBreadcrumbClicked(int _, Breadcrumb.Crumb crumb)
        {
            listView.ClearSelection();
            await LoadItemsIntoListView(crumb.Target as ICatalogItemCollection);
        }

        private async Task LoadItemsIntoListView(ICatalogItemCollection catalogItemCollection)
        {
            var currentCatalogItems = await catalogItemCollection.GetItemsAsync();

            listView.itemsSource = currentCatalogItems.ToList();
            listView.RefreshItems();
        }

        private VisualElement MakeListViewItem()
        { 
            var assetLibraryListViewItem = new AssetLibraryListViewItem();
            var listViewItem = new ListViewItem(assetLibraryListViewItem);
            return listViewItem;
        }

        private void ImportAssets(ClickEvent evt)
        {
            var selectedItems = listView.selectedItems
                .Cast<ICatalogItem>()
                .ToList();

            foreach (var item in selectedItems)
            {
                switch (item)
                {
                    case RecordItem recordItem: assetLibrary.Load(recordItem); 
                        break;
                    case DataService dataService: assetLibrary.Trigger(dataService);
                        break;
                    default:
                        Debug.LogError(
                            $"Tried to open catalog item with type {item.GetType().Name}, but this is not a record item"
                        );
                        break;
                }
            }
        }

        private bool IsImportable(ICatalogItem catalogItem)
        {
            return  catalogItem is RecordItem || catalogItem is DataService;
        }

        private void UpdateImportButton()
        {
            var selectedItems = listView.selectedItems
                .Cast<ICatalogItem>()
                .ToList();
            
            importButton.EnableInClassList(UtilityClassConstants.HIDDEN, selectedItems.Count == 0);
        }

        private void BindListViewItem(VisualElement item, int index)
        {
            AssetLibraryListViewItem assetItem = item.Q<AssetLibraryListViewItem>();
            ICatalogItem catalogItem = listView.itemsSource[index] as ICatalogItem;
            assetItem.SetCatalogItem(catalogItem);
            assetItem.LabelText = catalogItem.Title;
            assetItem.OnClickItem.AddListener(OnClick);
            
            var icon = catalogItem switch
            {
                ICatalogItemCollection => IconImage.FOLDER,
                ICatalog => IconImage.LIBRARY,
                _ => IconImage.MAP
            };

            if (catalogItem is ICatalogWithAuthorization catalogWithAuthorization)
            {
                bool isCredentialsNeeded = catalogWithAuthorization.StoredAuthorization == null;
                item.EnableInClassList("credentials-needed", isCredentialsNeeded);
                assetItem.SetToggleVisible(isCredentialsNeeded);
                
            }
            else
            {
                item.EnableInClassList("credentials-needed", false);
                assetItem.SetToggleVisible(false);
            }

            RecordItem recordItem = catalogItem as RecordItem;
            if(recordItem != null)
            {
                if (recordItem.Url != null)
                {
                    if (recordItem.Url.IsRemoteAsset())
                        icon = IconImage.LINK;
                    else
                    {
                        string prefabId = recordItem.Url.AbsolutePath.Trim('/');
                        icon = LayerTypeSpriteLibrary.GetIconImage(prefabId);
                    }
                }
                else
                {
                    //todo add a type of icon when this is happening
                    icon = IconImage.WARNING;
                }
            }

            assetItem.Image = icon;
            item.userData = catalogItem;
        }
        
        private void UnBindListViewItem(VisualElement item, int index)
        {
            AssetLibraryListViewItem assetItem = item.Q<AssetLibraryListViewItem>();
            assetItem.OnClickItem.RemoveListener(OnClick);
        }

        private async void OnClick(ICatalogItem item)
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
                            
                    await OpenFolder(catalog.Title, await catalog.BrowseAsync());
                    break;
                }

                case ICatalogItemCollection collection:
                {
                    await OpenFolder(item.Title, collection);
                    break;
                }
            }
        }
    }
}
