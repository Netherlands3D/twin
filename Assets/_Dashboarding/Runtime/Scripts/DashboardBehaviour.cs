using System;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Configuration;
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

        [SerializeField] private Configuration configuration;
        [SerializeField] private Functionality dashboardFunctionality;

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
        private DashboardingFileTypeAdapter dashboardingFileTypeAdapter;
        
        [SerializeField] private ProjectDataHandler projectDataHandler;
        [SerializeField] private Functionality dashboardingFunctionality;

        private void Awake()
        {
            dashboardHud = new DashboardHUD();
            appRoot = App.UIRoot;
            appRoot.RegisterHUD(dashboardHud);

            DashboardingConfigurator.Initialize(dashboardingFunctionality);
            dashboardingFileTypeAdapter = new DashboardingFileTypeAdapter();
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler(projectDataHandler);
        }

        private void Start()
        {
            appContainer = appRoot.Root;
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            input = ServiceLocator.GetService<InputService>();
            initialized = true;
            Subscribe();
        }

        private void OnEnable()
        {
            dashboardingProjectDataHandler.Enable();
            
            if (initialized)
                Subscribe();
        }

        private void Subscribe()
        {
            if (toggleDashboardAction != null) return;

            toggleDashboardAction = input.ToggleDashboardAction;
            toggleDashboardAction.performed += OnToggleDashboard;
            toolbarNavigation.OnDashboardClicked += OpenDashboard;
            closeButton.clicked += CloseDashboard;
            dashboardFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
        }

        private void OnDisable()
        {
            dashboardingProjectDataHandler.Disable();
            
            if (!initialized || toggleDashboardAction == null) return;

            toggleDashboardAction.performed -= OnToggleDashboard;
            toggleDashboardAction = null;
            toolbarNavigation.OnDashboardClicked -= OpenDashboard;
            closeButton.clicked -= CloseDashboard;
            dashboardFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
            CloseDashboard();
            appRoot.UnregisterHUD(dashboardHud);
        }

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            // The WebGL test override changes permission and Dashboarding together for this session only.
            var enable = !dashboardFunctionality.IsEnabled;
            dashboardFunctionality.IsEnabled = enable;
        }

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardFunctionality.IsEnabled || isOpen) return;

            isOpen = true;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            // appRoot.SetDashboardVisible(true);
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
        }
    }
}
