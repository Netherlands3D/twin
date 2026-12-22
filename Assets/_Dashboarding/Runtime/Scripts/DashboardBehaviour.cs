using System;
using System.Collections;
using System.Collections.Generic;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.Panels;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace Netherlands3D.Dashboarding
{
    /// <summary>
    /// Controls Dashboarding activation, the temporary test override and the dashboard view.
    /// </summary>
    public class DashboardBehaviour : MonoBehaviour
    {
        private const string DashboardOpenClass = "app--dashboard-open";

        private InputService input;
        private FileOpenService fileOpenService;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private VisualElement appContainer;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private bool initialized;
        private bool isOpen;

        private DashboardHUD dashboardHud;
        private DashboardHeader dashboardHeader;
        private DashboardDataBinding dataBinding;
        private DashboardCsvPropertyData logoSource;
        private Texture2D logoTexture;

        private DashboardingProjectDataHandler dashboardingProjectDataHandler;
        private CsvLayerLoader csvLayerLoader;
        private DashboardTableBinding tableBinding;
        internal DashboardObjectBinding ObjectBinding { get; private set; }
        private DashboardMapStyling mapStyling;
        private Coroutine mapColorCoroutine;
        private readonly Dictionary<string, Color> mapColors = new(StringComparer.OrdinalIgnoreCase);
        private VisualElement paletteSource;
        private DashboardMapLayer selectedMapLayer;
        private VisualElement mapColorPanel;
        private VisualElement mapColorContent;
        private Label mapColorEmpty;
        private DropDown mapColorSelection;
        private VisualElement mapLegend;

        [SerializeField] private Functionality dashboardingFunctionality;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler();
            tableBinding = new DashboardTableBinding(dashboardHud);
        }

        private void Start()
        {
            appContainer = appRoot.Root;
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            input = ServiceLocator.GetService<InputService>();
            fileOpenService = App.FileOpen;
            initialized = true;
            dashboardingProjectDataHandler.Enable();
            Subscribe();
        }

        private void OnEnable()
        {
            csvLayerLoader.Enable();

            if (initialized)
            {
                dashboardingProjectDataHandler.Enable();
                Subscribe();
            }
        }

        private void Subscribe()
        {
            if (toggleDashboardAction != null) return;

            toggleDashboardAction = input.ToggleDashboardAction;
            toggleDashboardAction.performed += OnToggleDashboard;
            toolbarNavigation.OnDashboardClicked.AddListener(OpenDashboard);
            dashboardingFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
            dashboardingFunctionality.OnEnableFunctionality.AddListener(EnableWorkbookExtension);
            dashboardingFunctionality.OnDisableFunctionality.AddListener(DisableWorkbookExtension);
            if (dashboardingFunctionality.IsEnabled)
                EnableWorkbookExtension();
        }

        private IEnumerator ApplyMapColors()
        {
            while (isOpen && dashboardingFunctionality.IsEnabled)
            {
                yield return null;
                mapStyling.ApplyPendingColors();
            }
        }

        private void OnMapStylesResolved(CustomStyleResolvedEvent evt)
        {
            if (!isOpen || !dashboardingFunctionality.IsEnabled)
                return;

            if (DashboardColors.Read(evt.customStyle, mapColors))
                OnMapDataChanged();
        }

        private void OnMapDataChanged()
        {
            if (!isOpen || !dashboardingFunctionality.IsEnabled)
                return;

            DashboardColors.SetSegmentColors(ObjectBinding?.HasData == true ? ObjectBinding.HousingSegments : Array.Empty<string>(), mapColors);
            DashboardColors.SetPhaseColors(ObjectBinding?.HasData == true ? ObjectBinding.AvailablePhases : Array.Empty<string>(), mapColors);

            RefreshMapColors();
            RefreshMapLegend();
        }

        private void OnMapLayerChanged(int index)
        {
            if (!isOpen || !dashboardingFunctionality.IsEnabled)
                return;

            selectedMapLayer = (DashboardMapLayer)Math.Max(0, index);
            RefreshMapColors();
            RefreshMapLegend();
        }

        private void RefreshMapColors() => mapStyling?.Update(selectedMapLayer,
            isOpen && ObjectBinding?.HasData == true && DashboardColors.HasMapColors(mapColors) ? mapColors : null);

        private void RefreshMapLegend()
        {
            mapLegend.Clear();
            var hasData = ObjectBinding?.HasData == true;
            var hasLinkedObjects = hasData && (ObjectBinding.Objects.Count > 0 || ObjectBinding.ObjObjects.Count > 0 || ObjectBinding.GlbObjects.Count > 0);
            mapColorEmpty.text = hasData ? "Geen 3D-objecten gekoppeld aan de dashboardgegevens." : "Geen gegevens beschikbaar";
            mapColorContent.EnableInClassList(UtilityClassConstants.HIDDEN, !hasLinkedObjects);
            mapColorEmpty.EnableInClassList(UtilityClassConstants.HIDDEN, hasLinkedObjects);
            if (!hasLinkedObjects || !DashboardColors.HasMapColors(mapColors))
                return;

            switch (selectedMapLayer)
            {
                case DashboardMapLayer.Base:
                    AddMapLegendEntry("base", "Basiskleur / geen data");
                    break;
                case DashboardMapLayer.Segment:
                    foreach (var segment in ObjectBinding.HousingSegments)
                    {
                        var key = DashboardColors.SegmentKey(segment);
                        AddMapLegendEntry(key, "Meest " + segment);
                    }
                    break;
                case DashboardMapLayer.Dwellings:
                    AddMapLegendEntry("low", "Minder dan 300 woningen");
                    AddMapLegendEntry("medium", "300 tot en met 599 woningen");
                    AddMapLegendEntry("high", "Vanaf 600 woningen");
                    break;
                case DashboardMapLayer.Phase:
                    foreach (var phase in ObjectBinding.AvailablePhases)
                        AddMapLegendEntry(DashboardColors.PhaseKey(phase), phase);
                    break;
            }
            if (selectedMapLayer != DashboardMapLayer.Base)
                AddMapLegendEntry("base", "Geen bruikbare data");
        }

        private void AddMapLegendEntry(string key, string text) => ChartUtility.AddLegendEntry(mapLegend, "dashboard-map-layers", text, mapColors[key]);

        private void OnDisable()
        {
            CloseDashboard();
            if (ObjectBinding != null)
            {
                ObjectBinding.Dispose();
                ObjectBinding = null;
            }
            if (initialized)
                dashboardingProjectDataHandler.Disable();
            csvLayerLoader.Disable();

            if (initialized && toggleDashboardAction != null)
            {
                toggleDashboardAction.performed -= OnToggleDashboard;
                toggleDashboardAction = null;
                toolbarNavigation.OnDashboardClicked.RemoveListener(OpenDashboard);
                dashboardingFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
                dashboardingFunctionality.OnEnableFunctionality.RemoveListener(EnableWorkbookExtension);
                dashboardingFunctionality.OnDisableFunctionality.RemoveListener(DisableWorkbookExtension);
                DisableWorkbookExtension();
            }
            if (dashboardHud != null)
                appRoot.UnregisterHUD(dashboardHud);
        }

        private void EnableWorkbookExtension() => fileOpenService.AddSupportedDragAndDropExtention("xlsx");

        private void DisableWorkbookExtension() => fileOpenService.RemoveSupportedDragAndDropExtention("xlsx");

        private void RefreshProjectTitle()
        {
            dashboardHeader.SetProjectTitle(dataBinding.Data?.ProjectTitle);
            SetLogoSource(dataBinding.Data != null ? dataBinding.Source : null);
        }

        private void SetLogoSource(DashboardCsvPropertyData source)
        {
            if (ReferenceEquals(logoSource, source))
                return;

            if (logoSource != null)
                logoSource.OnLogoFileChanged.RemoveListener(RefreshLogo);

            logoSource = source;
            if (logoSource != null)
                logoSource.OnLogoFileChanged.AddListener(RefreshLogo);

            RefreshLogo(logoSource?.LogoFile);
        }

        private void RefreshLogo(Uri logoFile)
        {
            dashboardHeader.SetLogo(null);
            if (logoTexture != null)
            {
                Destroy(logoTexture);
                logoTexture = null;
            }

            if (logoFile == null)
                return;

            if (DashboardLogoLoader.TryLoad(logoFile, out logoTexture))
                dashboardHeader.SetLogo(logoTexture);
            else
                Debug.LogWarning("Het dashboardlogo kan niet worden geladen. Kies een geldig PNG- of JPG-bestand.");
        }

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            var enable = !dashboardingFunctionality.IsEnabled;
            dashboardingFunctionality.IsEnabled = enable;
        }

        private void InitializeDashboard()
        {
            dashboardHud = new DashboardHUD();
            dashboardHeader = dashboardHud.Q<DashboardHeader>();
            tableBinding = new DashboardTableBinding(dashboardHud);
            ObjectBinding = new DashboardObjectBinding(App.Layers, dashboardingFunctionality);
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            paletteSource = dashboardHud.Q("HousingBlockChart");
            mapColorPanel = dashboardHud.Q("DashboardMapColors");
            mapColorContent = mapColorPanel.Q("MapColorContent");
            mapColorEmpty = mapColorPanel.Q<Label>("MapColorEmpty");
            mapColorSelection = mapColorPanel.Q<DropDown>("ColorMode");
            mapLegend = mapColorPanel.Q("ColorLegend");
            // The NL3D dropdown's text style is available after its UXML has been deserialized.
            mapColorSelection.SetValue(0);
            appRoot.RegisterHUD(dashboardHud);
            dashboardHud.PlaceBehind(appRoot.Root.Q<SnackbarPanel>());
        }

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardingFunctionality.IsEnabled || isOpen) return;

            if (dashboardHud == null)
                InitializeDashboard();
            isOpen = true;
            closeButton.clicked += CloseDashboard;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed.AddListener(OnMapDataChanged);
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            ObjectBinding.Enable();
            tableBinding.Enable();
            dataBinding = new DashboardDataBinding(App.Layers);
            dataBinding.Changed.AddListener(RefreshProjectTitle);
            dataBinding.Changed.AddListener(RefreshTables);
            RefreshProjectTitle();
            RefreshTables();
            mapColorCoroutine = StartCoroutine(ApplyMapColors());
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            if (mapColorCoroutine != null)
            {
                StopCoroutine(mapColorCoroutine);
                mapColorCoroutine = null;
            }
            closeButton.clicked -= CloseDashboard;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            paletteSource.UnregisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            mapColorSelection.DropDownValueChanged.RemoveListener(OnMapLayerChanged);
            ObjectBinding.Changed.RemoveListener(OnMapDataChanged);
            mapStyling.Dispose();
            mapStyling = null;
            tableBinding.Disable();
            ObjectBinding.Disable();
            dataBinding.Changed.RemoveListener(RefreshProjectTitle);
            dataBinding.Changed.RemoveListener(RefreshTables);
            dataBinding.Dispose();
            dataBinding = null;
            tableBinding.ShowData(null);
            SetLogoSource(null);
        }

        private void RefreshTables() => tableBinding.ShowData(dataBinding.Data);
    }
}
