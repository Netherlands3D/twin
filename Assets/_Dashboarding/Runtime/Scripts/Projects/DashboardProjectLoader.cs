using System.IO;
using ICSharpCode.SharpZipLib.Zip;
using Newtonsoft.Json.Linq;

namespace Netherlands3D.Dashboarding.Projects
{
    internal static class DashboardProjectLoader
    {
        internal const string ProjectFileName = "project.json";

        public static ZipFile OpenValidatedArchive(string filePath, string password, string projectFileName)
        {
            var archive = new ZipFile(filePath);
            try
            {
                archive.Password = password;
                var projectEntry = archive.GetEntry(projectFileName);
                if (projectEntry == null || !projectEntry.IsFile || !projectEntry.IsCrypted)
                    throw new InvalidDataException("The protected project definition is missing.");

                // Validate every entry before the existing loader changes the current project or writes assets.
                if (!archive.TestArchive(true))
                    throw new InvalidDataException("The project archive could not be validated.");

                using var reader = new StreamReader(archive.GetInputStream(projectEntry));
                var project = JObject.Parse(reader.ReadToEnd());
                if (project["rootLayer"] is not JObject)
                    throw new InvalidDataException("The project definition does not contain a root layer.");

                return archive;
            }
            catch
            {
                archive.Password = null;
                archive.Close();
                throw;
            }
        }
    }
}
