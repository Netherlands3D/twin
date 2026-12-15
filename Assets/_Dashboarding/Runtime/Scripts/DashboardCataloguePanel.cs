using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Tools;
using Netherlands3D.UI.Panels;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;
using ListView = Netherlands3D.UI.Components.ListView;

namespace Netherlands3D.Dashboarding
{
    internal sealed class DashboardCataloguePanel
    {
        private readonly DashboardProjectCatalogue catalogue = new();
        private readonly Action<Uri> openProject;
        private InMemoryCatalog libraryRoot;
        private Tool libraryTool;
        private AssetLibraryPanel panel;
        private ListView list;
        private Button importButton;
        private string importLabel;
        private string importTooltip;

        internal DashboardCataloguePanel(Action<Uri> openProject)
        {
            this.openProject = openProject;
        }

        internal void Enable()
        {
            var assetLibrary = App.Layers.AssetLibrary;
            libraryRoot = assetLibrary.Catalog;
            assetLibrary.Import(catalogue);
            libraryTool = App.Tools.GetTool(ToolType.AssetLibrary);
            libraryTool.onOpen.AddListener(BindPanel);
            libraryTool.onClose.AddListener(UnbindPanel);
            if (libraryTool.IsOpen)
                BindPanel();
        }

        internal void Disable()
        {
            if (libraryTool == null)
                return;

            UnbindPanel();
            libraryTool.onOpen.RemoveListener(BindPanel);
            libraryTool.onClose.RemoveListener(UnbindPanel);
            libraryTool = null;
            libraryRoot.Remove(catalogue.Id);
            libraryRoot = null;
        }

        private void BindPanel()
        {
            UnbindPanel();
            panel = App.UIRoot.Root.Q<AssetLibraryPanel>();
            list = panel?.Q<ListView>("ItemListView");
            importButton = panel?.Q<Button>("ImportButton");
            if (list == null || importButton == null)
                return;

            importLabel = importButton.LabelText;
            importTooltip = importButton.tooltip;
            list.selectionChanged += UpdateImportLabel;
            // Handle dashboard actions before the shared button dispatches generic asset imports.
            panel.RegisterCallback<ClickEvent>(OnImportClicked, TrickleDown.TrickleDown);
            panel.RegisterCallback<NavigationSubmitEvent>(OnImportSubmitted, TrickleDown.TrickleDown);
        }

        private void UnbindPanel()
        {
            if (list != null && importButton != null)
            {
                list.selectionChanged -= UpdateImportLabel;
                importButton.LabelText = importLabel;
                importButton.tooltip = importTooltip;
                panel.UnregisterCallback<ClickEvent>(OnImportClicked, TrickleDown.TrickleDown);
                panel.UnregisterCallback<NavigationSubmitEvent>(OnImportSubmitted, TrickleDown.TrickleDown);
            }

            panel = null;
            list = null;
            importButton = null;
        }

        private void UpdateImportLabel(IEnumerable<object> selection)
        {
            var project = selection.OfType<DashboardProjectItem>().FirstOrDefault();
            importButton.LabelText = project == null ? importLabel : "Project openen";
            importButton.tooltip = project?.Description ?? importTooltip;
        }

        private void OnImportClicked(ClickEvent evt) => HandleImport(evt);
        private void OnImportSubmitted(NavigationSubmitEvent evt) => HandleImport(evt);

        private void HandleImport(EventBase evt)
        {
            if (evt.target is not VisualElement target || (target != importButton && !importButton.Contains(target)))
                return;

            var selection = list.selectedItems.ToArray();
            var project = selection.OfType<DashboardProjectItem>().FirstOrDefault();
            if (project == null)
                return;

            evt.StopImmediatePropagation();
            if (selection.Length != 1)
            {
                App.Snackbar.DisplayError("Selecteer één dashboardproject om te openen.");
                return;
            }

            openProject(project.ProjectUri);
        }
    }
}
