using System;
using System.IO;
using System.Runtime.InteropServices;
using ICSharpCode.SharpZipLib.Zip;
using Netherlands3D.Twin.Projects;
using SFB;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Netherlands3D.Dashboarding.Projects
{
    internal sealed class DashboardProjectSaver
    {
        internal sealed class SaveRequest
        {
            public DateTime SavedAt { get; }
            public string EditablePath { get; }
            public string ProtectedPath { get; }
            public bool FilesExist => File.Exists(EditablePath) || File.Exists(ProtectedPath);

            public SaveRequest(DateTime savedAt, string editablePath, string protectedPath)
            {
                SavedAt = savedAt;
                EditablePath = editablePath;
                ProtectedPath = protectedPath;
            }
        }

        [DllImport("__Internal")]
        private static extern void DownloadFilesFromIndexedDB(string filenames, string callbackObject, string completedMethod, string failedMethod, string requestId);

        private readonly ProjectDataHandler projectDataHandler;
        private readonly DashboardBehaviour callbackHost;
        private readonly string fileNamePrefix;
        private readonly string fileExtension;
        private string downloadRequestId;

        public bool IsDownloading => downloadRequestId != null;

        public DashboardProjectSaver(ProjectDataHandler projectDataHandler, string fileNamePrefix, string fileExtension, DashboardBehaviour callbackHost)
        {
            this.projectDataHandler = projectDataHandler;
            this.callbackHost = callbackHost;
            this.fileNamePrefix = fileNamePrefix;
            this.fileExtension = fileExtension;
        }

        public SaveRequest Prepare()
        {
            if (!ProjectExportAccess.IsAllowed)
                return null;

            if (!DashboardingConfigurator.IsDashboardingEnabled)
                throw new InvalidOperationException("Password-protected project saving requires Dashboarding to be enabled.");

            var directory = Application.persistentDataPath;
#if (UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR
            directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
#endif
#if UNITY_EDITOR
            directory = EditorUtility.OpenFolderPanel("Projectbestanden opslaan", directory, string.Empty);
            if (string.IsNullOrEmpty(directory))
                return null;
#elif UNITY_STANDALONE
            var directories = StandaloneFileBrowser.OpenFolderPanel("Projectbestanden opslaan", directory, false);
            if (directories.Length == 0 || string.IsNullOrEmpty(directories[0]))
                return null;
            directory = directories[0];
#endif
            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException("The project save directory does not exist.");

            var savedAt = DateTime.Now;
            var fileName = $"{fileNamePrefix}{savedAt:yyyy-MM-dd_HHmmss}.{fileExtension}";
            return new SaveRequest(savedAt, Path.Combine(directory, fileName), Path.Combine(directory, GetProtectedFileName(fileName)));
        }

        public void Save(SaveRequest request, string password)
        {
            if (!ProjectExportAccess.IsAllowed)
                return;

            if (!DashboardingConfigurator.IsDashboardingEnabled || string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Dashboarding and a password are required to save protected project copies.");
            if (IsDownloading)
                throw new InvalidOperationException("Project downloads are already in progress.");

            ProjectData.Current.RefreshUUID();
            ProjectData.Current.SavedTimestamp = request.SavedAt.ToString("yyyyMMddHHmmss");
            var suffix = $".{Guid.NewGuid():N}.tmp";
            var editableStagingPath = request.EditablePath + suffix;
            var protectedStagingPath = request.ProtectedPath + suffix;
            try
            {
                WriteProjectArchive(editableStagingPath, null);
                WriteProjectArchive(protectedStagingPath, password);
                MoveIntoPlace(protectedStagingPath, request.ProtectedPath);
                MoveIntoPlace(editableStagingPath, request.EditablePath);
            }
            finally
            {
                File.Delete(editableStagingPath);
                File.Delete(protectedStagingPath);
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            downloadRequestId = Guid.NewGuid().ToString();
            try
            {
                var filenames = Newtonsoft.Json.JsonConvert.SerializeObject(new[] { Path.GetFileName(request.EditablePath), Path.GetFileName(request.ProtectedPath) });
                DownloadFilesFromIndexedDB(filenames, callbackHost.gameObject.name, nameof(DashboardBehaviour.DashboardProjectDownloadCompleted), nameof(DashboardBehaviour.DashboardProjectDownloadFailed), downloadRequestId);
            }
            catch
            {
                downloadRequestId = null;
                throw;
            }
#elif UNITY_EDITOR
            EditorUtility.RevealInFinder(request.ProtectedPath);
#endif
        }

        public bool CompleteDownload(string requestId)
        {
            if (downloadRequestId == null || downloadRequestId != requestId)
                return false;

            downloadRequestId = null;
            return true;
        }

        public void CancelDownload()
        {
            downloadRequestId = null;
        }

        private static void MoveIntoPlace(string stagingPath, string destination)
        {
            if (File.Exists(destination))
                File.Replace(stagingPath, destination, null);
            else
                File.Move(stagingPath, destination);
        }

        private void WriteProjectArchive(string path, string password)
        {
            using var outputStream = new ZipOutputStream(File.Open(path, FileMode.CreateNew));
            outputStream.SetLevel(9);
            outputStream.Password = password;
            try
            {
                projectDataHandler.WriteProjectContents(outputStream);
                outputStream.Finish();
            }
            finally
            {
                outputStream.Password = null;
            }

            Debug.Log("SAVING PROJECT DATA path " + path);
        }

        private static string GetProtectedFileName(string fileName)
        {
            return Path.GetFileNameWithoutExtension(fileName) + "_beveiligd" + Path.GetExtension(fileName);
        }
    }
}
