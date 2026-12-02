using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using CsvHelper;
using ICSharpCode.SharpZipLib.Core;
using ICSharpCode.SharpZipLib.Zip;
using JetBrains.Annotations;
using Netherlands3D.Credentials;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Functionalities.AssetBundles;
using Netherlands3D.Services;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.Projects.ExtensionMethods;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SFB;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Netherlands3D.Twin.Projects
{
    /// <summary>
    /// This class manages the state of the project (undo/redo) and handles saving and loading of the project as a file
    /// </summary>
    public class ProjectDataHandler : MonoBehaviour
    {
        [DllImport("__Internal")]
        [UsedImplicitly]
        private static extern void PreventDefaultShortcuts();
        
        [DllImport("__Internal")]
        private static extern void DownloadFromIndexedDB(string filename, string callbackObjectName, string callbackMethodName);

        [DllImport("__Internal")]
        [UsedImplicitly]
        private static extern void SyncFilesToIndexedDB(string callbackObjectName, string callbackMethodName);

        [UsedImplicitly] private DataTypeChain fileImporter; // don't remove, this is used in LoadDefaultProject()
        [UsedImplicitly] private CredentialHandler credentialHandler; // don't remove, this is used in LoadDefaultProject()
        [SerializeField] private string defaultProjectFileName = "ProjectTemplate.nl3d";
       [SerializeField] private InputActionAsset applicationActionMap;

        public UnityEvent OnSaveStarted;
        public UnityEvent OnSaveCompleted;
        public UnityEvent OnLoadStarted;
        public UnityEvent<ProjectData> OnLoadCompleted;
        public UnityEvent OnLoadFailed;

        private static ProjectDataHandler instance;
        
        private string DefaultFileName = "NL3D_Project_";
        private string ProjectFileExtension = "nl3d";
        private string ProjectJsonFileNameInZip = "project.json";

        private ZipOutputStream zipOutputStream;

        private string lastSavePath;
        private Functionality dashboarding;
        private DashboardProjectSaveController dashboardProjectSaveController;
        private DashboardProjectLoadController dashboardProjectLoadController;

        public static ProjectDataHandler Instance
        {
            get
            {
                if (instance == null)
                    instance = FindObjectOfType<ProjectDataHandler>();

                return instance;
            }
            set { instance = value; }
        }

        private void Awake()
        {
            gameObject.name = gameObject.name + Guid.NewGuid();
            
            if (ProjectData.Current == null)
            {
                Debug.LogError("Current ProjectData object reference is not set in ProjectData", this.gameObject);
                return;
            }

            fileImporter = GetComponent<DataTypeChain>();
            credentialHandler = GetComponent<CredentialHandler>();

#if !UNITY_EDITOR && UNITY_WEBGL
            //Prevent default browser shortcuts for saving and undo/redo
            PreventDefaultShortcuts();
#endif
          
        }

        private void Start()
        {
            LoadDefaultProject();
        }

        private void OnEnable()
        {
            FileOpenService fileOpenService = ServiceLocator.GetService<FileOpenService>();
            fileOpenService.AddSupportedDragAndDropExtention("nl3d");
            
            credentialHandler.OnAuthorizationHandled.AddListener(fileImporter.DetermineAdapter);
            
            ToolService tools = ServiceLocator.GetService<ToolService>();
            tools.GetTool(ToolType.OpenProject).onOpen.AddListener(OpenProject);
            tools.GetTool(ToolType.SaveProject).onOpen.AddListener(SaveProject);
            
            InputService input =  ServiceLocator.GetService<InputService>();
            input.OpenProjectAction.performed += OpenProject;
            input.SaveProjectAction.performed += SaveProject;

            dashboarding = Configurator.Dashboarding;
            if (dashboarding != null)
            {
                dashboarding.OnEnableFunctionality.AddListener(OnDashboardingChanged);
                dashboarding.OnDisableFunctionality.AddListener(OnDashboardingChanged);
            }
        }

        private void OnDisable()
        {
            dashboardProjectLoadController?.Dispose();
            dashboardProjectLoadController = null;
            dashboardProjectSaveController?.Dispose();
            dashboardProjectSaveController = null;
            credentialHandler.OnAuthorizationHandled.RemoveListener(fileImporter.DetermineAdapter);
            
            ToolService tools = ServiceLocator.GetService<ToolService>();
            tools.GetTool(ToolType.OpenProject).onOpen.RemoveListener(OpenProject);
            tools.GetTool(ToolType.SaveProject).onOpen.RemoveListener(SaveProject);
            
            InputService input =  ServiceLocator.GetService<InputService>();
            input.OpenProjectAction.performed -= OpenProject;
            input.SaveProjectAction.performed -= SaveProject;

            if (dashboarding != null)
            {
                dashboarding.OnEnableFunctionality.RemoveListener(OnDashboardingChanged);
                dashboarding.OnDisableFunctionality.RemoveListener(OnDashboardingChanged);
            }
        }

        private void OpenProject(InputAction.CallbackContext ctx) => OpenProject();
        private void SaveProject(InputAction.CallbackContext ctx) => SaveProject();

        private void OpenProject()
        {
            FileOpenService fileOpenService = ServiceLocator.GetService<FileOpenService>();
            fileOpenService.OpenFile("nl3d");
            ToolService tools = ServiceLocator.GetService<ToolService>();
            tools.GetTool(ToolType.OpenProject).Close();
        }

        public void SaveProject()
        {
            if (!ProjectExportAccess.IsAllowed)
            {
                ServiceLocator.GetService<ToolService>().GetTool(ToolType.SaveProject).Close();
                return;
            }

            dashboardProjectLoadController?.Cancel();
            if (Configurator.IsDashboardingEnabled)
            {
                dashboardProjectSaveController ??= new DashboardProjectSaveController(this, DefaultFileName, ProjectFileExtension);
                dashboardProjectSaveController.Show();
            }
            else
            {
                SaveAsFile();
            }

            ToolService tools = ServiceLocator.GetService<ToolService>();
            tools.GetTool(ToolType.SaveProject).Close();
        }

        private void LoadDefaultProject()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var url = Path.Combine(Application.streamingAssetsPath, defaultProjectFileName);
            Debug.Log("loading default project file: " + url);
            credentialHandler.Uri = new Uri(url); //url should never be empty and if it is we expect an exception

            credentialHandler.ApplyCredentials();
#else
            var filePath = Path.Combine(Application.persistentDataPath, Application.streamingAssetsPath, defaultProjectFileName);
            Debug.Log("loading default project file: " + filePath);
            LoadFromFile(filePath);
#endif
        }

        public ProjectData LoadFromFile(string filePath)
        {
            return LoadFromFile(filePath, false);
        }

        internal ProjectData LoadLocalFile(string filePath)
        {
            return LoadFromFile(filePath, true);
        }

        private ProjectData LoadFromFile(string filePath, bool allowPasswordPrompt)
        {
            OnLoadStarted.Invoke();

            if (filePath.ToLower().EndsWith(".nl3d"))
            {
                Debug.Log("loading nl3d file: " + filePath);
                ZipFile archive;
                try
                {
                    archive = new ZipFile(filePath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ZipException)
                {
                    Debug.LogWarning($"Project archive could not be opened ({exception.GetType().Name}).");
                    App.Snackbar.DisplayError("Dit projectbestand kan niet worden geopend. Controleer of het een geldig NL3D-project is.");
                    OnLoadFailed.Invoke();
                    return null;
                }

                using ZipFile zf = archive;
                var projectEntry = zf.GetEntry(ProjectJsonFileNameInZip);
                if (projectEntry == null || !projectEntry.IsFile)
                {
                    App.Snackbar.DisplayError("Dit projectbestand bevat geen project.json en kan niet worden geopend.");
                    OnLoadFailed.Invoke();
                    return null;
                }

                if (projectEntry.IsCrypted)
                {
                    if (allowPasswordPrompt && Configurator.IsDashboardingEnabled)
                    {
                        dashboardProjectLoadController ??= new DashboardProjectLoadController(this, ProjectJsonFileNameInZip);
                        dashboardProjectLoadController.Show(filePath);
                        return null;
                    }

                    App.Snackbar.DisplayError("Dit project is beveiligd met een wachtwoord en kan hier niet worden geopend.");
                    OnLoadFailed.Invoke();
                    return null;
                }

                return LoadProjectArchive(zf);
            }

            OnLoadFailed.Invoke();
            return null;
        }

        internal ProjectData LoadProjectArchive(ZipFile zf)
        {
            App.Layers.Remove(ProjectData.Current.RootLayer);
            ProjectData.Current.ClearFunctionalityData();

            Resources.UnloadUnusedAssets();

            foreach (ZipEntry zipEntry in zf)
            {
                // TODO: this does not yet support directories
                if (!zipEntry.IsFile) continue;

                using Stream zipStream = zf.GetInputStream(zipEntry);
                if (zipEntry.Name == ProjectJsonFileNameInZip)
                {
                    using StreamReader sr = new(zipStream);
                    string json = sr.ReadToEnd();

                    if (!LoadJSON(json))
                    {
                        App.Snackbar.DisplayError("De projectgegevens konden niet worden geladen.");
                        OnLoadFailed.Invoke();
                        return null;
                    }
                    continue;
                }

                string fullZipToPath = Path.Combine(Application.persistentDataPath, zipEntry.Name);
                using FileStream streamWriter = File.Create(fullZipToPath);
                zipStream.CopyTo(streamWriter);
            }
            var project = ProjectData.Current;
            UpdateCsvAssets(project, zf);
            ProjectExportAccess.SetAllowed(!zf.GetEntry(ProjectJsonFileNameInZip).IsCrypted);
            OnLoadCompleted.Invoke(project);
            return project;
        }

        private void OnDashboardingChanged()
        {
            if (ProjectData.Current != null)
                UpdateCsvAssets(ProjectData.Current);
        }

        private static void UpdateCsvAssets(ProjectData project, ZipFile archive = null)
        {
            var enabled = Configurator.IsDashboardingEnabled;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed)
                    continue;

                var dashboardCsv = layer.GetProperty<DashboardCsvPropertyData>();
                if (dashboardCsv != null)
                {
                    if (archive != null)
                        dashboardCsv.HasLocalSource = HasCsvAsset(archive, layer.Name, "Dashboard-CSV", dashboardCsv.Url);

                    if (!enabled)
                        dashboardCsv.ClearLoadedData();
                    else if (dashboardCsv.HasLocalSource && dashboardCsv.Data == null)
                        LoadCsvAsset(layer.Name, "Dashboard-CSV", dashboardCsv.LoadFromProjectAsset);
                }

                var buildingColorCsv = layer.GetProperty<CartesianTileSubObjectColorPropertyData>();
                if (buildingColorCsv != null)
                {
                    if (archive != null)
                        buildingColorCsv.HasLocalSource = HasCsvAsset(archive, layer.Name, "Gebouwkleuren-CSV", buildingColorCsv.Data);

                    if (!enabled)
                        buildingColorCsv.ClearLoadedColors();
                    else if (buildingColorCsv.HasLocalSource && buildingColorCsv.Colors == null)
                        LoadCsvAsset(layer.Name, "Gebouwkleuren-CSV", buildingColorCsv.LoadFromProjectAsset);
                }
            }
        }

        private static bool HasCsvAsset(ZipFile archive, string layerName, string sourceType, Uri uri)
        {
            if (uri != null && uri.IsStoredInProject() && archive.GetEntry(uri.LocalPath.TrimStart('/', '\\')) is { IsFile: true })
                return true;

            Debug.LogWarning($"{sourceType} voor laag '{layerName}' ontbreekt in het projectbestand.");
            return false;
        }

        private static void LoadCsvAsset(string layerName, string sourceType, Action load)
        {
            try
            {
                load();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CsvHelperException or FormatException)
            {
                Debug.LogWarning($"{sourceType} voor laag '{layerName}' kon niet worden ingelezen ({exception.GetType().Name}).");
            }
        }

        private readonly JsonSerializerSettings serializerSettings = new()
        {
            TypeNameHandling = TypeNameHandling.Auto,
            Formatting = Formatting.Indented,
            SerializationBinder = new DataContractSerializationBinder(new DefaultSerializationBinder())
        };
        
        private bool LoadJSON(string json)
        {
            try
            {
                JsonConvert.PopulateObject(json, ProjectData.Current, serializerSettings);
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                return false;
            }

            ProjectData.Current.RootLayer.ReconstructParentsRecursive();

            ProjectData.Current.RootLayer.UpdateLayerTreeOrder();
            Debug.Log("Loaded project with uuid: " + ProjectData.Current.UUID);
            ProjectData.Current.OnDataChanged.Invoke(ProjectData.Current);
            ProjectData.Current.LoadVisualizations();
            return true;
        }
        
        public void SaveAsFile()
        {
            if (!ProjectExportAccess.IsAllowed)
                return;

            ProjectData.Current.RefreshUUID();

            // Set the timestamp when the data was saved
            ProjectData.Current.SavedTimestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var readableTimeStamp = DateTime.Now.ToString("yyyy-MM-dd_HHmm");

            string saveDirectory;

#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
            // Windows and Linux standalone builds: save to Downloads
            saveDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
#else
            saveDirectory = Application.persistentDataPath;
#endif
            if (!Directory.Exists(saveDirectory))
                throw new DirectoryNotFoundException($"Save directory does not exist: {saveDirectory}");
            
            var lastSavePath = Path.Combine(saveDirectory, $"{DefaultFileName}{readableTimeStamp}.{ProjectFileExtension}");

            // Start the ZIP output stream
            using (zipOutputStream = new ZipOutputStream(File.Create(lastSavePath)))
            {
                zipOutputStream.SetLevel(9); // 0-9, where 9 means best compression

                var projectData = ProjectData.Current;

                WriteProjectToZip(projectData, zipOutputStream);
                WriteProjectAssetsToZipfile(projectData, zipOutputStream);

                zipOutputStream.Finish();
            }

            Debug.Log("SAVING PROJECT DATA path " + lastSavePath);

            SaveFile(lastSavePath);
        }

        internal void WriteProjectContents(ZipOutputStream outputStream)
        {
            var previousStream = zipOutputStream;
            zipOutputStream = outputStream;
            try
            {
                WriteProjectToZip(ProjectData.Current, outputStream);
                WriteProjectAssetsToZipfile(ProjectData.Current, outputStream);
            }
            finally
            {
                zipOutputStream = previousStream;
            }
        }

        private void WriteProjectAssetsToZipfile(ProjectData projectData, ZipOutputStream zipOutputStream)
        {
            var projectAssets = projectData
                .GetAssets().Where(asset => asset.IsStoredInProject)
                .ToList();
            
            foreach (var layerAsset in projectAssets)
            {
                WriteProjectAssetToZipFile(layerAsset, zipOutputStream);
            }
        }

        private void WriteProjectAssetToZipFile(LayerAsset layerAsset, ZipOutputStream zipOutputStream)
        {
            var relativePath = layerAsset.Uri.LocalPath.TrimStart('\\', '/');
            var absolutePath = Path.Combine(Application.persistentDataPath, relativePath);
            
            var entry = CreateZipEntry(relativePath, zipOutputStream);
            zipOutputStream.PutNextEntry(entry);
            byte[] fileBytes = File.ReadAllBytes(absolutePath);
            zipOutputStream.Write(fileBytes, 0, fileBytes.Length);
        }

        private void WriteProjectToZip(ProjectData projectData, ZipOutputStream zipOutputStream)
        {
            var jsonProject = JsonConvert.SerializeObject(projectData, serializerSettings);
            var entry = CreateZipEntry(ProjectJsonFileNameInZip, zipOutputStream);
            zipOutputStream.PutNextEntry(entry);
            byte[] jsonBytes = System.Text.Encoding.UTF8.GetBytes(jsonProject.ToString());
            zipOutputStream.Write(jsonBytes, 0, jsonBytes.Length);
        }

        private static ZipEntry CreateZipEntry(string name, ZipOutputStream outputStream)
        {
            return new ZipEntry(name)
            {
                AESKeySize = string.IsNullOrEmpty(outputStream.Password) ? 0 : 256
            };
        }

        private void SaveFile(string lastSavePath)
        {
#if !UNITY_EDITOR && UNITY_WEBGL
            this.lastSavePath = lastSavePath;
            SyncFilesToIndexedDB(gameObject.name, "ProjectSavedToIndexedDB");
#elif (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
            //request using native file save dialog where to copy the file from lastSavePath path
            var fileName = Path.GetFileName(lastSavePath);
            var extensions = new[]{new ExtensionFilter("Netherlands3D Project", ProjectFileExtension)};
            var downloadsDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
            var fileTargetPath = StandaloneFileBrowser.SaveFilePanel("Save project", downloadsDirectory, fileName, extensions);
            if (!string.IsNullOrEmpty(fileTargetPath))
            {
                try
                {
                    File.Copy(lastSavePath, fileTargetPath, true);
                    File.Delete(lastSavePath);
                }
                catch (Exception e)
                {
                    Debug.LogError("Could not save project file: " + e.Message);
                }
            }
#elif UNITY_EDITOR
            // Request using file write dialog of unity editor where to copy the file from lastSavePath path
            var fileName = Path.GetFileName(lastSavePath);
            var fileTargetPath = EditorUtility.SaveFilePanel("Save project", Application.persistentDataPath, fileName, ProjectFileExtension);
            if (fileTargetPath.Length > 0)
            {
                File.Copy(lastSavePath, fileTargetPath, true);
            }
            // Open the folder where the file is saved
            if (!string.IsNullOrEmpty(fileTargetPath))
            {
                EditorUtility.RevealInFinder(fileTargetPath);
            }
#endif
        }

        public void AppendFileToZip(string fileName)
        {
            var persistentDataPath = Application.persistentDataPath + "/" + fileName;

            byte[] buffer = new byte[4096];
            var randomFileTag = DateTime.Now.ToString("yyyyMMddHHmmss");
            ZipEntry entry = CreateZipEntry(randomFileTag + "_" + fileName, zipOutputStream);
            zipOutputStream.PutNextEntry(entry);

            using FileStream fs = File.OpenRead(persistentDataPath);
            StreamUtils.Copy(fs, zipOutputStream, buffer);
        }
        
        public void ProjectSavedToIndexedDB()
        {
            var fileName = Path.GetFileName(lastSavePath);
            DownloadFromIndexedDB($"{fileName}", gameObject.name, "DownloadedProject");
        }
        
        public void DownloadedProject()
        {
            Debug.Log("Downloading project file succeeded");
        }

        public void DashboardProjectDownloadCompleted(string requestId)
        {
            dashboardProjectSaveController?.CompleteDownload(requestId, true);
        }

        public void DashboardProjectDownloadFailed(string requestId)
        {
            dashboardProjectSaveController?.CompleteDownload(requestId, false);
        }
    }
}
