using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ICSharpCode.SharpZipLib.Zip;
using Newtonsoft.Json.Linq;

namespace Netherlands3D.Dashboarding
{
    internal static class DashboardProjectLink
    {
        private const string QueryParameter = "dashboardProject";
        private const string ProjectDirectory = "/dashboard-projects/projects/";
        private const string ProjectEntryName = "project.json";

        private static readonly Regex ProjectName = new(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z");

        internal static Uri FromViewerUrl(string viewerUrl)
        {
            if (!Uri.TryCreate(viewerUrl, UriKind.Absolute, out var viewerUri))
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

            if (!ProjectName.IsMatch(projectName))
                throw new FormatException("Invalid dashboard project name.");

            return new Uri(viewerUri, ProjectDirectory + projectName + ".nl3d");
        }

        internal static void ValidateArchive(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            using var archive = new ZipFile(stream);

            // Twin extracts each file by name directly into its project asset directory.
            var fileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipEntry entry in archive)
            {
                if (!entry.IsFile || entry.Name.Length == 0 || entry.Name is "." or ".." ||
                    entry.Name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
                    !fileNames.Add(entry.Name))
                {
                    throw new InvalidDataException("A linked dashboard contains an invalid project entry.");
                }

                if (entry.IsCrypted)
                    throw new InvalidDataException("This linked dashboard requires password-protected import.");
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
