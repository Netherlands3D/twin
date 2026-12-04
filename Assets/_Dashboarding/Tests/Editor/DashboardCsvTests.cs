using System.IO;
using System.Reflection;
using Netherlands3D.Dashboarding.DataTypeAdapters;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin.Functionalities;
using Netherlands3D.Twin.Projects;
using NUnit.Framework;
using UnityEngine;

namespace Netherlands3D.Dashboarding.Tests
{
    public class DashboardCsvTests
    {
        [TestCase("DashboardCsvSample.csv", true, false)]
        [TestCase("BuildingColorCsvSample.csv", false, true)]
        public void RoutesEachCsvToOnlyOneAdapter(string fileName, bool supportsDashboard, bool supportsBuildingColors)
        {
            var dashboardProperty = typeof(DashboardingConfigurator).GetProperty("Dashboarding", BindingFlags.Static | BindingFlags.NonPublic);
            var previousDashboarding = (Functionality)dashboardProperty.GetValue(null);
            Functionality dashboarding = null;
            DashboardCsvImportAdapter dashboardAdapter = null;
            SubObjectColorCSVImportAdapter buildingColorAdapter = null;
            try
            {
                dashboarding = ScriptableObject.CreateInstance<Functionality>();
                dashboarding.IsEnabled = true;
                DashboardingConfigurator.Initialize(dashboarding);
                dashboardAdapter = ScriptableObject.CreateInstance<DashboardCsvImportAdapter>();
                buildingColorAdapter = ScriptableObject.CreateInstance<SubObjectColorCSVImportAdapter>();

                var file = new LocalFile { LocalFilePath = GetFixturePath(fileName) };
                Assert.That(dashboardAdapter.Supports(file), Is.EqualTo(supportsDashboard));
                Assert.That(buildingColorAdapter.Supports(file), Is.EqualTo(supportsBuildingColors));
            }
            finally
            {
                DashboardingConfigurator.Initialize(previousDashboarding);
                UnityEngine.Object.DestroyImmediate(dashboardAdapter);
                UnityEngine.Object.DestroyImmediate(buildingColorAdapter);
                UnityEngine.Object.DestroyImmediate(dashboarding);
            }
        }

        [TestCase("dashboard#2026.csv")]
        [TestCase("dashboard%23 met spatie.csv")]
        public void PreservesTheFileNameWhenAProjectUriIsRestored(string fileName)
        {
            var relativePath = Path.Combine("csv", fileName);
            var localPath = Path.Combine(Application.persistentDataPath, relativePath);
            var projectUri = AssetUriFactory.CreateProjectAssetUri(localPath);
            var restoredUri = AssetUriFactory.CreateProjectAssetUri(projectUri.ToString());

            Assert.That(restoredUri.Fragment, Is.Empty);
            Assert.That(restoredUri.Query, Is.Empty);
            Assert.That(Path.GetFullPath(AssetUriFactory.GetLocalPath(restoredUri)), Is.EqualTo(Path.GetFullPath(localPath)));
        }

        private static string GetFixturePath(string fileName)
        {
            return Path.Combine(Application.dataPath, "_Dashboarding", "Tests", "Editor", fileName);
        }
    }
}
