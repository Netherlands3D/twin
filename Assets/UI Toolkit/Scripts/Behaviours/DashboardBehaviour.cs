using System;
using System.Collections.Generic;
using Netherlands3D.Coordinates;
using Netherlands3D.Minimap;
using Netherlands3D.Services;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.DataSets;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.FloatingOrigin;
using Netherlands3D.Twin.Projects;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.Panels;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using TimelineControl = Netherlands3D.UI.Components.Timeline;
using Toggle = Netherlands3D.UI.Components.Toggle;

namespace Netherlands3D.UI_Toolkit.Scripts.Behaviours
{
    /// <summary>
    /// Controls Dashboarding activation, the temporary test override and the dashboard view.
    /// </summary>
    [RequireComponent(typeof(AppRootBehaviour))]
    public class DashboardBehaviour : MonoBehaviour
    {
        private static readonly CustomStyleProperty<float> MinimapMinWidth = new("--dashboard-minimap-min-width");
        private static readonly CustomStyleProperty<float> MinimapMinHeight = new("--dashboard-minimap-min-height");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinWidth = new("--dashboard-minimap-expanded-min-width");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinHeight = new("--dashboard-minimap-expanded-min-height");

        [SerializeField] private Configuration configuration;
        [SerializeField] private Functionality dashboardFunctionality;
        [SerializeField] private MinimapConfig minimapConfig;

        private InputService input;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private DashboardHUD dashboardOverlay;
        private TimelineControl defaultTimeline;
        private TimelineControl dashboardTimeline;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private VisualElement previousFocus;
        private bool isOpen;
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
        private bool minimapInitialized;
        private VisualElement dashboardBottomSection;
        private VisualElement dashboardBottomInfo;
        private VisualElement dashboardBottomTools;
        private VisualElement viewportEdgeAnchor;
        private readonly List<(VisualElement Edge, int Index)> viewportEdges = new();

        private void Start()
        {
            appRoot = GetComponent<AppRootBehaviour>();
            dashboardOverlay = appRoot.Root.Q<DashboardHUD>("DashboardOverlay");
            defaultTimeline = appRoot.Root.Q<DefaultHUD>().Q<TimelineControl>();
            dashboardTimeline = dashboardOverlay.Q<TimelineControl>("DashboardTimeline");
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = appRoot.Root.Q<Button>("CloseDashboard");
            paletteSource = appRoot.Root.Q("HousingBlockChart");
            mapColorPanel = appRoot.Root.Q("DashboardMapColors");
            mapColorContent = mapColorPanel.Q("MapColorContent");
            mapColorEmpty = mapColorPanel.Q<Label>("MapColorEmpty");
            mapColorSelection = mapColorPanel.Q<DropDown>("ColorMode");
            mapLegend = mapColorPanel.Q("ColorLegend");
            dashboardVignette = dashboardOverlay.Q("DashboardVignette");
            dashboardMapArea = dashboardOverlay.Q("DashboardMapArea");
            dashboardMinimap = dashboardOverlay.Q<MapViewport>("DashboardMinimap");
            dashboardBottomSection = dashboardOverlay.Q("DashboardBottomSection");
            dashboardBottomInfo = dashboardBottomSection.Q(className: "dashboard-hud__bottom-info");
            dashboardBottomTools = dashboardBottomSection.Q(className: "dashboard-hud__bottom-tools");
            // The NL3D dropdown's text style is available after its UXML has been deserialized.
            mapColorSelection.SetValue(0);
            input = ServiceLocator.GetService<InputService>();
            cameraService = ServiceLocator.GetService<CameraService>();
            Subscribe();
        }

        private void OnEnable()
        {
            if (input != null)
                Subscribe();
        }

        private void LateUpdate()
        {
            // Imported meshes receive their normal NL3D styling after the binding event.
            mapStyling?.ApplyPendingMeshColors();
        }

        private void Subscribe()
        {
            if (toggleDashboardAction != null) return;

            toggleDashboardAction = input.ToggleDashboardAction;
            toggleDashboardAction.performed += OnToggleDashboard;
            toolbarNavigation.OnDashboardClicked += OpenDashboard;
            closeButton.clicked += CloseDashboard;
            dashboardFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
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
            ObjectBinding = new DashboardObjectBinding(Netherlands3D.Twin.App.Layers, ProjectDataHandler.Instance, dashboardFunctionality);
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed += OnMapDataChanged;
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            ReadMapColors(paletteSource.customStyle);
            OnMapDataChanged();
        }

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
            if (toggleDashboardAction != null)
            {
                toggleDashboardAction.performed -= OnToggleDashboard;
                toggleDashboardAction = null;
            }

            if (toolbarNavigation != null)
                toolbarNavigation.OnDashboardClicked -= OpenDashboard;
            if (closeButton != null)
                closeButton.clicked -= CloseDashboard;
            if (dashboardFunctionality != null)
                dashboardFunctionality.OnDisableFunctionality.RemoveListener(CloseDashboard);
            CloseDashboard(synchronizePerspective: false);
        }

        private void UpdateDashboardTimeline()
        {
            var currentTime = ProjectData.Current.CurrentDateTime;
            dashboardTimeline.SetUnpaddedRange(defaultTimeline.UnpaddedStartValue, defaultTimeline.UnpaddedEndValue, currentTime);
            dashboardTimeline.UpdateTimelineVisibility(defaultTimeline.IsTimelineVisible);
        }

        private void OnMapStylesResolved(CustomStyleResolvedEvent evt)
        {
            if (ReadMapColors(evt.customStyle))
                OnMapDataChanged();
        }

        private bool ReadMapColors(ICustomStyle styles) => DashboardColors.Read(styles, mapColors);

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

        private void OnToggleDashboard(InputAction.CallbackContext _)
        {
            // The WebGL test override changes permission and Dashboarding together for this session only.
            var enable = !dashboardFunctionality.IsEnabled;
            dashboardFunctionality.IsEnabled = enable;
        }

        private void OpenDashboard()
        {
            if (!isActiveAndEnabled || !dashboardFunctionality.IsEnabled || isOpen) return;

            previousFocus = appRoot.Root.focusController?.focusedElement as VisualElement;
            isOpen = true;
            SynchronizePerspective(dashboardOverlay.Q<ToolbarNavigation>());
            MoveViewportEdges();
            appRoot.SetDashboardVisible(true);
            UpdateDashboardTimeline();
            RefreshDashboardMinimap();
            dashboardOverlay.StartDataBinding();
            RefreshMapColors();
            // Move focus after the dashboard has become visible.
            closeButton.schedule.Execute(() =>
            {
                if (isOpen)
                    closeButton.Focus();
            });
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
            appRoot.SetDashboardVisible(false);
            dashboardOverlay.StopDataBinding();
            RefreshMapColors();
            var elementToFocus = previousFocus;
            previousFocus = null;
            if (elementToFocus?.panel == null) return;

            // Restore focus after the viewer has become visible again.
            appRoot.Root.schedule.Execute(() =>
            {
                if (!isOpen && elementToFocus.panel == appRoot.Root.panel)
                    elementToFocus.Focus();
            });
        }
    }
}
