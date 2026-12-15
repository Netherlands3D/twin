using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.Functionalities.ObjectInformation;
using Netherlands3D.Services;
using Netherlands3D.Coordinates;
using Netherlands3D.Minimap;
using Netherlands3D.ProjectTime;
using Netherlands3D.Twin.Cameras;
using Netherlands3D.Twin.FloatingOrigin;
using System.IO;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.Projects;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Projects;
using Netherlands3D.UI.Components;
using Netherlands3D.Twin.UI;
using Netherlands3D.Twin.Services;
using Netherlands3D.UI.Panels;
using Netherlands3D.UI_Toolkit;
using Netherlands3D.UI_Toolkit.Scripts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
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
        private TimelineControl dashboardTimeline;
        private DashboardTimelineBinding timelineBinding;
        private TimeService timeService;
        private ToolbarNavigation toolbarNavigation;
        private Button closeButton;
        private bool initialized;
        private bool isOpen;

        private DashboardHUD dashboardHud;
        private DashboardAnnotation dashboardAnnotation;
        private DashboardHeader dashboardHeader;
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
        private DashboardCataloguePanel dashboardCataloguePanel;
        private Uri startupProjectUri;
        private ProjectDataHandler startupProjectHandler;
        private bool startupProjectReady;
        private bool invalidStartupLink;
        private bool loadingLinkedProject;
        private DashboardProjectPasswordDialog linkedProjectPasswordDialog;
        private string protectedLinkedProjectPath;
        private bool ownsProtectedProjectFile;
        private DashboardProjectSaveController projectSaveController;

        [SerializeField] private Functionality dashboardingFunctionality;
        [SerializeField] private MinimapConfig minimapConfig;

        private void Awake()
        {
            DashboardingConfigurator.Initialize(dashboardingFunctionality);

            appRoot = App.UIRoot;
            csvLayerLoader = new CsvLayerLoader(this);
            dashboardingProjectDataHandler = new DashboardingProjectDataHandler();
            dashboardCataloguePanel = new DashboardCataloguePanel(OpenCatalogueProject);
            startupProjectHandler = ProjectDataHandler.Instance;
            if (startupProjectHandler != null)
                startupProjectHandler.OnLoadCompleted.AddListener(OnStartupProjectReady);

            try
            {
                startupProjectUri = DashboardProjectLink.GetStartupProjectUri();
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
            input = ServiceLocator.GetService<InputService>();
            timeService = ServiceLocator.GetService<TimeService>();
            fileOpenService = App.FileOpen;
            cameraService = ServiceLocator.GetService<CameraService>();
            compass = ServiceLocator.GetService<Compass>();
            layerMessageService = ServiceLocator.GetService<LayerMessageService>();
            initialized = true;
            dashboardingProjectDataHandler.Enable();
            dashboardCataloguePanel.Enable();
            Subscribe();

            if (invalidStartupLink)
                App.Snackbar.DisplayError("Deze dashboardlink is ongeldig.");
            else if (startupProjectUri != null)
                OpenLinkedProject(startupProjectUri, false);
        }

        private void OnStartupProjectReady(ProjectData _)
        {
            startupProjectReady = true;
            startupProjectHandler.OnLoadCompleted.RemoveListener(OnStartupProjectReady);
        }

        private void OpenCatalogueProject(Uri uri) => OpenLinkedProject(uri, true);

        private void OpenLinkedProject(Uri uri, bool fromCatalogue)
        {
            if (loadingLinkedProject || linkedProjectPasswordDialog != null || !isActiveAndEnabled)
                return;

            if (startupProjectHandler == null)
            {
                App.Snackbar.DisplayError("Het dashboard kan niet worden geopend omdat de projectlader ontbreekt.");
                return;
            }

            loadingLinkedProject = true;
            StartCoroutine(LoadLinkedProject(uri, fromCatalogue));
        }

        private IEnumerator LoadLinkedProject(Uri uri, bool fromCatalogue)
        {
            try
            {
                yield return DownloadLinkedProject(uri, fromCatalogue);
            }
            finally
            {
                loadingLinkedProject = false;
            }
        }

        private IEnumerator DownloadLinkedProject(Uri uri, bool fromCatalogue)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + 60;
            yield return new WaitUntil(() => startupProjectReady || Time.realtimeSinceStartupAsDouble >= deadline);

            if (!isActiveAndEnabled)
                yield break;

            if (!startupProjectReady)
            {
                App.Snackbar.DisplayError("Het dashboard kan niet worden geopend omdat NL3D niet klaar is met opstarten.");
                yield break;
            }

            using var request = UnityWebRequest.Get(uri);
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
                if (DashboardProjectLink.ValidateArchive(filePath))
                    ShowLinkedProjectPassword(filePath, fromCatalogue, ownsFile: true);
                else
                    FinishLinkedProject(filePath, fromCatalogue);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                App.Snackbar.DisplayError("Het dashboardproject kon niet worden geopend.");
            }
            finally
            {
                if (protectedLinkedProjectPath != filePath)
                    File.Delete(filePath);
            }
        }

        private bool OpenProtectedProjectFromDisk(string filePath)
        {
            if (loadingLinkedProject || linkedProjectPasswordDialog != null)
                return true;

            try
            {
                if (!DashboardProjectLink.ValidateArchive(filePath, fromGallery: false))
                    return false;

                ShowLinkedProjectPassword(filePath, fromCatalogue: false, ownsFile: false);
            }
            catch (Exception exception)
            {
                CloseLinkedProjectPassword();
                Debug.LogWarning($"Protected dashboard validation failed ({exception.GetType().Name}).");
                App.Snackbar.DisplayError("Dit beveiligde dashboardproject kan niet worden geopend.");
                startupProjectHandler.OnLoadFailed.Invoke();
            }
            return true;
        }

        private void ShowLinkedProjectPassword(string filePath, bool fromCatalogue, bool ownsFile)
        {
            linkedProjectPasswordDialog = new DashboardProjectPasswordDialog(
                password => UnlockLinkedProject(password, fromCatalogue), CancelLinkedProjectPassword);
            protectedLinkedProjectPath = filePath;
            ownsProtectedProjectFile = ownsFile;
            appRoot.Root.Add(linkedProjectPasswordDialog);
            linkedProjectPasswordDialog.FocusPassword();
            startupProjectHandler.OnLoadStarted.AddListener(CloseLinkedProjectPassword);
        }

        private void UnlockLinkedProject(string password, bool fromCatalogue)
        {
            string ownedPath = null;
            var linked = ownsProtectedProjectFile;
            try
            {
                ICSharpCode.SharpZipLib.Zip.ZipFile archive;
                try
                {
                    archive = DashboardProjectLink.OpenProtectedArchive(protectedLinkedProjectPath, password);
                }
                catch (Exception exception) when (exception is ICSharpCode.SharpZipLib.Zip.ZipException
                    or System.Security.Cryptography.CryptographicException or Newtonsoft.Json.JsonException or InvalidDataException)
                {
                    linkedProjectPasswordDialog.ShowError("Het wachtwoord is onjuist of het projectbestand is beschadigd.");
                    return;
                }

                using (archive)
                {
                    try
                    {
                        ownedPath = DetachLinkedProjectPassword();
                        if (linked)
                            startupProjectHandler.OnLoadStarted.Invoke();

                        if (startupProjectHandler.LoadProjectArchive(archive) == null)
                            return;

                        ShowOpenedDashboard(fromCatalogue);
                    }
                    finally
                    {
                        archive.Password = null;
                    }
                }
            }
            catch (Exception exception)
            {
                CloseLinkedProjectPassword();
                Debug.LogWarning($"Linked dashboard import failed ({exception.GetType().Name}).");
                App.Snackbar.DisplayError("Het dashboardproject kon niet worden geopend.");
                startupProjectHandler.OnLoadFailed.Invoke();
            }
            finally
            {
                if (ownedPath != null)
                    File.Delete(ownedPath);
            }
        }

        private void CancelLinkedProjectPassword()
        {
            var notifyFailure = linkedProjectPasswordDialog != null && !ownsProtectedProjectFile;
            CloseLinkedProjectPassword();
            if (notifyFailure)
                startupProjectHandler.OnLoadFailed.Invoke();
        }

        private void CloseLinkedProjectPassword()
        {
            var ownedPath = DetachLinkedProjectPassword();
            if (ownedPath != null)
                File.Delete(ownedPath);
        }

        private string DetachLinkedProjectPassword()
        {
            if (linkedProjectPasswordDialog == null)
                return null;

            var ownedPath = ownsProtectedProjectFile ? protectedLinkedProjectPath : null;
            protectedLinkedProjectPath = null;
            ownsProtectedProjectFile = false;
            startupProjectHandler.OnLoadStarted.RemoveListener(CloseLinkedProjectPassword);
            linkedProjectPasswordDialog.RemoveFromHierarchy();
            linkedProjectPasswordDialog = null;
            return ownedPath;
        }

        private void FinishLinkedProject(string filePath, bool fromCatalogue)
        {
            if (startupProjectHandler.LoadFromFile(filePath) == null)
                throw new InvalidDataException("The viewer did not load the dashboard project.");

            ShowOpenedDashboard(fromCatalogue);
        }

        private void ShowOpenedDashboard(bool fromCatalogue)
        {
            if (fromCatalogue)
                App.Tools.GetTool(ToolType.AssetLibrary).Close();

            dashboardingFunctionality.IsEnabled = true;
            OpenDashboard();
        }

        private bool SaveDashboardProject(string prefix, string extension)
        {
            if (!dashboardingFunctionality.IsEnabled)
                return false;

            if (linkedProjectPasswordDialog != null || loadingLinkedProject)
                return true;

            projectSaveController ??= new DashboardProjectSaveController(startupProjectHandler, prefix, extension, this);
            projectSaveController.Show();
            return true;
        }

        public void DashboardProjectDownloadCompleted(string requestId) => projectSaveController?.CompleteDownload(requestId, true);

        public void DashboardProjectDownloadFailed(string requestId) => projectSaveController?.CompleteDownload(requestId, false);

        private void OnEnable()
        {
            csvLayerLoader.Enable();

            if (initialized)
            {
                dashboardingProjectDataHandler.Enable();
                dashboardCataloguePanel.Enable();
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
            if (startupProjectHandler != null)
            {
                startupProjectHandler.SaveProjectHandler = SaveDashboardProject;
                startupProjectHandler.OpenProtectedProjectHandler = OpenProtectedProjectFromDisk;
            }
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
            MeasureCollapsedLegend();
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
            CloseLinkedProjectPassword();
            projectSaveController?.Dispose();
            projectSaveController = null;
            if (startupProjectHandler != null)
            {
                if (startupProjectHandler.SaveProjectHandler == SaveDashboardProject)
                    startupProjectHandler.SaveProjectHandler = null;
                if (startupProjectHandler.OpenProtectedProjectHandler == OpenProtectedProjectFromDisk)
                    startupProjectHandler.OpenProtectedProjectHandler = null;
            }
            CloseDashboard(synchronizePerspective: false);
            if (initialized)
            {
                dashboardCataloguePanel.Disable();
                dashboardingProjectDataHandler.Disable();
            }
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
            if (startupProjectHandler != null && !startupProjectReady)
                startupProjectHandler.OnLoadCompleted.RemoveListener(OnStartupProjectReady);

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
            dashboardHeader.SetProjectTitle(ObjectBinding.Data?.ProjectTitle);
            SetLogoSource(ObjectBinding.Source);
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
            selectionService.SelectCityJsonMapping.AddListener(OnCityJsonSelected);
            selectionService.OnDeselect.AddListener(OnObjectDeselected);
            selectionService.AddSelectionPredicate(AllowNormalSelection);
            transformHandles?.SetTarget.AddListener(OnTransformTargetChanged);
            dashboardHeader.BlockClicked.AddListener(OnBlockClicked);
            tableBinding.ProgramSelectionChanged.AddListener(RequestMapRefresh);
            SynchronizePerspective(dashboardHud.Q<ToolbarNavigation>());
            MoveViewportEdges();
            closeButton.clicked += CloseDashboard;
            appContainer.AddToClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, true);
            mapStyling = new DashboardMapStyling(ObjectBinding, timeService);
            ObjectBinding.Changed.AddListener(OnMapDataChanged);
            ObjectBinding.Changed.AddListener(RefreshProjectTitle);
            mapColorSelection.DropDownValueChanged.AddListener(OnMapLayerChanged);
            paletteSource.RegisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            DashboardColors.Read(paletteSource.customStyle, mapColors);
            tableBinding.Enable();
            ObjectBinding.Enable();
            timelineBinding = new DashboardTimelineBinding(dashboardTimeline, App.Layers, timeService);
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
            SubscribeViewport();
            UpdateMapControlsVisibility();
            RefreshDashboardMinimap();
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
            closeButton.clicked -= CloseDashboard;
            appContainer.RemoveFromClassList(DashboardOpenClass);
            appRoot.SetHudVisible(dashboardHud, false);
            paletteSource.UnregisterCallback<CustomStyleResolvedEvent>(OnMapStylesResolved);
            mapColorSelection.DropDownValueChanged.RemoveListener(OnMapLayerChanged);
            ObjectBinding.Changed.RemoveListener(OnMapDataChanged);
            ObjectBinding.Changed.RemoveListener(RefreshProjectTitle);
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
            SetLogoSource(null);
        }
    }
}
