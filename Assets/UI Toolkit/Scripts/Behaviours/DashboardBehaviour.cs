using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Netherlands3D.Functionalities.ObjectInformation;
using Netherlands3D.Coordinates;
using Netherlands3D.Minimap;
using Netherlands3D.Services;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.DataSets;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.FloatingOrigin;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.UI;
using Netherlands3D.UI.Components;
using Netherlands3D.UI.Panels;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;
using Toggle = Netherlands3D.UI.Components.Toggle;

namespace Netherlands3D.UI_Toolkit.Scripts.Behaviours
{
    /// <summary>
    /// Controls Dashboarding activation, the temporary test override and the dashboard view.
    /// </summary>
    public class DashboardBehaviour : MonoBehaviour
    {
        private const string DashboardOpenClass = "app--dashboard-open";
        private static readonly CustomStyleProperty<float> MinimapMinWidth = new("--dashboard-minimap-min-width");
        private static readonly CustomStyleProperty<float> MinimapMinHeight = new("--dashboard-minimap-min-height");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinWidth = new("--dashboard-minimap-expanded-min-width");
        private static readonly CustomStyleProperty<float> MinimapExpandedMinHeight = new("--dashboard-minimap-expanded-min-height");

        [SerializeField] private Configuration configuration;
        [SerializeField] private Functionality dashboardFunctionality;
        [SerializeField] private MinimapConfig minimapConfig;

        private InputService input;
        private DashboardDataBinding dataBinding;
        private SelectionService selectionService;
        private TransformHandleInterfaceToggle transformHandles;
        private bool restoreTransformHandles;
        private readonly HashSet<CityJSONMapping> selectedObjects = new();
        private readonly HashSet<(MeshRenderer Renderer, int MaterialIndex)> selectedMeshObjects = new();
        private (MeshRenderer Renderer, int MaterialIndex)? pendingMeshSelection;
        private bool objectSelectionChanged;
        private bool mapRefreshPending;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private DashboardHUD dashboardOverlay;
        private DashboardAnnotation dashboardAnnotation;
        private DashboardHeader dashboardHeader;
        private DashboardCsvPropertyData logoSource;
        private Texture2D logoTexture;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private VisualElement previousFocus;
        private bool isOpen;
        internal DashboardObjectBinding ObjectBinding { get; private set; }
        internal CityJSONMapping SelectedObjectMapping { get; private set; }
        internal (MeshRenderer Renderer, int MaterialIndex)? SelectedMeshObject { get; private set; }
        internal DashboardObjectData.BlockData SelectedObjectBlock => GetObjectBlock(SelectedObjectMapping) ?? GetObjectBlock(SelectedMeshObject);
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

        private void Awake()
        {
            dashboardOverlay = new DashboardHUD();
            appRoot = Netherlands3D.Twin.App.UIRoot;
            appRoot.RegisterHUD(dashboardOverlay);
        }

        private void Start()
        {
            dashboardAnnotation = dashboardOverlay.Q<DashboardAnnotation>("DashboardAnnotation");
            dashboardHeader = dashboardOverlay.Q<DashboardHeader>("DashboardHeader");
            toolbarNavigation = appRoot.Root.Q<ToolbarNavigation>();
            closeButton = dashboardOverlay.Q<Button>("CloseDashboard");
            mapColorPanel = dashboardOverlay.Q("DashboardMapColors");
            paletteSource = mapColorPanel;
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
            selectionService = ServiceLocator.GetService<SelectionService>();
            transformHandles = ServiceLocator.GetService<TransformHandleInterfaceToggle>();
            Subscribe();
        }

        private void OnEnable()
        {
            if (input != null)
                Subscribe();
        }

        private void LateUpdate()
        {
            var mesh = pendingMeshSelection;
            pendingMeshSelection = null;
            var block = GetObjectBlock(mesh);
            if (block != null)
            {
                selectionService.Deselect();
                SelectObjectBlock(block.Block, meshPrimary: mesh);
            }
            // SelectionService deselects before selecting the next object; apply only the final toolbar state.
            if (objectSelectionChanged)
            {
                objectSelectionChanged = false;
                dashboardHeader.SelectBlock(SelectedObjectBlock?.Block);
                dashboardOverlay.SetBlock(dashboardHeader.SelectedBlock);
                dashboardAnnotation.SetData(SelectedObjectBlock);
            }
            if (mapRefreshPending)
            {
                mapRefreshPending = false;
                RefreshMapColors();
                RefreshMapLegend();
            }
            // Imported meshes receive their normal NL3D styling after the binding event.
            mapStyling?.ApplyPendingMeshColors();
            UpdateAnnotationPosition();
        }

        private void Subscribe()
        {
            if (toggleDashboardAction != null) return;

            toggleDashboardAction = input.ToggleDashboardAction;
            toggleDashboardAction.performed += OnToggleDashboard;
            selectionService.SelectCityJsonMapping.AddListener(OnCityJsonSelected);
            selectionService.OnDeselect.AddListener(OnObjectDeselected);
            selectionService.AddSelectionPredicate(AllowNormalSelection);
            transformHandles?.SetTarget.AddListener(OnTransformTargetChanged);
            dashboardHeader.BlockClicked += OnBlockClicked;
            dashboardOverlay.ProgramSelectionChanged += RequestMapRefresh;
            toolbarNavigation.OnDashboardClicked += OpenDashboard;
            closeButton.clicked += CloseDashboard;
            dashboardFunctionality.OnDisableFunctionality.AddListener(CloseDashboard);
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
            dataBinding = new DashboardDataBinding(Netherlands3D.Twin.App.Layers, ProjectDataHandler.Instance, dashboardFunctionality);
            dataBinding.Changed += RefreshProjectTitle;
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed += OnMapDataChanged;
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            ReadMapColors(paletteSource.customStyle);
            OnMapDataChanged();
            RefreshProjectTitle();
        }

        private void OnDisable()
        {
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
            transformHandles?.SetTarget.RemoveListener(OnTransformTargetChanged);
            if (dashboardHeader != null)
                dashboardHeader.BlockClicked -= OnBlockClicked;
            if (dashboardOverlay != null)
                dashboardOverlay.ProgramSelectionChanged -= RequestMapRefresh;
            mapRefreshPending = false;
            if (selectionService != null)
            {
                selectionService.SelectCityJsonMapping.RemoveListener(OnCityJsonSelected);
                selectionService.OnDeselect.RemoveListener(OnObjectDeselected);
                selectionService.RemoveSelectionPredicate(AllowNormalSelection);
            }
            ClearObjectSelection();
            objectSelectionChanged = false;
            mapColorSelection?.DropDownValueChanged.RemoveListener(OnMapLayerChanged);
            paletteSource?.UnregisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            mapStyling?.Dispose();
            mapStyling = null;
            if (ObjectBinding != null)
                ObjectBinding.Changed -= OnMapDataChanged;
            ObjectBinding?.Dispose();
            ObjectBinding = null;
            if (dataBinding != null)
            {
                dataBinding.Changed -= RefreshProjectTitle;
                dataBinding.Dispose();
                dataBinding = null;
            }
            SetLogoSource(null);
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

        private void OnDestroy()
        {
            appRoot?.UnregisterHUD(dashboardOverlay);
        }

        private void RefreshProjectTitle()
        {
            dashboardHeader.SetProjectTitle(dataBinding?.Data?.ProjectTitle);
            SetLogoSource(dataBinding?.Data != null ? dataBinding.Source : null);
        }

        private void SetLogoSource(DashboardCsvPropertyData source)
        {
            if (logoSource == source)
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

            if (logoFile == null || logoFile.Scheme != "project")
                return;

            var texture = new Texture2D(2, 2);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(AssetUriFactory.GetLocalPath(logoFile)), true))
                {
                    Debug.LogWarning("Het dashboardlogo kan niet worden geladen. Kies een geldig PNG- of JPG-bestand.");
                    return;
                }

                logoTexture = texture;
                dashboardHeader.SetLogo(logoTexture);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or UnityException)
            {
                Debug.LogWarning($"Het dashboardlogo kan niet worden geladen ({exception.GetType().Name}).");
            }
            finally
            {
                if (logoTexture != texture)
                    Destroy(texture);
            }
        }

        private void OnMapStylesResolved(CustomStyleResolvedEvent evt)
        {
            if (ReadMapColors(evt.customStyle))
                OnMapDataChanged();
        }

        private bool ReadMapColors(ICustomStyle styles) => DashboardColors.Read(styles, mapColors);

        private void OnMapDataChanged()
        {
            ObjectBinding?.SetObjPickingEnabled(isOpen);
            dashboardHeader.SetBlocks(ObjectBinding?.HasData == true ? ObjectBinding.BlockIdentifiers : Array.Empty<string>());
            dashboardOverlay.SetData(isOpen ? ObjectBinding?.Data : null, dashboardHeader.SelectedBlock);
            var linkedBlocks = ObjectBinding?.HasData == true
                ? ObjectBinding.Objects.Values.Concat(ObjectBinding.ObjObjects.Values).Concat(ObjectBinding.GlbObjects.Values)
                    .Select(block => block.Block).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dashboardHeader.SetLinkedBlocks(linkedBlocks);
            if (isOpen)
            {
                if (dashboardHeader.SelectedBlock != null)
                {
                    SelectObjectBlock(dashboardHeader.SelectedBlock);
                    if (SelectedObjectBlock == null)
                        objectSelectionChanged = false;
                }
                else if (selectedObjects.Count > 0 || selectedMeshObjects.Count > 0)
                    selectionService.Deselect();
            }
            dashboardAnnotation.SetData(SelectedObjectBlock);

            DashboardColors.SetSegmentColors(ObjectBinding?.HasData == true ? ObjectBinding.HousingSegments : Array.Empty<string>(), mapColors);
            DashboardColors.SetPhaseColors(ObjectBinding?.HasData == true ? ObjectBinding.AvailablePhases : Array.Empty<string>(), mapColors);
            foreach (var key in mapColors.Keys.Where(key => key.StartsWith("category:", StringComparison.Ordinal)).ToArray())
                mapColors.Remove(key);
            foreach (var category in DashboardSummary.NonHousingCategories(ObjectBinding?.Data))
                mapColors[DashboardColors.CategoryKey(category)] = DashboardColors.GetColor(category, mapColors);
            dashboardAnnotation.SetPhaseColors(mapColors);

            RequestMapRefresh();
        }

        private DashboardObjectData.BlockData GetObjectBlock(CityJSONMapping mapping)
        {
            if (mapping?.Feature == null || mapping.VisualisationParent == null || mapping.LayerData.IsDisposed || !mapping.LayerData.ActiveInHierarchy || ObjectBinding?.HasData != true)
                return null;

            return ObjectBinding.Objects.TryGetValue(mapping.Feature, out var block) ? block : null;
        }

        private void OnCityJsonSelected(CityJSONMapping mapping)
        {
            if (!isOpen)
                return;

            var block = GetObjectBlock(mapping);
            if (block != null)
                SelectObjectBlock(block.Block, mapping);
            else
                ClearObjectSelection();
        }

        private void OnObjectDeselected() => ClearObjectSelection();

        private DashboardObjectData.BlockData GetObjectBlock((MeshRenderer Renderer, int MaterialIndex)? slot) =>
            slot.HasValue ? ObjectBinding?.GetMeshBlock(slot.Value.Renderer, slot.Value.MaterialIndex) : null;

        private bool AllowNormalSelection()
        {
            pendingMeshSelection = null;
            if (!isOpen || Pointer.current == null || ObjectBinding?.HasData != true
                || ObjectBinding.GlbObjects.Count == 0 && ObjectBinding.ObjObjects.Count == 0)
                return true;

            var ray = Netherlands3D.Twin.App.Cameras.ActiveCamera.ScreenPointToRay(Pointer.current.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, Mathf.Infinity))
                return true;

            var renderer = hit.collider.GetComponent<MeshRenderer>();
            var materialIndex = GetHitMaterialIndex(hit);
            if (ObjectBinding.GetMeshBlock(renderer, materialIndex) == null)
                return true;

            pendingMeshSelection = (renderer, materialIndex);
            return false;
        }

        private static int GetHitMaterialIndex(RaycastHit hit)
        {
            if (hit.collider is not MeshCollider collider || collider.sharedMesh == null || hit.triangleIndex < 0)
                return -1;

            var mesh = collider.sharedMesh;
            // MeshCollider triangle indices address the concatenated triangle submeshes.
            long triangle = hit.triangleIndex;
            for (var i = 0; i < mesh.subMeshCount; i++)
            {
                var triangles = mesh.GetIndexCount(i) / 3;
                if (triangle < triangles)
                    return i;
                triangle -= triangles;
            }
            return -1;
        }

        private void OnBlockClicked()
        {
            selectionService.Deselect();
            var block = dashboardHeader.SelectedBlock;
            if (block != null && ObjectBinding?.HasData == true)
                SelectObjectBlock(block);

            // Preserve CSV-only block choices when no selectable geometry is available.
            if (SelectedObjectBlock == null)
                objectSelectionChanged = false;
            dashboardOverlay.SetBlock(block);
        }

        private void SelectObjectBlock(string block, CityJSONMapping primary = null, (MeshRenderer Renderer, int MaterialIndex)? meshPrimary = null)
        {
            ClearObjectSelection(clearAnnotation: false);
            foreach (var mapping in ObjectBinding.GetCityJsonMappings(block))
            {
                mapping.Select();
                selectedObjects.Add(mapping);
            }
            if (primary != null && selectedObjects.Add(primary))
                primary.Select();

            selectedMeshObjects.UnionWith(ObjectBinding.GetMeshSlots(block));
            SelectedObjectMapping = primary != null && selectedObjects.Contains(primary) ? primary : selectedObjects.FirstOrDefault();
            SelectedMeshObject = meshPrimary.HasValue && selectedMeshObjects.Contains(meshPrimary.Value) ? meshPrimary
                : selectedMeshObjects.Count > 0 ? selectedMeshObjects.First() : null;
            mapStyling.SelectBlock(selectedMeshObjects.Count > 0 ? block : null);
            objectSelectionChanged = true;
        }

        private void ClearObjectSelection(bool clearAnnotation = true)
        {
            pendingMeshSelection = null;
            if (selectedObjects.Count == 0 && selectedMeshObjects.Count == 0)
                return;

            foreach (var mapping in selectedObjects)
            {
                if (mapping.Feature != null)
                    mapping.Deselect();
            }
            selectedObjects.Clear();
            selectedMeshObjects.Clear();
            SelectedObjectMapping = null;
            SelectedMeshObject = null;
            if (clearAnnotation)
                dashboardAnnotation.SetData(null);
            mapStyling?.SelectBlock(null);
            objectSelectionChanged = true;
        }

        private void UpdateAnnotationPosition()
        {
            if (!isOpen || SelectedObjectBlock == null)
            {
                dashboardAnnotation.SetPosition(default, false);
                return;
            }

            var bounds = new Bounds();
            var hasBounds = false;
            foreach (var mapping in selectedObjects)
            {
                if (GetObjectBlock(mapping) == null || mapping.Visualizer == null)
                    continue;

                var renderer = mapping.Visualizer.GetComponent<MeshRenderer>();
                if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy)
                    IncludeBounds(renderer.bounds);
            }
            foreach (var (renderer, materialIndex) in selectedMeshObjects)
            {
                if (GetObjectBlock((renderer, materialIndex)) == null)
                    continue;

                var filter = renderer != null ? renderer.GetComponent<MeshFilter>() : null;
                if (filter == null || filter.sharedMesh == null || materialIndex < 0 || materialIndex >= filter.sharedMesh.subMeshCount)
                    continue;

                var localBounds = filter.sharedMesh.GetSubMesh(materialIndex).bounds;
                if (localBounds.size.sqrMagnitude == 0f)
                    IncludeBounds(renderer.bounds);
                else
                {
                    var worldBounds = new Bounds(renderer.transform.TransformPoint(localBounds.center), Vector3.zero);
                    for (var x = -1; x <= 1; x += 2)
                        for (var y = -1; y <= 1; y += 2)
                            for (var z = -1; z <= 1; z += 2)
                                worldBounds.Encapsulate(renderer.transform.TransformPoint(localBounds.center + Vector3.Scale(localBounds.extents, new Vector3(x, y, z))));
                    IncludeBounds(worldBounds);
                }
            }
            if (!hasBounds)
            {
                dashboardAnnotation.SetPosition(default, false);
                return;
            }

            var camera = Netherlands3D.Twin.App.Cameras.ActiveCamera;
            var screenPosition = camera.WorldToScreenPoint(bounds.center);
            dashboardAnnotation.SetPosition(screenPosition.z > 0f ? Netherlands3D.Twin.App.UIRoot.GetUIPositionFromScreenPosition(screenPosition) : default, screenPosition.z > 0f);

            void IncludeBounds(Bounds geometryBounds)
            {
                if (hasBounds)
                    bounds.Encapsulate(geometryBounds);
                else
                {
                    bounds = geometryBounds;
                    hasBounds = true;
                }
            }
        }

        private void OnTransformTargetChanged(GameObject target)
        {
            if (!isOpen)
                return;

            restoreTransformHandles = target != null;
            transformHandles.gameObject.SetActive(false);
        }

        private void OnMapLayerChanged(int index)
        {
            selectedMapLayer = (DashboardMapLayer)Math.Max(0, index);
            RequestMapRefresh();
        }

        private void RequestMapRefresh() => mapRefreshPending = true;

        private DashboardMapLayer CurrentMapLayer => dashboardOverlay.NonHousing ? selectedMapLayer switch
        {
            DashboardMapLayer.Segment => DashboardMapLayer.Category,
            DashboardMapLayer.Dwellings => DashboardMapLayer.GrossFloorArea,
            _ => selectedMapLayer
        } : selectedMapLayer;

        private void RefreshMapColors()
        {
            var composition = dashboardOverlay.NonHousing ? "Grootste functiecategorie" : "Grootste woningsegment";
            if (mapColorSelection.choices[1] != composition)
            {
                mapColorSelection.choices[1] = composition;
                mapColorSelection.choices[2] = dashboardOverlay.NonHousing ? "BVO (m\u00b2)" : "Aantal woningen";
                mapColorSelection.SetValueWithoutNotify(mapColorSelection.choices[(int)selectedMapLayer]);
                mapColorSelection.SetValue((int)selectedMapLayer);
            }
            mapStyling?.Update(CurrentMapLayer,
                isOpen && ObjectBinding?.HasData == true && DashboardColors.HasMapColors(mapColors) ? mapColors : null,
                isOpen ? dashboardOverlay.SelectedProgramPhase : null, dashboardOverlay.NonHousing);
        }

        private void RefreshMapLegend()
        {
            mapLegend.Clear();
            var hasData = ObjectBinding?.HasData == true;
            var hasLinkedObjects = hasData && (ObjectBinding.Objects.Count > 0 || ObjectBinding.ObjObjects.Count > 0 || ObjectBinding.GlbObjects.Count > 0);
            var linkedBlocks = hasData ? ObjectBinding.Objects.Values.Concat(ObjectBinding.ObjObjects.Values).Concat(ObjectBinding.GlbObjects.Values)
                .Select(block => block.Block).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var programBlocks = !hasData ? Enumerable.Empty<string>() : dashboardOverlay.NonHousing
                ? ObjectBinding.Data.NonHousing.Select(row => row.Block) : ObjectBinding.Data.Housing.Select(row => row.Block);
            dashboardOverlay.SetMissingGeometry(programBlocks.Distinct(StringComparer.OrdinalIgnoreCase).Any(block => !linkedBlocks.Contains(block)));
            mapColorEmpty.text = hasData ? "Geen 3D-objecten gekoppeld aan de dashboardgegevens." : "Geen gegevens beschikbaar";
            mapColorContent.EnableInClassList(UtilityClassConstants.HIDDEN, !hasLinkedObjects);
            mapColorEmpty.EnableInClassList(UtilityClassConstants.HIDDEN, hasLinkedObjects);
            if (!hasLinkedObjects || !DashboardColors.HasMapColors(mapColors))
                return;

            switch (CurrentMapLayer)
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
                    foreach (var phase in mapStyling.VisiblePhases)
                        AddMapLegendEntry(DashboardColors.PhaseKey(phase), phase);
                    break;
                case DashboardMapLayer.GrossFloorArea:
                    AddMapLegendEntry("bvo-low", "Minder dan 5.000 m\u00b2");
                    AddMapLegendEntry("bvo-medium", "5.000 tot minder dan 15.000 m\u00b2");
                    AddMapLegendEntry("bvo-high", "Vanaf 15.000 m\u00b2");
                    break;
                case DashboardMapLayer.Category:
                    foreach (var category in DashboardSummary.NonHousingCategories(ObjectBinding.Data))
                        AddMapLegendEntry(DashboardColors.CategoryKey(category), "Meest " + category);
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
            appRoot.Root.AddToClassList(DashboardOpenClass);
            SynchronizePerspective(dashboardOverlay.Q<ToolbarNavigation>());
            MoveViewportEdges();
            appRoot.SetHudVisible(dashboardOverlay, true);
            RefreshDashboardMinimap();
            ObjectBinding.SetObjPickingEnabled(true);
            if (transformHandles != null)
            {
                restoreTransformHandles = transformHandles.gameObject.activeSelf;
                transformHandles.gameObject.SetActive(false);
            }
            dashboardOverlay.SetData(ObjectBinding.Data, dashboardHeader.SelectedBlock);
            RequestMapRefresh();
            foreach (var mapping in selectionService.SelectedMappings.Values)
            {
                if (mapping is not CityJSONMapping cityJson)
                    continue;

                var block = GetObjectBlock(cityJson);
                if (block == null)
                    continue;

                SelectObjectBlock(block.Block, cityJson);
                break;
            }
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

            var bottomHeight = Mathf.Max(dashboardBottomInfo.layout.height, dashboardBottomTools.layout.height);
            var legendWidth = mapColorPanel.layout.width + 2 * mapColorPanel.resolvedStyle.left;
            var legendHeight = mapColorPanel.layout.height + 2 * mapColorPanel.resolvedStyle.top + bottomHeight + dashboardBottomSection.resolvedStyle.bottom;
            dashboardMapArea.EnableInClassList("dashboard-hud__map-area--hide-legend", width < legendWidth || height < legendHeight);
        }

        private void OnMinimapGeometryChanged(GeometryChangedEvent evt)
        {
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
            appRoot.Root.RemoveFromClassList(DashboardOpenClass);
            RestoreViewportEdges();
            if (synchronizePerspective)
                SynchronizePerspective(toolbarNavigation);
            appRoot.SetHudVisible(dashboardOverlay, false);
            ObjectBinding?.SetObjPickingEnabled(false);
            selectionService.Deselect();
            ClearObjectSelection();
            dashboardHeader.SelectBlock(null);
            if (transformHandles != null)
                transformHandles.gameObject.SetActive(restoreTransformHandles && transformHandles.Target != null);
            restoreTransformHandles = false;
            objectSelectionChanged = false;
            dashboardOverlay.SetData(null);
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
