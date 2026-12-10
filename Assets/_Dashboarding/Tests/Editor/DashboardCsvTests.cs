using System.IO;
using UnityEngine;

namespace Netherlands3D.Dashboarding.Tests
{
    public class DashboardCsvTests
    {
        private static string GetFixturePath(string fileName)
        {
            return Path.Combine(Application.dataPath, "_Dashboarding", "Tests", "Editor", fileName);
        }
    }
}
