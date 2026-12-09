using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.Functionalities.Wfs;
using Netherlands3D.Functionalities.Wms;
using Netherlands3D.SerializableGisExpressions;
using Netherlands3D.Web.Extensions;
using Unity.Properties;
using UnityEngine;
using UnityEngine.Networking;

namespace Netherlands3D.Catalogs.Catalogs
{
    public class TygronCatalog : ICatalogWithAuthorization
    {
        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public IDictionary<string, object> Metadata { get; } = new Dictionary<string, object>();
        public Uri Uri => uri;
        
        public StoredAuthorization StoredAuthorization => authorization;

        private readonly Uri uri;
        private StoredAuthorization authorization;
        private ICredentialHandler credentialHandler;

        private TygronCatalog(Uri uri, StoredAuthorization auth)
        {
            this.uri = uri;
            Id = "tygron";
            Title = "Tygron dossier";
            Description = "Tygron project";
            SetStoredAuthorization(auth);
            credentialHandler = new CredentialPropertyHandler();
            credentialHandler.Uri = uri;
            if(auth is SessionToken  tygronToken)
                credentialHandler.SessionId = tygronToken.SessionId;
            credentialHandler.OnAuthorizationHandled.AddListener(OnCredentialsHandled);
            credentialHandler.OnAuthorizationUnchanged.AddListener(OnCredentialsHandled);
        }
        
        //todo take values from the new credential panel for assetlibrary entries
        private void ApplyCredentials()
        {
            credentialHandler.UserName = "";
            credentialHandler.PasswordOrKeyOrTokenOrCode = "";
            credentialHandler.ApplyCredentials();
        }

        private void OnCredentialsHandled(Uri uri, StoredAuthorization auth)
        {
            var accepted = auth != null && auth is SessionToken tygronToken && tygronToken.SessionId == Id;
            if(accepted)
                SetStoredAuthorization(auth);
        }

        public void Dispose()
        {
            if(credentialHandler is CredentialPropertyHandler handler)
                handler.Dispose();
        }

        public void SetId(string id)
        {
            Id = id;
            credentialHandler.SessionId = id;
        }

        public void SetTtile(string title)
        {
            Title = title;
        }

        public static async Task<TygronCatalog> CreateAsync(Uri uri, StoredAuthorization auth)
        {
            if (!uri.IsTygron()) return null;

            var catalog = new TygronCatalog(uri, auth);
            await catalog.LoadSessionInfoAsync();
            return catalog;
        }

        public void SetStoredAuthorization(StoredAuthorization storedAuthorization) => authorization = storedAuthorization;
    
        private class TygronService
        {
            public readonly string Id;
            public readonly string Title;
            public readonly string Description;
            public readonly string Path;               // endpoint, no query string
            public readonly string CapabilitiesQuery;  // only used to discover layers
            public readonly string Protocol;

            public TygronService(string id, string title, string description,
                string path, string capabilitiesQuery, string protocol)
            {
                Id = id;
                Title = title;
                Description = description;
                Path = path;
                CapabilitiesQuery = capabilitiesQuery;
                Protocol = protocol;
            }
        }

        // NOTE: I kept your paths. Verify them against a real session
        // (WMS is absolute from the host, WFS is relative to /api/session/).
        private static readonly TygronService[] Services =
        {
            new TygronService("wms", "Tygron WMS", "Tygron Map Service",
                "/web/wms", "SERVICE=WMS&REQUEST=GetCapabilities", "WMS"),

            new TygronService("wfs", "Tygron WFS", "Tygron Feature Service",
                "wfs", "SERVICE=WFS&REQUEST=GetCapabilities", "WFS"),
        };

        public Uri BuildServiceUrl(string path)
        {
            if (path.StartsWith("/"))
                return new Uri(uri.GetLeftPart(UriPartial.Authority) + path);

            return new Uri($"{uri.ToString().TrimEnd('/')}/{path}");
        }

        // ---------------------------------------------------------------
        // Session info
        // ---------------------------------------------------------------

        public async Task LoadSessionInfoAsync()
        {
            EnsureAuthorized();
            
            if(authorization == null) return;

            var endpoint = new Uri($"{this.uri.ToString().TrimEnd('/')}/info/?f=JSON");
            var uri = authorization.SanitizeUrl(endpoint);
            var response = await GetAsync(BuildRequestUrl(uri, authorization));

            var info = JsonUtility.FromJson<TygronSessionInfo>(response);

            Id = info.id.ToString();
            Title = info.name;
            Description = $"Tygron project ({info.projectDomain})";

            Metadata["projectDomain"] = info.projectDomain;
            Metadata["language"] = info.language;
            Metadata["state"] = info.state;
            Metadata["type"] = info.type;
            Metadata["clients"] = info.clients;
            Metadata["loaded"] = info.loaded;
        }

        // ---------------------------------------------------------------
        // Browse / search
        // ---------------------------------------------------------------

        public async Task<ICatalogItemCollection> BrowseAsync(Pagination pagination = null)
        {
            EnsureAuthorized();
            pagination ??= new Pagination();
            var folders = new List<ICatalogItem>();
            
            if(authorization == null)
                return new TygronItemPage(folders.ToArray(), pagination);

            foreach (var service in Services)
            {
                try
                {
                    var folder = await LoadServiceFolderAsync(service);
                    if (folder != null)
                        folders.Add(folder);
                }
                catch (Exception e)
                {
                    // One broken service shouldn't kill the whole catalog.
                    Debug.LogWarning($"Tygron {service.Protocol} could not be loaded: {e.Message}");
                }
            }

            return new TygronItemPage(folders.ToArray(), pagination);
        }

        public async Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
        {
            var collection = await BrowseAsync(pagination);
            return await collection.SearchAsync(query, pagination);
        }

        public async Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
        {
            var collection = await BrowseAsync(pagination);
            return await collection.SearchAsync(expression, pagination);
        }

        private async Task<ICatalogItem> LoadServiceFolderAsync(TygronService service)
        {
            var endpoint = BuildServiceUrl(service.Path);

            var capabilitiesUri = new UriBuilder(endpoint) { Query = service.CapabilitiesQuery }.Uri;
            var sanitized = authorization.SanitizeUrl(capabilitiesUri);
            var xml = await GetAsync(BuildRequestUrl(sanitized, authorization));

            //var records = ParseServiceRecords(service, endpoint, xml).ToArray();
            var records = ParseServiceRecords(service, endpoint, capabilitiesUri, xml).ToArray();
            if (records.Length == 0)
                return null;

            return new FolderItem(
                service.Id,
                service.Title,
                service.Description,
                new TygronItemPage(records, new Pagination())
            );
        }

        private IEnumerable<ICatalogItem> ParseServiceRecords(TygronService service, Uri endpoint, Uri capabilitiesUri, string xml)
        {
            var records = new List<ICatalogItem>();

            if (service.Protocol == "WFS")
            {
                var capabilities = new WfsGetCapabilities(capabilitiesUri, xml);

                var version = capabilities.GetVersion();
                var layerParameter = WfsGetCapabilities.ParameterNameOfTypeNameBasedOnVersion(version);
                var outputFormat = capabilities.GetGeoJsonOutputFormatString();

                foreach (var featureType in capabilities.GetFeatureTypes())
                {
                    var query = $"SERVICE=WFS&VERSION={version}&REQUEST=GetFeature" +
                                $"&{layerParameter}={Uri.EscapeDataString(featureType.Name)}";

                    if (!string.IsNullOrEmpty(featureType.DefaultCRS))
                        query += $"&srsname={featureType.DefaultCRS}";

                    if (!string.IsNullOrEmpty(outputFormat))
                        query += $"&outputFormat={Uri.EscapeDataString(outputFormat)}";

                    records.Add(CreateServiceRecord(
                        $"{service.Id}_{featureType.Name}",
                        string.IsNullOrWhiteSpace(featureType.Title) ? featureType.Name : featureType.Title,
                        $"WFS feature type: {featureType.Name}",
                        new UriBuilder(endpoint) { Query = query }.Uri,
                        service.Protocol,
                        new Dictionary<string, object>
                        {
                            { "layerName", featureType.Name },
                            { "version", version },
                            { "layerParameter", layerParameter },
                            { "requestType", "GetFeature" }
                        }
                    ));
                }
            }
            else if (service.Protocol == "WMS")
            {
                var capabilities = new WmsGetCapabilities(capabilitiesUri, xml);

                foreach (var map in capabilities.GetMaps(256, 256, true))
                {
                    var query =
                        $"SERVICE=WMS&VERSION={map.version}&REQUEST=GetMap" +
                        $"&LAYERS={Uri.EscapeDataString(map.name)}" +
                        $"&STYLES={Uri.EscapeDataString(map.style ?? "default")}" +
                        $"&{map.spatialReferenceType}={Uri.EscapeDataString(map.spatialReference)}" +
                        $"&FORMAT={Uri.EscapeDataString("image/png")}" +
                        "&TRANSPARENT=TRUE";

                    records.Add(CreateServiceRecord(
                        $"{service.Id}_{map.name}",
                        string.IsNullOrWhiteSpace(map.title) ? map.name : map.title,
                        $"WMS layer: {map.name}",
                        new UriBuilder(endpoint) { Query = query }.Uri,
                        service.Protocol,
                        new Dictionary<string, object>
                        {
                            { "layerName", map.name },
                            { "version", map.version },
                            { "layerParameter", "LAYERS" },
                            { "requestType", "GetMap" }
                        }
                    ));
                }
            }

            return records;
        }

        public RecordItem CreateServiceRecord(string id, string title, string description,
            Uri url, string protocol, IDictionary<string, object> metadata = null)
        {
            return new RecordItem(
                id, title, description,
                metadata: metadata ?? new Dictionary<string, object>(),
                url: url,
                protocol: protocol,
                null,
                authorization
            );
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------

        private void EnsureAuthorized()
        {
            if (authorization == null || authorization is FailedOrUnsupported)
                Debug.LogError("Tygron authentication is required.");
        }

        private string BuildRequestUrl(Uri uri, StoredAuthorization storedAuthorization)
        {
            var builder = new UriBuilder(uri);

            if (storedAuthorization is Token token)
            {
                var query = builder.Query.TrimStart('?');
                if (!string.IsNullOrEmpty(query))
                    query += "&";

                query += $"{Uri.EscapeDataString(token.QueryKeyName)}=" +
                         $"{Uri.EscapeDataString(token.QueryKeyValue)}";

                builder.Query = query;
            }

            return builder.Uri.ToString();
        }

        private async Task<string> GetAsync(string url)
        {
            using var request = UnityWebRequest.Get(url);
            var operation = request.SendWebRequest();

            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Tygron request failed: {request.error}");

            return request.downloadHandler.text;
        }

        [Serializable]
        private class TygronSessionInfo
        {
            public int id;
            public string name;
            public string projectDomain;
            public string language;
            public string state;
            public string type;
            public int clients;
            public float loaded;
        }

        private class TygronItemPage : BaseCatalogItemCollectionPage<ICatalogItem[]>
        {
            private readonly ICatalogItem[] items;

            public TygronItemPage(ICatalogItem[] items, Pagination pagination)
                : base(items, pagination)
            {
                this.items = items;
            }

            protected override int MaxNumberOfItems => items.Length;

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                IEnumerable<ICatalogItem> page = items
                    .Skip(pagination.Offset)
                    .Take(pagination.Limit)
                    .ToArray();

                return Task.FromResult(page);
            }

            public override Task<ICatalogItem> GetAsync(string id)
                => Task.FromResult(items.FirstOrDefault(i => i.Id == id));

            public override Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
            {
                pagination ??= new Pagination();
                query ??= "";

                var filtered = items
                    .Where(i => Contains(i.Title, query) || Contains(i.Description, query))
                    .ToArray();

                return Task.FromResult<ICatalogItemCollection>(new TygronItemPage(filtered, pagination));
            }

            public override Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
                => throw new NotSupportedException("Expression-based searching is not supported by Tygron.");

            protected override Task<BaseCatalogItemCollectionPage<ICatalogItem[]>> CreatePageAsyncInternal(
                ICatalogItem[] src, Pagination p)
                => Task.FromResult<BaseCatalogItemCollectionPage<ICatalogItem[]>>(new TygronItemPage(src, p));

            private static bool Contains(string haystack, string needle)
                => haystack != null && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}