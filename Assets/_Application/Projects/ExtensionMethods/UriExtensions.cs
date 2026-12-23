using System;

namespace Netherlands3D.Web.Extensions
{
    public static class UriExtensions
    {
        public static bool IsStoredInProject(this Uri uri)
        {
            return uri.Scheme == "project";
        }

        public static bool IsRemoteAsset(this Uri uri)
        {
            return uri.Scheme is "http" or "https";
        }
        
        public static bool IsStreamingAssets(this Uri uri)
        {
            return uri.Scheme == "streamingassets";
        }

        public static bool IsTygron(this Uri uri)
        {
            return uri.Host.Equals("engine.tygron.com", StringComparison.OrdinalIgnoreCase) || uri.Host.Equals("geo.tygron.com", StringComparison.OrdinalIgnoreCase);
            
        }
        
    }
}