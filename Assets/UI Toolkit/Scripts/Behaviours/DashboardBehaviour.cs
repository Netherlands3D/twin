using Netherlands3D.Services;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace Netherlands3D.UI_Toolkit.Scripts.Behaviours
{
    /// <summary>
    /// Controls Dashboarding activation, the temporary test override and the dashboard view.
    /// </summary>
    [RequireComponent(typeof(AppRootBehaviour))]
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

        private void Start()
        {
            appRoot = GetComponent<AppRootBehaviour>();
            appContainer = appRoot.Root;
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = appRoot.Root.Q<Button>("CloseDashboard");
            input = ServiceLocator.GetService<InputService>();
            initialized = true;
            Subscribe();
        }

        private void OnEnable()
        {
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
            if (!initialized || toggleDashboardAction == null) return;

            toggleDashboardAction.performed -= OnToggleDashboard;
            toggleDashboardAction = null;
            toolbarNavigation.OnDashboardClicked -= OpenDashboard;
            closeButton.clicked -= CloseDashboard;
            dashboardFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
            CloseDashboard();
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
            appRoot.SetDashboardVisible(true);
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetDashboardVisible(false);
        }
    }
}
