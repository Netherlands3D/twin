using System;
using System.Collections;
using System.Collections.Generic;
using Netherlands3D.Coordinates;
using Netherlands3D.Minimap;
using Netherlands3D.ProjectTime;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.FloatingOrigin;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.Twin.Services;
using Netherlands3D.UI.Panels;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using Compass = Netherlands3D.Twin.Cameras.Compass;
using TimelineControl = Netherlands3D.UI.Components.Timeline;
using Toggle = Netherlands3D.UI.Components.Toggle;

namespace Netherlands3D.Dashboarding
{
    /// <summary>
    /// Controls Dashboarding activation, the temporary test override and the dashboard view.
    /// </summary>
    public class DashboardBehaviour : MonoBehaviour
    {
        private static readonly CustomStyleProperty<float> CompactWidth = new("--dashboard-compact-width");
        private static readonly CustomStyleProperty<float> CompactHeight = new("--dashboard-compact-height");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinWidth = new("--dashboard-minimap-expanded-min-width");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinHeight = new("--dashboard-minimap-expanded-min-height");
        private static readonly CustomStyleProperty<float> NavigationMinWidth = new("--dashboard-navigation-min-width");

        private const string DashboardOpenClass = "app--dashboard-open";
        private const string LegendMeasurementClass = "dashboard-map-layers--measuring";

        private InputService input;
        private FileOpenService fileOpenService;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private VisualElement appContainer;
        private TimelineControl dashboardTimeline;
        private DashboardTimelineBinding timelineBinding;
        private TimeService timeService;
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
        private ContentContainer legendContainer;
        private float expandedLegendHeight;
        private VisualElement dashboardVignette;
        private VisualElement dashboardMapArea;
        private MapViewport dashboardMinimap;
        private CameraService cameraService;
        private Compass compass;
        private LayerMessageService layerMessageService;
        private bool minimapInitialized;
        private VisualElement dashboardBottomSection;
        private VisualElement dashboardBottomInfo;
        private VisualElement dashboardBottomTools;
        private VisualElement viewportEdgeAnchor;
        private readonly List<(VisualElement Edge, int Index)> viewportEdges = new();

        [SerializeField] private Functionality dashboardingFunctionality;
        [SerializeField] private MinimapConfig minimapConfig;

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
            timeService = ServiceLocator.GetService<TimeService>();
            fileOpenService = App.FileOpen;
            cameraService = ServiceLocator.GetService<CameraService>();
            compass = ServiceLocator.GetService<Compass>();
            layerMessageService = ServiceLocator.GetService<LayerMessageService>();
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

        private void SubscribeViewport()
        {
            dashboardMapArea.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMapArea.RegisterCallback<CustomStyleResolvedEvent>(OnMapLayoutStylesResolved);
            mapColorPanel.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomInfo.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomTools.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMinimap.RegisterCallback<GeometryChangedEvent>(OnMinimapGeometryChanged);
            dashboardMinimap.CoordinateMoveRequested.AddListener(MoveCameraToMinimapCoordinate);
            cameraService.OnPositionChanged.AddListener(OnMinimapCameraPositionChanged);
            cameraService.OnSwitchCamera.AddListener(OnMinimapCameraChanged);
        }

        private void UnsubscribeViewport()
        {
            dashboardMapArea.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMapArea.UnregisterCallback<CustomStyleResolvedEvent>(OnMapLayoutStylesResolved);
            mapColorPanel.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomInfo.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomTools.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMinimap.UnregisterCallback<GeometryChangedEvent>(OnMinimapGeometryChanged);
            dashboardMinimap.CoordinateMoveRequested.RemoveListener(MoveCameraToMinimapCoordinate);
            if (cameraService != null)
            {
                cameraService.OnPositionChanged.RemoveListener(OnMinimapCameraPositionChanged);
                cameraService.OnSwitchCamera.RemoveListener(OnMinimapCameraChanged);
            }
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
            MeasureCollapsedLegend();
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
            CloseDashboard(synchronizePerspective: false);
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
        }

        private void OnDestroy()
        {
            if (ObjectBinding != null)
            {
                ObjectBinding.Dispose();
                ObjectBinding = null;
            }
            if (dashboardHud == null) return;

            // Detaching stops scheduled control callbacks before their listeners are removed.
            if (appRoot != null)
                appRoot.UnregisterHUD(dashboardHud);
            else
                dashboardHud.RemoveFromHierarchy();

            var footer = dashboardHud.Q<Footer>();
            if (cameraService != null)
                cameraService.OnPositionChanged.RemoveListener(footer.OnActiveCameraPositionChanged);
            if (layerMessageService != null)
                layerMessageService.OnAttributionReceived.RemoveListener(footer.OnShowAttribution);
            if (compass != null)
                compass.ChangeDirection.RemoveListener(dashboardHud.Q<ToolbarNavigation>().UpdateCompass);

            foreach (var tile in dashboardHud.Query<WMTSTile>().ToList())
                tile.Dispose();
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
            dashboardTimeline = dashboardHud.Q<TimelineControl>("DashboardTimeline");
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
            legendContainer = mapColorPanel.Q<ContentContainer>();
            dashboardVignette = dashboardHud.Q("DashboardVignette");
            dashboardMapArea = dashboardHud.Q("DashboardMapArea");
            dashboardMinimap = dashboardHud.Q<MapViewport>("DashboardMinimap");
            dashboardBottomSection = dashboardHud.Q("DashboardBottomSection");
            dashboardBottomInfo = dashboardBottomSection.Q(className: "dashboard-hud__bottom-info");
            dashboardBottomTools = dashboardBottomSection.Q(className: "dashboard-hud__bottom-tools");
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
            SynchronizePerspective(dashboardHud.Q<ToolbarNavigation>());
            MoveViewportEdges();
            closeButton.clicked += CloseDashboard;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            mapStyling = new DashboardMapStyling(ObjectBinding, timeService);
            ObjectBinding.Changed.AddListener(OnMapDataChanged);
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            ObjectBinding.Enable();
            timelineBinding = new DashboardTimelineBinding(dashboardTimeline, App.Layers, timeService);
            SubscribeViewport();
            tableBinding.Enable();
            UpdateMapControlsVisibility();
            RefreshDashboardMinimap();
            dataBinding = new DashboardDataBinding(App.Layers);
            dataBinding.Changed.AddListener(RefreshProjectTitle);
            RefreshProjectTitle();
            mapColorCoroutine = StartCoroutine(ApplyMapColors());
        }

        private static void SynchronizePerspective(ToolbarNavigation toolbar)
        {
            var perspective = toolbar.Q<Toggle>("Perspective");
            var orthographic = ServiceLocator.GetService<CameraService>().ActiveCamera.orthographic;
            perspective.SetValueWithoutNotify(orthographic);
            perspective.Image = orthographic ? IconImage.ORTHOGONAL_VIEW : IconImage.PERSPECTIVE_VIEW;
        }

        private void OnMapGeometryChanged(GeometryChangedEvent evt)
        {
            if (evt.target == mapColorPanel)
            {
                if (legendContainer.Expanded)
                {
                    expandedLegendHeight = evt.newRect.height;
                    if (mapColorPanel.ClassListContains(LegendMeasurementClass))
                        legendContainer.Expanded = false;
                }
                else if (mapColorPanel.ClassListContains(LegendMeasurementClass))
                {
                    mapColorPanel.RemoveFromClassList(LegendMeasurementClass);
                }
                else if (evt.oldRect.width != evt.newRect.width)
                {
                    MeasureCollapsedLegend();
                }
            }

            UpdateMapControlsVisibility();
        }

        private void MeasureCollapsedLegend()
        {
            if (legendContainer.Expanded) return;

            // Measure changed content using the existing foldout without showing it expanded.
            mapColorPanel.AddToClassList(LegendMeasurementClass);
            legendContainer.Expanded = true;
        }

        private void OnMapLayoutStylesResolved(CustomStyleResolvedEvent evt) => UpdateMapControlsVisibility();

        private void UpdateMapControlsVisibility()
        {
            if (!dashboardMapArea.customStyle.TryGetValue(CompactWidth, out var compactWidth) || !dashboardMapArea.customStyle.TryGetValue(CompactHeight, out var compactHeight)
                || !dashboardMapArea.customStyle.TryGetValue(MinimapExpandedMinWidth, out var expandedMinWidth) || !dashboardMapArea.customStyle.TryGetValue(MinimapExpandedMinHeight, out var expandedMinHeight))
                return;

            var width = dashboardMapArea.layout.width;
            var height = dashboardMapArea.layout.height;
            if (width <= 0 || height <= 0)
                return;

            var minimapFits = dashboardHud.layout.width >= compactWidth && dashboardHud.layout.height >= compactHeight;
            if (!minimapFits && !dashboardMapArea.ClassListContains("dashboard-hud__map-area--hide-minimap") && legendContainer.Expanded && !mapColorPanel.ClassListContains(LegendMeasurementClass))
            {
                expandedLegendHeight = mapColorPanel.layout.height;
                legendContainer.Expanded = false;
            }
            dashboardMinimap.ResizeOnHover = minimapFits && width >= expandedMinWidth && height >= expandedMinHeight;
            if (!dashboardMinimap.ResizeOnHover)
                dashboardMinimap.RemoveFromClassList("expanded");
            dashboardMapArea.EnableInClassList("dashboard-hud__map-area--hide-minimap", !minimapFits);
            if (dashboardMapArea.customStyle.TryGetValue(NavigationMinWidth, out var navigationMinWidth))
                dashboardMapArea.EnableInClassList("dashboard-hud__map-area--hide-navigation", width < navigationMinWidth);

            // Visibility depends on the full legend, even when the foldout is collapsed.
            if (legendContainer.Expanded && !mapColorPanel.ClassListContains(LegendMeasurementClass))
                expandedLegendHeight = mapColorPanel.layout.height;
            var bottomHeight = Mathf.Max(dashboardBottomInfo.layout.height, dashboardBottomTools.layout.height);
            var legendWidth = mapColorPanel.layout.width + 2 * mapColorPanel.resolvedStyle.left;
            var legendHeight = expandedLegendHeight + 2 * mapColorPanel.resolvedStyle.top + bottomHeight + dashboardBottomSection.resolvedStyle.bottom;
            dashboardMapArea.EnableInClassList("dashboard-hud__map-area--hide-legend", width < legendWidth || height < legendHeight);
        }

        private void OnMinimapGeometryChanged(GeometryChangedEvent evt)
        {
            // WMTSPanel preserves the current map center during ordinary size changes.
            if (!minimapInitialized || !(evt.oldRect.width > 0) || !(evt.oldRect.height > 0))
                RefreshDashboardMinimap();
        }

        private void OnMinimapCameraChanged(Camera camera) => RefreshDashboardMinimap();

        private void RefreshDashboardMinimap()
        {
            if (!isOpen || dashboardMinimap.resolvedStyle.display == DisplayStyle.None || !(dashboardMinimap.layout.width > 0) || !(dashboardMinimap.layout.height > 0))
                return;

            if (!minimapInitialized)
            {
                dashboardMinimap.Initialize(minimapConfig);
                minimapInitialized = true;
            }

            OnMinimapCameraPositionChanged(cameraService.ActiveCamera.transform.position);
        }

        private void OnMinimapCameraPositionChanged(Vector3 position)
        {
            if (!isOpen || !minimapInitialized || dashboardMinimap.resolvedStyle.display == DisplayStyle.None)
                return;

            dashboardMinimap.SetLocation(new Coordinate(position).Convert(CoordinateSystem.RDNAP));
        }

        private void MoveCameraToMinimapCoordinate(Coordinate coordinate)
        {
            if (!isOpen || !coordinate.IsValid()) return;

            var activeCamera = cameraService.ActiveCamera;
            var destination = coordinate.Convert(CoordinateSystem.RDNAP);
            destination.height = activeCamera.transform.position.y;
            if (activeCamera.TryGetComponent<WorldTransform>(out var worldTransform))
                worldTransform.MoveToCoordinate(destination);
        }

        private void MoveViewportEdges()
        {
            viewportEdgeAnchor = appRoot.Root.parent;
            for (var i = 0; i < viewportEdgeAnchor.childCount; i++)
            {
                var edge = viewportEdgeAnchor[i];
                if (edge.ClassListContains("vignette-edge"))
                    viewportEdges.Add((edge, i));
            }

            foreach (var entry in viewportEdges)
                dashboardVignette.Add(entry.Edge);
        }

        private void RestoreViewportEdges()
        {
            foreach (var entry in viewportEdges)
                viewportEdgeAnchor.Insert(Math.Min(entry.Index, viewportEdgeAnchor.childCount), entry.Edge);

            viewportEdges.Clear();
            viewportEdgeAnchor = null;
        }

        private void CloseDashboard() => CloseDashboard(synchronizePerspective: true);

        private void CloseDashboard(bool synchronizePerspective)
        {
            if (!isOpen) return;

            isOpen = false;
            timelineBinding?.Dispose();
            timelineBinding = null;
            UnsubscribeViewport();
            if (mapColorPanel.ClassListContains(LegendMeasurementClass))
            {
                legendContainer.Expanded = false;
                mapColorPanel.RemoveFromClassList(LegendMeasurementClass);
            }
            RestoreViewportEdges();
            if (synchronizePerspective)
                SynchronizePerspective(toolbarNavigation);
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
            dataBinding.Dispose();
            dataBinding = null;
            SetLogoSource(null);
        }
    }
}
