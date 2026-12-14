using Netherlands3D.Services;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.Dashboarding.UI;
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

        private DashboardingProjectDataHandler dashboardingProjectDataHandler;
        private CsvLayerLoader csvLayerLoader;
        private DashboardTableBinding tableBinding;
        internal DashboardObjectBinding ObjectBinding { get; private set; }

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
            dashboardingFunctionality.OnFunctionalityChanged.AddListener(UpdateWorkbookExtension);
            UpdateWorkbookExtension(dashboardingFunctionality);
        }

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
                dashboardingFunctionality.OnFunctionalityChanged.RemoveListener(UpdateWorkbookExtension);
                if (fileOpenService != null)
                    fileOpenService.RemoveSupportedDragAndDropExtention("xlsx");
            }
            if (dashboardHud != null)
                appRoot.UnregisterHUD(dashboardHud);
        }

        private void UpdateWorkbookExtension(Functionality functionality)
        {
            if (functionality.IsEnabled)
                fileOpenService.AddSupportedDragAndDropExtention("xlsx");
            else
                fileOpenService.RemoveSupportedDragAndDropExtention("xlsx");
        }

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            var enable = !dashboardingFunctionality.IsEnabled;
            dashboardingFunctionality.IsEnabled = enable;
        }

        private void InitializeDashboard()
        {
            dashboardHud = new DashboardHUD();
            tableBinding = new DashboardTableBinding(dashboardHud);
            ObjectBinding = new DashboardObjectBinding(App.Layers, dashboardingFunctionality);
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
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
            ObjectBinding.Enable();
            tableBinding.Enable();
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            closeButton.clicked -= CloseDashboard;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            tableBinding.Disable();
            ObjectBinding.Disable();
        }
    }
}
