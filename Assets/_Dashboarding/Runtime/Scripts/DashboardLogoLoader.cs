using System;
using System.IO;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Dashboarding
{
    internal static class DashboardLogoLoader
    {
        internal static bool TryLoad(Uri source, out Texture2D texture)
        {
            texture = null;
            if (source == null || source.Scheme != "project")
                return false;

            var extension = Path.GetExtension(source.LocalPath);
            if (!string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase) && !string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase))
                return false;

            var loaded = new Texture2D(2, 2);
            try
            {
                if (loaded.LoadImage(File.ReadAllBytes(AssetUriFactory.GetLocalPath(source)), true))
                {
                    texture = loaded;
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or UnityException)
            {
                return false;
            }
            finally
            {
                if (texture == null)
                    UnityEngine.Object.Destroy(loaded);
            }

            return false;
        }
    }
}
