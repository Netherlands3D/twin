using System;
using System.IO;
using ICSharpCode.SharpZipLib.Zip;
using Netherlands3D.Dashboarding.Projects;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers.LayerPresets;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Dashboarding.DataTypeAdapters
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/Dashboard Protected Project Import Adapter", fileName = "DashboardProtectedProjectImportAdapter")]
    public sealed class DashboardProtectedProjectImportAdapter : ScriptableObject, IDataTypeAdapter<LayerPresetResult>
    {
        public bool Supports(LocalFile localFile)
        {
            if (!Uri.TryCreate(localFile.SourceUrl, UriKind.Absolute, out var source) || source.Scheme != "project" || !localFile.LocalFilePath.EndsWith(".nl3d", StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                using var archive = new ZipFile(localFile.LocalFilePath);
                return archive.GetEntry(DashboardProjectLoader.ProjectFileName) is { IsFile: true, IsCrypted: true };
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ZipException)
            {
                return false;
            }
        }

        public LayerPresetResult Execute(LocalFile localFile)
        {
            var projectDataHandler = ProjectDataHandler.Instance;
            projectDataHandler.OnLoadStarted.Invoke();

            var protection = DashboardProjectProtection.Instance;
            if (protection == null || !protection.TryOpen(localFile.LocalFilePath, DashboardProjectLoader.ProjectFileName))
            {
                App.Snackbar.DisplayError("Dit beveiligde project kun je alleen openen in een NL3D-viewer met dashboarding.");
                projectDataHandler.OnLoadFailed.Invoke();
            }

            // The dialog completes the project load; the file importer must not add a layer or try another adapter.
            return new LayerPresetResult();
        }
    }
}
