using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Functionalities.ObjectInformation;
using Netherlands3D.Services;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.UI.Components;
using Netherlands3D.Twin.UI;
using Netherlands3D.UI.Panels;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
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
        private SelectionService selectionService;
        private TransformHandleInterfaceToggle transformHandles;
        private bool restoreTransformHandles;
        private readonly HashSet<CityJSONMapping> selectedObjects = new();
        private readonly HashSet<(MeshRenderer Renderer, int MaterialIndex)> selectedMeshObjects = new();
        private (MeshRenderer Renderer, int MaterialIndex)? pendingMeshSelection;
        private bool objectSelectionChanged;
        private bool mapRefreshPending;
        private FileOpenService fileOpenService;
        private InputAction toggleDashboardAction;
        private AppRootBehaviour appRoot;
        private VisualElement appContainer;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private bool initialized;
        private bool isOpen;

        private DashboardHUD dashboardHud;
        private DashboardAnnotation dashboardAnnotation;
        private DashboardHeader dashboardHeader;
        private DashboardDataBinding dataBinding;
        private DashboardCsvPropertyData logoSource;
        private Texture2D logoTexture;

        private DashboardingProjectDataHandler dashboardingProjectDataHandler;
        private CsvLayerLoader csvLayerLoader;
        private DashboardTableBinding tableBinding;
        internal DashboardObjectBinding ObjectBinding { get; private set; }
        internal CityJSONMapping SelectedObjectMapping { get; private set; }
        internal (MeshRenderer Renderer, int MaterialIndex)? SelectedMeshObject { get; private set; }
        internal DashboardObjectData.BlockData SelectedObjectBlock => GetObjectBlock(SelectedObjectMapping) ?? GetObjectBlock(SelectedMeshObject);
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
            if (dashboardHud != null)
            {
                appRoot.RegisterHUD(dashboardHud);
                dashboardHud.PlaceBehind(appRoot.Root.Q<SnackbarPanel>());
            }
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
                if (!isOpen || !dashboardingFunctionality.IsEnabled)
                    yield break;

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
                    tableBinding.SetBlock(dashboardHeader.SelectedBlock);
                    dashboardAnnotation.SetData(SelectedObjectBlock);
                }
                if (mapRefreshPending)
                {
                    mapRefreshPending = false;
                    RefreshMapColors();
                    RefreshMapLegend();
                }
                mapStyling.ApplyPendingColors();
                UpdateAnnotationPosition();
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

            ObjectBinding?.SetObjPickingEnabled(true);
            dashboardHeader.SetBlocks(ObjectBinding?.HasData == true ? ObjectBinding.BlockIdentifiers : Array.Empty<string>());
            tableBinding.SetData(ObjectBinding?.Data, dashboardHeader.SelectedBlock);
            var linkedBlocks = ObjectBinding?.HasData == true
                ? ObjectBinding.Objects.Values.Concat(ObjectBinding.ObjObjects.Values).Concat(ObjectBinding.GlbObjects.Values)
                    .Select(block => block.Block).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dashboardHeader.SetLinkedBlocks(linkedBlocks);
            if (dashboardHeader.SelectedBlock != null)
            {
                SelectObjectBlock(dashboardHeader.SelectedBlock, reopenAnnotation: false);
                if (SelectedObjectBlock == null)
                    objectSelectionChanged = false;
            }
            else if (selectedObjects.Count > 0 || selectedMeshObjects.Count > 0)
                selectionService.Deselect();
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
            tableBinding.SetBlock(block);
        }

        private void SelectObjectBlock(string block, CityJSONMapping primary = null, (MeshRenderer Renderer, int MaterialIndex)? meshPrimary = null, bool reopenAnnotation = true)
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
            if (reopenAnnotation)
                dashboardAnnotation.Reopen();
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
            if (!isOpen || !dashboardingFunctionality.IsEnabled)
                return;

            selectedMapLayer = (DashboardMapLayer)Math.Max(0, index);
            RequestMapRefresh();
        }

        private void RequestMapRefresh() => mapRefreshPending = true;

        private DashboardMapLayer CurrentMapLayer => tableBinding.NonHousing ? selectedMapLayer switch
        {
            DashboardMapLayer.Segment => DashboardMapLayer.Category,
            DashboardMapLayer.Dwellings => DashboardMapLayer.GrossFloorArea,
            _ => selectedMapLayer
        } : selectedMapLayer;

        private void RefreshMapColors()
        {
            var composition = tableBinding.NonHousing ? "Grootste functiecategorie" : "Grootste woningsegment";
            if (mapColorSelection.choices[1] != composition)
            {
                mapColorSelection.choices[1] = composition;
                mapColorSelection.choices[2] = tableBinding.NonHousing ? "BVO (m\u00b2)" : "Aantal woningen";
                mapColorSelection.SetValueWithoutNotify(mapColorSelection.choices[(int)selectedMapLayer]);
                mapColorSelection.SetValue((int)selectedMapLayer);
            }
            mapStyling?.Update(CurrentMapLayer,
                isOpen && ObjectBinding?.HasData == true && DashboardColors.HasMapColors(mapColors) ? mapColors : null,
                isOpen ? tableBinding.SelectedProgramPhase : null, tableBinding.NonHousing);
        }

        private void RefreshMapLegend()
        {
            mapLegend.Clear();
            var hasData = ObjectBinding?.HasData == true;
            var hasLinkedObjects = hasData && (ObjectBinding.Objects.Count > 0 || ObjectBinding.ObjObjects.Count > 0 || ObjectBinding.GlbObjects.Count > 0);
            var linkedBlocks = hasData ? ObjectBinding.Objects.Values.Concat(ObjectBinding.ObjObjects.Values).Concat(ObjectBinding.GlbObjects.Values)
                .Select(block => block.Block).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var programBlocks = !hasData ? Enumerable.Empty<string>() : tableBinding.NonHousing
                ? ObjectBinding.Data.NonHousing.Select(row => row.Block) : ObjectBinding.Data.Housing.Select(row => row.Block);
            tableBinding.SetMissingGeometry(programBlocks.Distinct(StringComparer.OrdinalIgnoreCase).Any(block => !linkedBlocks.Contains(block)));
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

        private void OnDisable()
        {
            CloseDashboard();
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

        private void OnDestroy()
        {
            ObjectBinding?.Dispose();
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
            dashboardAnnotation = dashboardHud.Q<DashboardAnnotation>("DashboardAnnotation");
            selectionService = ServiceLocator.GetService<SelectionService>();
            transformHandles = ServiceLocator.GetService<TransformHandleInterfaceToggle>();
            tableBinding = new DashboardTableBinding(dashboardHud);
            ObjectBinding = new DashboardObjectBinding(App.Layers, dashboardingFunctionality);
            closeButton = dashboardHud.Q<Button>("CloseDashboard");
            mapColorPanel = dashboardHud.Q("DashboardMapColors");
            paletteSource = mapColorPanel;
            mapColorContent = mapColorPanel.Q("MapColorContent");
            mapColorEmpty = mapColorPanel.Q<Label>("MapColorEmpty");
            mapColorSelection = mapColorPanel.Q<DropDown>("ColorMode");
            mapLegend = mapColorPanel.Q("ColorLegend");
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
            selectionService.SelectCityJsonMapping.AddListener(OnCityJsonSelected);
            selectionService.OnDeselect.AddListener(OnObjectDeselected);
            selectionService.AddSelectionPredicate(AllowNormalSelection);
            transformHandles?.SetTarget.AddListener(OnTransformTargetChanged);
            dashboardHeader.BlockClicked.AddListener(OnBlockClicked);
            tableBinding.ProgramSelectionChanged.AddListener(RequestMapRefresh);
            closeButton.clicked += CloseDashboard;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            mapStyling = new DashboardMapStyling(ObjectBinding);
            ObjectBinding.Changed.AddListener(OnMapDataChanged);
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            tableBinding.Enable();
            ObjectBinding.Enable();
            if (transformHandles != null)
            {
                restoreTransformHandles = transformHandles.gameObject.activeSelf;
                transformHandles.gameObject.SetActive(false);
            }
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
            dataBinding = new DashboardDataBinding(App.Layers);
            dataBinding.Changed.AddListener(RefreshProjectTitle);
            RefreshProjectTitle();
            mapColorCoroutine = StartCoroutine(ApplyMapColors());
        }

        private void CloseDashboard()
        {
            if (!isOpen) return;

            isOpen = false;
            selectionService.SelectCityJsonMapping.RemoveListener(OnCityJsonSelected);
            selectionService.OnDeselect.RemoveListener(OnObjectDeselected);
            selectionService.RemoveSelectionPredicate(AllowNormalSelection);
            transformHandles?.SetTarget.RemoveListener(OnTransformTargetChanged);
            dashboardHeader.BlockClicked.RemoveListener(OnBlockClicked);
            tableBinding.ProgramSelectionChanged.RemoveListener(RequestMapRefresh);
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
            tableBinding.Disable();
            tableBinding.ShowData(null);
            selectionService.Deselect();
            ClearObjectSelection();
            dashboardAnnotation.SetData(null);
            dashboardAnnotation.SetPosition(default, false);
            mapStyling.Dispose();
            mapStyling = null;
            dashboardHeader.SelectBlock(null);
            if (transformHandles != null)
                transformHandles.gameObject.SetActive(restoreTransformHandles && transformHandles.Target != null);
            restoreTransformHandles = false;
            objectSelectionChanged = false;
            pendingMeshSelection = null;
            mapRefreshPending = false;
            ObjectBinding.Disable();
            dataBinding.Changed.RemoveListener(RefreshProjectTitle);
            dataBinding.Dispose();
            dataBinding = null;
            SetLogoSource(null);
        }
    }
}
