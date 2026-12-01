
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.SerializableGisExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace Netherlands3D.Catalogs.Catalogs
{
    public class TygronCatalog : ICatalog
    {
        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }

        public IDictionary<string, object> Metadata { get; } =
            new Dictionary<string, object>();

        private readonly string baseUrl;
        private StoredAuthorization authorization;

        private TygronCatalog(Uri uri)
        {
            var builder = new UriBuilder(uri)
            {
                Query = "",
                Fragment = ""
            };

            baseUrl = builder.Uri.ToString();

            Id = "tygron";
            Title = "Tygron dossier";
            Description = "Tygron project";
        }

        public void SetStoredAuthorization(StoredAuthorization storedAuthorization)
        {
            authorization = storedAuthorization;
        }

        public static Task<TygronCatalog> CreateAsync(Uri uri)
        {
            if (!IsTygronUrl(uri.ToString()))
                return Task.FromResult<TygronCatalog>(null);

            return Task.FromResult(new TygronCatalog(uri));
        }
        
        public async Task LoadSessionInfoAsync()
        {
            EnsureAuthorized();

            var endpoint = new Uri(
                $"{baseUrl.TrimEnd('/')}/info/?f=JSON"
            );

            var uri = authorization.SanitizeUrl(endpoint);
            var requestUrl = BuildRequestUrl(uri, authorization);

            var response = await GetAsync(requestUrl);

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

        public static bool IsTygronUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            return uri.Host.Equals(
                       "engine.tygron.com",
                       StringComparison.OrdinalIgnoreCase)
                   && uri.AbsolutePath.TrimEnd('/').Equals(
                       "/api/session",
                       StringComparison.OrdinalIgnoreCase);
        }

        public async Task<ICatalogItemCollection> BrowseAsync(
            Pagination pagination = null)
        {
            EnsureAuthorized();

            pagination ??= new Pagination();

            var endpoint = new Uri(
                $"{baseUrl.TrimEnd('/')}/items/?f=JSON"
            );

            var uri = authorization.SanitizeUrl(endpoint);
            var requestUrl = BuildRequestUrl(uri, authorization);

            var response = await GetAsync(requestUrl);

            // JsonUtility cannot deserialize a root JSON array.
            var json = "{\"items\":" + response + "}";

            var collections =
                JsonUtility.FromJson<TygronCollections>(json);

            return new TygronLandingPage(this, collections, pagination);
        }

        public async Task<ICatalogItemCollection> SearchAsync(
            string query,
            Pagination pagination = null)
        {
            var collection = await BrowseAsync(pagination);
            return await collection.SearchAsync(query, pagination);
        }

        public async Task<ICatalogItemCollection> SearchAsync(
            Expression expression,
            Pagination pagination = null)
        {
            var collection = await BrowseAsync(pagination);
            return await collection.SearchAsync(expression, pagination);
        }

        private void EnsureAuthorized()
        {
            if (authorization == null || authorization is FailedOrUnsupported)
            {
                throw new InvalidOperationException(
                    "Tygron authentication is required.");
            }
        }

        private string BuildRequestUrl(
            Uri uri,
            StoredAuthorization storedAuthorization)
        {
            var builder = new UriBuilder(uri);

            if (storedAuthorization is Token token)
            {
                string query = builder.Query.TrimStart('?');

                if (!string.IsNullOrEmpty(query))
                    query += "&";

                query +=
                    $"{Uri.EscapeDataString(token.QueryKeyName)}=" +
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
            {
                throw new Exception(
                    $"Tygron request failed: {request.error}");
            }

            return request.downloadHandler.text;
        }

        private async Task<TygronItemsResponse> GetItemsAsync(
            string itemType)
        {
            EnsureAuthorized();

            var endpoint = new Uri(
                $"{baseUrl.TrimEnd('/')}/items/{itemType}/?f=JSON"
            );

            var uri = authorization.SanitizeUrl(endpoint);
            var requestUrl = BuildRequestUrl(uri, authorization);

            var response = await GetAsync(requestUrl);

            // Tygron returns a root array, so wrap it for JsonUtility.
            var json = "{\"items\":" + response + "}";

            return JsonUtility.FromJson<TygronItemsResponse>(json);
        }

        private RecordItem ParseItem(string itemType, TygronItem item)
        {
            return new RecordItem(
                item.id.ToString(),
                item.name,
                $"Tygron {itemType}",
                new Dictionary<string, object>
                {
                    ["typeID"] = item.typeID,
                    ["version"] = item.version
                }
            );
        }

        // --------------------------------------------------
        // Tygron response models
        // --------------------------------------------------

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
        
        [Serializable]
        private class TygronCollections
        {
            public string[] items;
        }

        [Serializable]
        private class TygronItemsResponse
        {
            public TygronItem[] items;
        }

        [Serializable]
        private class TygronItem
        {
            public int id;
            public string name;
            public int typeID;
            public int version;
        }

        // --------------------------------------------------
        // Landing page: lists Tygron item types as folders
        // --------------------------------------------------

        private class TygronLandingPage
            : BaseCatalogItemCollectionPage<TygronCollections>
        {
            private readonly TygronCatalog catalog;
            private readonly string[] items;

            protected override int MaxNumberOfItems => items.Length;

            public TygronLandingPage(
                TygronCatalog catalog,
                TygronCollections source,
                Pagination pagination = null
            ) : base(source, pagination)
            {
                this.catalog = catalog;
                items = source?.items ?? Array.Empty<string>();
            }

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                IEnumerable<ICatalogItem> result = items
                    .Skip(pagination.Offset)
                    .Take(pagination.Limit)
                    .Select(type =>
                        (ICatalogItem)new FolderItem(
                            type,
                            type,
                            $"Tygron {type}",
                            new TygronItemPage(catalog, type, pagination)
                        ))
                    .ToList();

                return Task.FromResult(result);
            }

            public override Task<ICatalogItem> GetAsync(string id)
            {
                var type = items.FirstOrDefault(item => item == id);

                if (type == null)
                    return Task.FromResult<ICatalogItem>(null);

                ICatalogItem folder = new FolderItem(
                    type,
                    type,
                    $"Tygron {type}",
                    new TygronItemPage(catalog, type, pagination)
                );

                return Task.FromResult(folder);
            }

            public override Task<ICatalogItemCollection> SearchAsync(
                string query,
                Pagination pagination = null)
            {
                pagination ??= new Pagination();

                var filtered = items
                    .Where(type =>
                        type.IndexOf(
                            query,
                            StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToArray();

                return Task.FromResult<ICatalogItemCollection>(
                    new TygronLandingPage(
                        catalog,
                        new TygronCollections { items = filtered },
                        pagination
                    )
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(
                Expression expression,
                Pagination pagination = null)
            {
                throw new NotSupportedException(
                    "Expression-based searching is not supported by Tygron.");
            }

            protected override Task<BaseCatalogItemCollectionPage<TygronCollections>>
                CreatePageAsyncInternal(TygronCollections src, Pagination p)
            {
                return Task.FromResult<
                    BaseCatalogItemCollectionPage<TygronCollections>>(
                    new TygronLandingPage(catalog, src, p)
                );
            }
        }

        // --------------------------------------------------
        // Item page: lists individual Tygron records
        // --------------------------------------------------

        private class TygronItemPage
            : BaseCatalogItemCollectionPage<TygronItemsResponse>
        {
            private readonly TygronCatalog catalog;
            private readonly string itemType;

            private TygronItemsResponse items;

            protected override int MaxNumberOfItems =>
                items?.items?.Length ?? 0;

            public TygronItemPage(
                TygronCatalog catalog,
                string itemType,
                Pagination pagination = null
            ) : base(new TygronItemsResponse
            {
                items = Array.Empty<TygronItem>()
            }, pagination)
            {
                this.catalog = catalog;
                this.itemType = itemType;
            }

            private TygronItemPage(
                TygronCatalog catalog,
                string itemType,
                TygronItemsResponse items,
                Pagination pagination
            ) : base(items, pagination)
            {
                this.catalog = catalog;
                this.itemType = itemType;
                this.items = items;
            }

            public override async Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                // Fetch once, then paginate locally.
                items ??= await catalog.GetItemsAsync(itemType);

                var result = items.items
                    .Skip(pagination.Offset)
                    .Take(pagination.Limit)
                    .Select(item =>
                        (ICatalogItem)catalog.ParseItem(itemType, item))
                    .ToList();

                return result;
            }

            public override async Task<ICatalogItem> GetAsync(string id)
            {
                items ??= await catalog.GetItemsAsync(itemType);

                var item = items.items.FirstOrDefault(
                    entry => entry.id.ToString() == id
                );

                return item == null
                    ? null
                    : catalog.ParseItem(itemType, item);
            }

            public override async Task<ICatalogItemCollection> SearchAsync(
                string query,
                Pagination pagination = null)
            {
                pagination ??= new Pagination();

                items ??= await catalog.GetItemsAsync(itemType);

                var filtered = items.items
                    .Where(item =>
                        (item.name ?? "").IndexOf(
                            query,
                            StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToArray();

                return new TygronItemPage(
                    catalog,
                    itemType,
                    new TygronItemsResponse { items = filtered },
                    pagination
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(
                Expression expression,
                Pagination pagination = null)
            {
                throw new NotSupportedException(
                    "Expression-based searching is not supported by Tygron.");
            }

            protected override Task<BaseCatalogItemCollectionPage<TygronItemsResponse>>
                CreatePageAsyncInternal(TygronItemsResponse src, Pagination p)
            {
                // Reuse the already fetched response for the next page.
                return Task.FromResult<
                    BaseCatalogItemCollectionPage<TygronItemsResponse>>(
                    new TygronItemPage(
                        catalog,
                        itemType,
                        items ?? src,
                        p
                    )
                );
            }
        }
    }
}
