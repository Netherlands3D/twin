using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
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

        [SerializeField] private Functionality dashboardingFunctionality;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler();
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

            foreach (var key in mapColors.Keys.Where(key => key.StartsWith("segment:", StringComparison.Ordinal)).ToArray())
                mapColors.Remove(key);

            if (ObjectBinding?.HasData == true)
            {
                foreach (var segment in ObjectBinding.HousingSegments)
                    mapColors[DashboardColors.SegmentKey(segment)] = DashboardColors.GetColor(segment, mapColors);
            }
            RefreshMapColors();
        }

        private void RefreshMapColors() => mapStyling?.Update(DashboardMapLayer.Base,
            isOpen && ObjectBinding?.HasData == true && DashboardColors.HasMapColors(mapColors) ? mapColors : null);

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
            appRoot.RegisterHUD(dashboardHud);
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
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            ObjectBinding.Enable();
            tableBinding.Enable();
            dataBinding = new DashboardDataBinding(App.Layers);
            dataBinding.Changed.AddListener(RefreshProjectTitle);
            RefreshProjectTitle();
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
            ObjectBinding.Changed.RemoveListener(OnMapDataChanged);
            mapStyling.Dispose();
            mapStyling = null;
            tableBinding.Disable();
            ObjectBinding.Disable();
            dataBinding.Changed.RemoveListener(RefreshProjectTitle);
            dataBinding.Dispose();
            dataBinding = null;
            SetLogoSource(null);
        }
    }
}
