using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.SerializableGisExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace Netherlands3D.Dashboarding
{
    internal sealed record DashboardProjectItem : DataService
    {
        internal Uri ProjectUri { get; }

        internal DashboardProjectItem(string id, string title, string description, Uri projectUri)
            : base("dashboard-project:" + id, title, description)
        {
            ProjectUri = projectUri;
        }
    }

    internal sealed class DashboardProjectCatalogue : InMemoryCatalog, ICatalog
    {
        private static readonly Uri ManifestUri = new(DashboardProjectLink.PublishedLibrary, "catalogue.json");
        private Task refresh;

        internal DashboardProjectCatalogue()
            : base("dashboard-project-library", "Dashboardprojecten", "Gepubliceerde Netherlands3D-dashboardprojecten.")
        {
        }

        async Task<ICatalogItemCollection> ICatalog.BrowseAsync(Pagination pagination)
        {
            await Refresh();
            return await BrowseAsync(pagination ?? new Pagination(0, 1000));
        }

        async Task<ICatalogItemCollection> ICatalog.SearchAsync(string query, Pagination pagination)
        {
            await Refresh();
            return await SearchAsync(query, pagination);
        }

        async Task<ICatalogItemCollection> ICatalog.SearchAsync(Expression expression, Pagination pagination)
        {
            await Refresh();
            return await SearchAsync(expression, pagination);
        }

        private Task Refresh()
        {
            if (refresh == null || refresh.IsCompleted)
                refresh = RefreshFromLibrary();
            return refresh;
        }

        private async Task RefreshFromLibrary()
        {
            // Pages may still have the previous catalogue cached when an editor publishes a change.
            var freshManifest = new UriBuilder(ManifestUri) { Query = $"revision={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" };
            using var request = UnityWebRequest.Get(freshManifest.Uri);
            request.timeout = 15;
            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"De dashboardbibliotheek kon niet worden opgehaald: {request.error}");
                return;
            }

            try
            {
                var projects = ReadManifest(request.downloadHandler.text);
                Clear();
                foreach (var project in projects)
                    Add(project);
            }
            catch (JsonException exception)
            {
                Debug.LogWarning($"De dashboardbibliotheek bevat een ongeldige catalogus: {exception.Message}");
            }
        }

        internal static IReadOnlyList<DashboardProjectItem> ReadManifest(string json)
        {
            if (JObject.Parse(json)["projects"] is not JArray projects)
                throw new JsonSerializationException("Het veld 'projects' ontbreekt.");

            var items = new List<DashboardProjectItem>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var project in projects.OfType<JObject>())
            {
                if (project["id"] is not JValue { Value: string id } ||
                    project["title"] is not JValue { Value: string name })
                    continue;

                var title = name.Trim();
                var uri = DashboardProjectLink.GetProjectUri(DashboardProjectLink.PublishedLibrary, id);
                if (uri == null || string.IsNullOrEmpty(title) || !ids.Add(id))
                    continue;

                var description = (project["description"] as JValue)?.Value as string;
                items.Add(new DashboardProjectItem(id, title, description ?? string.Empty, uri));
            }
            return items;
        }
    }
}
