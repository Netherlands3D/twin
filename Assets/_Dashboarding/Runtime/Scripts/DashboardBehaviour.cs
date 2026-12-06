using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Services;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Twin.Projects;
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
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private VisualElement appContainer;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private bool initialized;
        private bool isOpen;

        private DashboardHUD dashboardHud;

        private DashboardingProjectDataHandler dashboardingProjectDataHandler;
        private CsvLayerLoader csvLayerLoader;
        private DashboardTableBinding tableBinding;
        internal DashboardObjectBinding ObjectBinding { get; private set; }
        private DashboardMapStyling mapStyling;
        private readonly Dictionary<string, Color> mapColors = new(StringComparer.OrdinalIgnoreCase);
        private VisualElement paletteSource;

        [SerializeField] private ProjectDataHandler projectDataHandler;
        [SerializeField] private Functionality dashboardingFunctionality;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            dashboardHud = new DashboardHUD();
            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler(projectDataHandler);
            tableBinding = new DashboardTableBinding(dashboardHud, projectDataHandler);
        }

        private void Start()
        {
            appContainer = appRoot.Root;
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            paletteSource = dashboardHud.Q("HousingBlockChart");
            input = ServiceLocator.GetService<InputService>();
            initialized = true;
            dashboardingProjectDataHandler.Enable();
            Subscribe();
        }

        private void OnEnable()
        {
            appRoot.RegisterHUD(dashboardHud);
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
            toolbarNavigation.OnDashboardClicked += OpenDashboard;
            closeButton.clicked += CloseDashboard;
            dashboardingFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
            ObjectBinding = new DashboardObjectBinding(App.Layers, projectDataHandler, dashboardingFunctionality);
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed += OnMapDataChanged;
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            OnMapDataChanged();
        }

        private void LateUpdate() => mapStyling?.ApplyPendingColors();

        private void OnMapStylesResolved(CustomStyleResolvedEvent evt)
        {
            if (DashboardColors.Read(evt.customStyle, mapColors))
                OnMapDataChanged();
        }

        private void OnMapDataChanged()
        {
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
            paletteSource?.UnregisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            mapStyling?.Dispose();
            mapStyling = null;
            if (ObjectBinding != null)
                ObjectBinding.Changed -= OnMapDataChanged;
            ObjectBinding?.Dispose();
            ObjectBinding = null;
            if (initialized)
                dashboardingProjectDataHandler.Disable();
            csvLayerLoader.Disable();

            if (initialized && toggleDashboardAction != null)
            {
                toggleDashboardAction.performed -= OnToggleDashboard;
                toggleDashboardAction = null;
                toolbarNavigation.OnDashboardClicked -= OpenDashboard;
                closeButton.clicked -= CloseDashboard;
                dashboardingFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
            }
            CloseDashboard();
            appRoot.UnregisterHUD(dashboardHud);
        }

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            var enable = !dashboardingFunctionality.IsEnabled;
            dashboardingFunctionality.IsEnabled = enable;
        }

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardingFunctionality.IsEnabled || isOpen) return;

            isOpen = true;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            tableBinding.Enable();
            RefreshMapColors();
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            tableBinding.Disable();
            RefreshMapColors();
        }
    }
}
