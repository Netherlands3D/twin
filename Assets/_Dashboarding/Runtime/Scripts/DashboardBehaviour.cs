using System;
using System.Collections.Generic;
using Netherlands3D.Coordinates;
using Netherlands3D.Minimap;
using Netherlands3D.Services;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.FloatingOrigin;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.Panels;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Services;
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
        private static readonly CustomStyleProperty<float> MinimapMinWidth = new("--dashboard-minimap-min-width");
        private static readonly CustomStyleProperty<float> MinimapMinHeight = new("--dashboard-minimap-min-height");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinWidth = new("--dashboard-minimap-expanded-min-width");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinHeight = new("--dashboard-minimap-expanded-min-height");

        private const string DashboardOpenClass = "app--dashboard-open";

        private InputService input;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private VisualElement appContainer;
        private TimelineControl defaultTimeline;
        private TimelineControl dashboardTimeline;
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
        private DashboardMapLayer selectedMapLayer;
        private VisualElement mapColorPanel;
        private VisualElement mapColorContent;
        private Label mapColorEmpty;
        private DropDown mapColorSelection;
        private VisualElement mapLegend;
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

        [SerializeField] private ProjectDataHandler projectDataHandler;
        [SerializeField] private Functionality dashboardingFunctionality;
        [SerializeField] private MinimapConfig minimapConfig;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            dashboardHud = new DashboardHUD();
            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler(projectDataHandler);
            tableBinding = new DashboardTableBinding(dashboardHud, projectDataHandler);
            appRoot.RegisterHUD(dashboardHud);
        }

        private void Start()
        {
            appContainer = appRoot.Root;
            defaultTimeline = appRoot.Root.Q<DefaultHUD>().Q<TimelineControl>();
            dashboardTimeline = dashboardHud.Q<TimelineControl>("DashboardTimeline");
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            paletteSource = dashboardHud.Q("HousingBlockChart");
            mapColorPanel = dashboardHud.Q("DashboardMapColors");
            mapColorContent = mapColorPanel.Q("MapColorContent");
            mapColorEmpty = mapColorPanel.Q<Label>("MapColorEmpty");
            mapColorSelection = mapColorPanel.Q<DropDown>("ColorMode");
            mapLegend = mapColorPanel.Q("ColorLegend");
            dashboardVignette = dashboardHud.Q("DashboardVignette");
            dashboardMapArea = dashboardHud.Q("DashboardMapArea");
            dashboardMinimap = dashboardHud.Q<MapViewport>("DashboardMinimap");
            dashboardBottomSection = dashboardHud.Q("DashboardBottomSection");
            dashboardBottomInfo = dashboardBottomSection.Q(className: "dashboard-hud__bottom-info");
            dashboardBottomTools = dashboardBottomSection.Q(className: "dashboard-hud__bottom-tools");
            // The NL3D dropdown's text style is available after its UXML has been deserialized.
            mapColorSelection.SetValue(0);
            input = ServiceLocator.GetService<InputService>();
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
            toolbarNavigation.OnDashboardClicked += OpenDashboard;
            closeButton.clicked += CloseDashboard;
            dashboardingFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
            defaultTimeline.TimelineStateChanged += UpdateDashboardTimeline;
            UpdateDashboardTimeline();
            dashboardMapArea.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMapArea.RegisterCallback<CustomStyleResolvedEvent>(OnMapLayoutStylesResolved);
            mapColorPanel.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomInfo.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomTools.RegisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMinimap.RegisterCallback<GeometryChangedEvent>(OnMinimapGeometryChanged);
            dashboardMinimap.CoordinateMoveRequested.AddListener(MoveCameraToMinimapCoordinate);
            cameraService.OnPositionChanged.AddListener(OnMinimapCameraPositionChanged);
            cameraService.OnSwitchCamera.AddListener(OnMinimapCameraChanged);
            ObjectBinding = new DashboardObjectBinding(App.Layers, projectDataHandler, dashboardingFunctionality);
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed += OnMapDataChanged;
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            OnMapDataChanged();
        }

        private void LateUpdate() => mapStyling?.ApplyPendingColors();

        private void UpdateDashboardTimeline()
        {
            var currentTime = ProjectData.Current.CurrentDateTime;
            dashboardTimeline.SetUnpaddedRange(defaultTimeline.UnpaddedStartValue, defaultTimeline.UnpaddedEndValue, currentTime);
            dashboardTimeline.UpdateTimelineVisibility(defaultTimeline.IsTimelineVisible);
        }

        private void OnMapStylesResolved(CustomStyleResolvedEvent evt)
        {
            if (DashboardColors.Read(evt.customStyle, mapColors))
                OnMapDataChanged();
        }

        private void OnMapDataChanged()
        {
            DashboardColors.SetSegmentColors(ObjectBinding?.HasData == true ? ObjectBinding.HousingSegments : Array.Empty<string>(), mapColors);
            DashboardColors.SetPhaseColors(ObjectBinding?.HasData == true ? ObjectBinding.AvailablePhases : Array.Empty<string>(), mapColors);

            RefreshMapColors();
            RefreshMapLegend();
        }

        private void OnMapLayerChanged(int index)
        {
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
            if (defaultTimeline != null)
                defaultTimeline.TimelineStateChanged -= UpdateDashboardTimeline;
            dashboardMapArea?.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMapArea?.UnregisterCallback<CustomStyleResolvedEvent>(OnMapLayoutStylesResolved);
            mapColorPanel?.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomInfo?.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardBottomTools?.UnregisterCallback<GeometryChangedEvent>(OnMapGeometryChanged);
            dashboardMinimap?.UnregisterCallback<GeometryChangedEvent>(OnMinimapGeometryChanged);
            dashboardMinimap?.CoordinateMoveRequested.RemoveListener(MoveCameraToMinimapCoordinate);
            if (cameraService != null)
            {
                cameraService.OnPositionChanged.RemoveListener(OnMinimapCameraPositionChanged);
                cameraService.OnSwitchCamera.RemoveListener(OnMinimapCameraChanged);
            }
            mapColorSelection?.DropDownValueChanged.RemoveListener(OnMapLayerChanged);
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
            CloseDashboard(synchronizePerspective: false);
        }

        private void OnDestroy()
        {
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

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            var enable = !dashboardingFunctionality.IsEnabled;
            dashboardingFunctionality.IsEnabled = enable;
        }

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardingFunctionality.IsEnabled || isOpen) return;

            isOpen = true;
            SynchronizePerspective(dashboardHud.Q<ToolbarNavigation>());
            MoveViewportEdges();
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            UpdateDashboardTimeline();
            RefreshDashboardMinimap();
            tableBinding.Enable();
            RefreshMapColors();
        }

        private static void SynchronizePerspective(ToolbarNavigation toolbar)
        {
            var perspective = toolbar.Q<Toggle>("Perspective");
            var orthographic = ServiceLocator.GetService<CameraService>().ActiveCamera.orthographic;
            perspective.SetValueWithoutNotify(orthographic);
            perspective.Image = orthographic ? IconImage.ORTHOGONAL_VIEW : IconImage.PERSPECTIVE_VIEW;
        }

        private void OnMapGeometryChanged(GeometryChangedEvent evt) => UpdateMapControlsVisibility();

        private void OnMapLayoutStylesResolved(CustomStyleResolvedEvent evt) => UpdateMapControlsVisibility();

        private void UpdateMapControlsVisibility()
        {
            if (!dashboardMapArea.customStyle.TryGetValue(MinimapMinWidth, out var minWidth) || !dashboardMapArea.customStyle.TryGetValue(MinimapMinHeight, out var minHeight)
                || !dashboardMapArea.customStyle.TryGetValue(MinimapExpandedMinWidth, out var expandedMinWidth) || !dashboardMapArea.customStyle.TryGetValue(MinimapExpandedMinHeight, out var expandedMinHeight))
                return;

            var width = dashboardMapArea.layout.width;
            var height = dashboardMapArea.layout.height;
            if (width <= 0 || height <= 0)
                return;

            var minimapFits = width >= minWidth && height >= minHeight;
            dashboardMinimap.ResizeOnHover = minimapFits && width >= expandedMinWidth && height >= expandedMinHeight;
            if (!dashboardMinimap.ResizeOnHover)
                dashboardMinimap.RemoveFromClassList("expanded");
            dashboardMapArea.EnableInClassList("dashboard-hud__map-area--hide-minimap", !minimapFits);

            // Keep measuring the legend while hidden so it can return without a visibility loop.
            var bottomHeight = Mathf.Max(dashboardBottomInfo.layout.height, dashboardBottomTools.layout.height);
            var legendWidth = mapColorPanel.layout.width + 2 * mapColorPanel.resolvedStyle.left;
            var legendHeight = mapColorPanel.layout.height + 2 * mapColorPanel.resolvedStyle.top + bottomHeight + dashboardBottomSection.resolvedStyle.bottom;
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
            RestoreViewportEdges();
            if (synchronizePerspective)
                SynchronizePerspective(toolbarNavigation);
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            tableBinding.Disable();
            RefreshMapColors();
        }
    }
}
