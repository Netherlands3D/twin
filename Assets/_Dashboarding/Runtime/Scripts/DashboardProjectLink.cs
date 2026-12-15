using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ICSharpCode.SharpZipLib.Zip;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Netherlands3D.Dashboarding
{
    internal static class DashboardProjectLink
    {
        private const string QueryParameter = "dashboardProject";
        private const string ProjectDirectory = "/dashboard-projects/projects/";
        private const string ProjectEntryName = "project.json";
        private const long MaxDownloadSize = 50_000_000;
        private const long MaxExtractedSize = 500_000_000;

        internal static readonly Uri PublishedLibrary = new("https://netherlands3d.eu/dashboard-projects/");
        private static readonly Regex ProjectName = new(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z");
        private static readonly Regex ReservedEntryName = new(@"\A(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[1-9¹²³]) *(?:\.|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex InvalidEntryCharacters = new("[<>:\"/\\\\|?*\\x00-\\x1f]");

        internal static Uri GetProjectUri(Uri origin, string projectName) =>
            !string.IsNullOrEmpty(projectName) && ProjectName.IsMatch(projectName)
                ? new Uri(origin, ProjectDirectory + projectName + ".nl3d")
                : null;

        internal static Uri GetStartupProjectUri()
        {
#if UNITY_EDITOR
            var editorUrl = SessionState.GetString(EditorLinkKey, string.Empty);
            SessionState.EraseString(EditorLinkKey);
            return FromViewerUrl(editorUrl);
#else
            return FromViewerUrl(Application.absoluteURL);
#endif
        }

#if UNITY_EDITOR
        private const string EditorLinkKey = "Netherlands3D.Dashboarding.NextPlayLink";
        private const string EditorMenu = "Netherlands3D/Dashboarding/Use Clipboard Link on Next Play";

        [MenuItem(EditorMenu, true)]
        private static bool CanQueueEditorLink() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(EditorMenu)]
        private static void QueueEditorLink()
        {
            var viewerUrl = GUIUtility.systemCopyBuffer.Trim();
            try
            {
                if (FromViewerUrl(viewerUrl) == null)
                    throw new FormatException("Expected a Twin link containing a dashboardProject parameter.");

                SessionState.SetString(EditorLinkKey, viewerUrl);
                Debug.Log("Dashboard link queued. Enter Play Mode from the ConfigLoader scene to test it.");
            }
            catch (FormatException exception)
            {
                SessionState.EraseString(EditorLinkKey);
                Debug.LogWarning(exception.Message);
            }
        }
#endif

        internal static Uri FromViewerUrl(string viewerUrl)
        {
            if (!Uri.TryCreate(viewerUrl, UriKind.Absolute, out var viewerUri) ||
                (viewerUri.Scheme != Uri.UriSchemeHttps && viewerUri.Scheme != Uri.UriSchemeHttp))
                return null;

            string projectName = null;
            foreach (var parameter in viewerUri.Query.TrimStart('?').Split('&'))
            {
                var separator = parameter.IndexOf('=');
                var key = separator < 0 ? parameter : parameter.Substring(0, separator);
                if (Uri.UnescapeDataString(key) != QueryParameter)
                    continue;

                if (projectName != null || separator < 0)
                    throw new FormatException("Expected one dashboard project name.");

                projectName = Uri.UnescapeDataString(parameter.Substring(separator + 1));
            }

            if (projectName == null)
                return null;

            // The Protofunk preview uses the official published library.
            var library = viewerUri.Host == "protofunk.github.io" ? PublishedLibrary : viewerUri;
            return GetProjectUri(library, projectName)
                   ?? throw new FormatException("Invalid dashboard project name.");
        }

        internal static void ValidateArchive(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            if (stream.Length > MaxDownloadSize)
                throw new InvalidDataException("The linked project is larger than 50 MB.");

            using var archive = new ZipFile(stream);

            // Twin extracts each file by name directly into its project asset directory.
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalSize = 0;
            foreach (ZipEntry entry in archive)
            {
                if (!entry.IsFile || entry.Name.Length == 0 || entry.Name[^1] is '.' or ' ' ||
                    InvalidEntryCharacters.IsMatch(entry.Name) || ReservedEntryName.IsMatch(entry.Name) ||
                    !fileNames.Add(entry.Name))
                {
                    throw new InvalidDataException("A linked dashboard contains an invalid project entry.");
                }

                if (entry.IsCrypted)
                    throw new InvalidDataException("This linked dashboard requires password-protected import.");

                if (entry.Size < 0 || entry.Size > MaxExtractedSize - totalSize)
                    throw new InvalidDataException("The linked project expands beyond 500 MB.");
                totalSize += entry.Size;
            }

            var projectEntry = archive.GetEntry(ProjectEntryName);
            if (projectEntry?.Name != ProjectEntryName || !archive.TestArchive(true))
                throw new InvalidDataException("The linked dashboard is not a valid NL3D archive.");

            using var reader = new StreamReader(archive.GetInputStream(projectEntry));
            if (JObject.Parse(reader.ReadToEnd())["rootLayer"] is not JObject)
                throw new InvalidDataException("The linked dashboard is missing its project layers.");
        }
    }
}
