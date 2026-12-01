
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.SerializableGisExpressions;
using UnityEngine;

namespace Netherlands3D.Catalogs.Catalogs
{
    public class TygronCatalog : ICatalog
    {
        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }

        public IDictionary<string, object> Metadata { get; } = new Dictionary<string, object>();

        private readonly string baseUrl;
        private readonly ICredentialHandler credentialHandler;

        private StoredAuthorization authorization;

        private TygronCatalog(Uri uri)
        {
            // Remove query parameters so tokens aren't persisted in the catalog URL.
            var builder = new UriBuilder(uri)
            {
                Query = "",
                Fragment = ""
            };

            baseUrl = builder.Uri.ToString();

            Id = "tygron";
            Title = "Tygron dossier";
            Description = "Tygron project and map layers";

            credentialHandler = new CredentialPropertyHandler();

            credentialHandler.OnAuthorizationHandled.AddListener(HandleCredentials);
            credentialHandler.OnAuthorizationUnchanged.AddListener(HandleCredentials);

            credentialHandler.Uri = new Uri(baseUrl);
        }

        public static Task<TygronCatalog> CreateAsync(Uri uri)
        {
            if (!IsTygronUrl(uri.ToString()))
                return Task.FromResult<TygronCatalog>(null);

            return Task.FromResult(new TygronCatalog(uri));
        }

        private void HandleCredentials(Uri uri, StoredAuthorization auth)
        {
            if (auth is FailedOrUnsupported)
            {
                authorization = null;
                Debug.LogError("Tygron authentication failed.");
                return;
            }

            authorization = auth;

            Debug.Log("Tygron authentication succeeded.");
        }

        public void ApplyCredentials()
        {
            credentialHandler.ApplyCredentials();
        }

        public void Dispose()
        {
            credentialHandler.OnAuthorizationHandled.RemoveListener(HandleCredentials);
            credentialHandler.OnAuthorizationUnchanged.RemoveListener(HandleCredentials);
            credentialHandler.ClearCredentials();
        }

        public static bool IsTygronUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            if (!uri.Host.Equals("engine.tygron.com", StringComparison.OrdinalIgnoreCase))
                return false;

            return uri.AbsolutePath.TrimEnd('/').Equals("/api/session", StringComparison.OrdinalIgnoreCase);
        }

        public async Task<ICatalogItemCollection> BrowseAsync(Pagination pagination = null)
        {
            EnsureAuthenticated();

            var session = await GetSessionAsync();
            var layers = await GetLayersAsync();

            Title = session.Title ?? Title;
            Description = session.Description ?? Description;

            return new TygronLandingPage(layers.ToList(), pagination);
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

        private void EnsureAuthenticated()
        {
            if (authorization == null)
            {
                throw new InvalidOperationException("Tygron authentication is required before browsing.");
            }
        }

        // TODO: Implement using the authenticated Tygron session API.
        private Task<TygronSession> GetSessionAsync()
        {
            throw new NotImplementedException("Tygron session retrieval has not been implemented.");
        }

        // TODO: Implement using the authenticated Tygron session API.
        private Task<IEnumerable<TygronLayer>> GetLayersAsync()
        {
            throw new NotImplementedException("Tygron layer retrieval has not been implemented.");
        }

        private static RecordItem CreateRecord(TygronLayer layer)
        {
            return new RecordItem(layer.Id, layer.Title, layer.Description, new Dictionary<string, object>
                {
                    { "name", layer.Name },
                    { "category", layer.Category },
                    { "catalogType", "Tygron" }
                }
            );
        }

        // Temporary models until the actual Tygron response models are implemented.
        private class TygronSession
        {
            public string Title { get; set; }
            public string Description { get; set; }
        }

        private class TygronLayer
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Title { get; set; }
            public string Description { get; set; }
            public string Category { get; set; }
        }

        // First level: categories become folders.
        private class TygronLandingPage : BaseCatalogItemCollectionPage<List<TygronLayer>>
        {
            private readonly List<IGrouping<string, TygronLayer>> categories;

            protected override int MaxNumberOfItems => categories.Count;

            public TygronLandingPage(List<TygronLayer> source, Pagination pagination = null) : base(source, pagination)
            {
                categories = source
                    .GroupBy(layer =>
                        string.IsNullOrWhiteSpace(layer.Category)
                            ? "Other"
                            : layer.Category)
                    .ToList();
            }

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                var result = categories
                    .Skip(pagination.Offset)
                    .Take(pagination.Limit)
                    .Select(category =>
                        (ICatalogItem)new FolderItem(
                            category.Key,
                            category.Key,
                            $"Tygron {category.Key}",
                            new TygronLayerPage(
                                category.ToList(),
                                pagination
                            )
                        )
                    )
                    .ToList();

                return Task.FromResult<IEnumerable<ICatalogItem>>(result);
            }

            public override Task<ICatalogItem> GetAsync(string id)
            {
                var category = categories.FirstOrDefault(item => item.Key == id);

                if (category == null)
                    return Task.FromResult<ICatalogItem>(null);

                ICatalogItem result = new FolderItem(category.Key, category.Key, $"Tygron {category.Key}", new TygronLayerPage(category.ToList(), pagination));
                return Task.FromResult(result);
            }

            public override Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
            {
                pagination ??= new Pagination();
                var filteredLayers = source
                    .Where(layer =>
                        layer.Category?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true ||
                        layer.Name?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true ||
                        layer.Title?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true)
                    .ToList();

                return Task.FromResult<ICatalogItemCollection>(
                    new TygronLandingPage(filteredLayers, pagination)
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
            {
                throw new NotSupportedException("Expression-based searching is not supported by Tygron.");
            }

            protected override Task<BaseCatalogItemCollectionPage<List<TygronLayer>>> CreatePageAsyncInternal(List<TygronLayer> src, Pagination p)
            {
                return Task.FromResult<BaseCatalogItemCollectionPage<List<TygronLayer>>>(new TygronLandingPage(src, p));
            }
        }

        // Second level: individual Tygron layers become records.
        private class TygronLayerPage : BaseCatalogItemCollectionPage<List<TygronLayer>>
        {
            protected override int MaxNumberOfItems => source.Count;

            public TygronLayerPage(List<TygronLayer> source, Pagination pagination = null) : base(source, pagination)
            {
            }

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                var result = source
                    .Skip(pagination.Offset)
                    .Take(pagination.Limit)
                    .Select(layer =>
                        (ICatalogItem)CreateRecord(layer))
                    .ToList();

                return Task.FromResult<IEnumerable<ICatalogItem>>(result);
            }

            public override Task<ICatalogItem> GetAsync(string id)
            {
                var layer = source.FirstOrDefault(item => item.Id == id);

                return Task.FromResult<ICatalogItem>(
                    layer == null ? null : CreateRecord(layer)
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
            {
                pagination ??= new Pagination();
                var filteredLayers = source
                    .Where(layer =>
                        layer.Name?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true ||
                        layer.Title?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true ||
                        layer.Description?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase) == true)
                    .ToList();

                return Task.FromResult<ICatalogItemCollection>(new TygronLayerPage(filteredLayers, pagination));
            }

            public override Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
            {
                throw new NotSupportedException("Expression-based searching is not supported by Tygron.");
            }

            protected override Task<BaseCatalogItemCollectionPage<List<TygronLayer>>> CreatePageAsyncInternal(List<TygronLayer> src, Pagination p)
            {
                return Task.FromResult<BaseCatalogItemCollectionPage<List<TygronLayer>>>(new TygronLayerPage(src, p));
            }
        }
    }
}
