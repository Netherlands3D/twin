using System.Collections.Generic;
using System.IO;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers.ExtensionMethods;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.Projects;
using Netherlands3D.UI.ExtensionMethods;
using Netherlands3D.UI.Panels;
using UnityEngine.UIElements;
using Button = Netherlands3D.UI.Components.Button;

namespace Netherlands3D.Dashboarding.UI.Panels
{
    [UxmlElement]
    [PropertySection(typeof(DashboardCsvPropertyData), PropertySectionCategory.Settings)]
    public partial class DashboardLogoPropertySection : VisualElement, IVisualizationWithPropertyData
    {
        private readonly Button importButton;
        private readonly Label fileName;
        private readonly ErrorPanelContent errorPanel;
        private FileOpenService fileOpen;
        private DashboardCsvPropertyData propertyData;
        private bool awaitingFile;

        public DashboardLogoPropertySection()
        {
            this.CloneComponentTree("Panels");
            this.AddComponentStylesheet("Panels");

            importButton = this.Q<Button>("ImportLogo");
            fileName = this.Q<Label>("LogoFileName");
            errorPanel = this.Q<ErrorPanelContent>();
            errorPanel.Hide();
            importButton.clicked += StartImport;
            RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            RegisterCallback<DetachFromPanelEvent>(OnDetachFromPanel);
        }

        public void LoadProperties(List<LayerPropertyData> properties)
        {
            propertyData = properties.Get<DashboardCsvPropertyData>();
            RefreshFileName();
        }

        private void OnAttachToPanel(AttachToPanelEvent evt)
        {
            if (evt.destinationPanel.contextType != ContextType.Player)
                return;

            fileOpen = App.FileOpen;
            fileOpen.onFilesSelected.AddListener(ImportLogo);
        }

        private void OnDetachFromPanel(DetachFromPanelEvent evt)
        {
            awaitingFile = false;
            if (fileOpen != null)
                fileOpen.onFilesSelected.RemoveListener(ImportLogo);
        }

        private void RefreshFileName()
        {
            var hasLogo = propertyData.LogoFile != null;
            fileName.text = hasLogo ? Path.GetFileName(propertyData.LogoFile.LocalPath) : "Geen logo toegevoegd.";
            importButton.LabelText = hasLogo ? "Logo vervangen" : "Logo toevoegen";
        }

        private void StartImport()
        {
            if (propertyData == null || !DashboardingConfigurator.IsDashboardingEnabled)
                return;

            errorPanel.Hide();
            awaitingFile = true;
            fileOpen.OpenFile("png,jpg");
        }

        private void ImportLogo(string path)
        {
            if (!awaitingFile)
                return;

            awaitingFile = false;
            if (propertyData == null || !DashboardingConfigurator.IsDashboardingEnabled || string.IsNullOrEmpty(path))
                return;

            path = path.TrimEnd(',');
            var uri = AssetUriFactory.CreateProjectAssetUri(path);
            if (!DashboardLogoLoader.TryLoad(uri, out var texture))
            {
                errorPanel.Show();
                return;
            }

            UnityEngine.Object.Destroy(texture);
            propertyData.LogoFile = uri;
            RefreshFileName();
            errorPanel.Hide();
        }
    }
}
