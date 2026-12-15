using System;
using System.Collections;
using System.IO;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Projects;
using Netherlands3D.UI.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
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
        private Uri startupProjectUri;
        private ProjectDataHandler startupProjectHandler;
        private bool startupProjectReady;
        private bool invalidStartupLink;

        [SerializeField] private Functionality dashboardingFunctionality;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            dashboardHud = new DashboardHUD();
            dashboardHeader = dashboardHud.Q<DashboardHeader>();
            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler();

            try
            {
                startupProjectUri = DashboardProjectLink.FromViewerUrl(Application.absoluteURL);
                if (startupProjectUri != null)
                {
                    startupProjectHandler = ProjectDataHandler.Instance;
                    startupProjectHandler.OnLoadCompleted.AddListener(OnStartupProjectReady);
                }
            }
            catch (FormatException)
            {
                invalidStartupLink = true;
            }
        }

        private void Start()
        {
            appContainer = appRoot.Root;
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            input = ServiceLocator.GetService<InputService>();
            fileOpenService = App.FileOpen;
            initialized = true;
            dashboardingProjectDataHandler.Enable();
            Subscribe();

            if (invalidStartupLink)
                App.Snackbar.DisplayError("Deze dashboardlink is ongeldig.");
            else if (startupProjectUri != null)
                StartCoroutine(OpenStartupProject());
        }

        private void OnStartupProjectReady(ProjectData _)
        {
            startupProjectReady = true;
            startupProjectHandler.OnLoadCompleted.RemoveListener(OnStartupProjectReady);
        }

        private IEnumerator OpenStartupProject()
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 60;
            yield return new WaitUntil(() => startupProjectReady || Time.realtimeSinceStartupAsDouble >= deadline);

            if (!startupProjectReady)
            {
                startupProjectHandler.OnLoadCompleted.RemoveListener(OnStartupProjectReady);
                App.Snackbar.DisplayError("Het dashboard kan niet worden geopend omdat NL3D niet klaar is met opstarten.");
                yield break;
            }

            using var request = UnityWebRequest.Get(startupProjectUri);
            request.timeout = 60;
            yield return request.SendWebRequest();

            if (!isActiveAndEnabled)
                yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                App.Snackbar.DisplayError("Het dashboardproject kon niet worden gedownload.");
                yield break;
            }

            var filePath = Path.Combine(Application.temporaryCachePath, $"dashboard-{Guid.NewGuid():N}.nl3d");
            try
            {
                File.WriteAllBytes(filePath, request.downloadHandler.data);
                DashboardProjectLink.ValidateArchive(filePath);
                if (startupProjectHandler.LoadFromFile(filePath) == null)
                    throw new InvalidDataException("The viewer did not load the dashboard project.");

                dashboardingFunctionality.IsEnabled = true;
                OpenDashboard();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                App.Snackbar.DisplayError("Het dashboardproject kon niet worden geopend.");
            }
            finally
            {
                File.Delete(filePath);
            }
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
            toolbarNavigation.OnDashboardClicked.AddListener(OpenDashboard);
            closeButton.clicked += CloseDashboard;
            dashboardingFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
            dashboardingFunctionality.OnEnableFunctionality.AddListener(EnableWorkbookExtension);
            dashboardingFunctionality.OnDisableFunctionality.AddListener(DisableWorkbookExtension);
            if (dashboardingFunctionality.IsEnabled)
                EnableWorkbookExtension();
        }

        private void OnDisable()
        {
            if (startupProjectHandler != null && !startupProjectReady)
                startupProjectHandler.OnLoadCompleted.RemoveListener(OnStartupProjectReady);

            if (initialized)
                dashboardingProjectDataHandler.Disable();
            csvLayerLoader.Disable();

            if (initialized && toggleDashboardAction != null)
            {
                toggleDashboardAction.performed -= OnToggleDashboard;
                toggleDashboardAction = null;
                toolbarNavigation.OnDashboardClicked.RemoveListener(OpenDashboard);
                closeButton.clicked -= CloseDashboard;
                dashboardingFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
                dashboardingFunctionality.OnEnableFunctionality.RemoveListener(EnableWorkbookExtension);
                dashboardingFunctionality.OnDisableFunctionality.RemoveListener(DisableWorkbookExtension);
                DisableWorkbookExtension();
            }
            CloseDashboard();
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

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardingFunctionality.IsEnabled || isOpen) return;

            isOpen = true;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            dataBinding = new DashboardDataBinding(App.Layers);
            dataBinding.Changed.AddListener(RefreshProjectTitle);
            RefreshProjectTitle();
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            dataBinding.Changed.RemoveListener(RefreshProjectTitle);
            dataBinding.Dispose();
            dataBinding = null;
            SetLogoSource(null);
        }
    }
}
