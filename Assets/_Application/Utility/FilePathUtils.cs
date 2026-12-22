using System.IO;

namespace Netherlands3D.Twin.Utility
{
    public static class FilePathUtils
    {
        public static bool AreEqual(string path1, string path2)
        {
            return Path.GetFullPath(path1) == Path.GetFullPath(path2);
        }
    }
}
