
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.SerializableGisExpressions;
using UnityEngine.Events;

namespace Netherlands3D.Catalogs.Catalogs
{
    public class TygronCatalog : ICatalog, ICredentialHandler
    {
        private readonly string baseUrl;
        private string token;

        public string Id { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }

        public IDictionary<string, object> Metadata { get; }
            = new Dictionary<string, object>();

        public TygronCatalog(string url)
        {
            baseUrl = url;

            Id = url;
            Title = "Tygron dossier";
            Description = "Tygron project and map layers";
        }

        /// <summary>
        /// Sets the credentials used to access the Tygron dossier.
        /// The token should never be serialized into the project.
        /// </summary>
        public void SetCredentials(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new ArgumentException("A Tygron token is required.");

            this.token = token;
        }
        
        public static bool IsTygronUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            if (!uri.Host.Equals("engine.tygron.com", StringComparison.OrdinalIgnoreCase))
                return false;

            return uri.AbsolutePath.Equals("/api/session/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retrieves the Tygron dossier and converts its contents
        /// into NL3D catalog items.
        /// </summary>
        public async Task<ICatalogItemCollection> BrowseAsync(
            Pagination pagination = null)
        {
            EnsureAuthenticated();

            // TODO: Retrieve dossier/session information from Tygron.
            // TODO: Retrieve available map layers from Tygron.

            var session = await GetSessionAsync();
            var layers = await GetLayersAsync();

            Title = session.Title ?? Title;
            Description = session.Description ?? Description;

            var folders = CreateFolders(layers);

            return new TygronCatalogPage(
                folders,
                pagination
            );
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
        
        /// <summary>
        /// Creates a Tygron catalog asynchronously.
        /// </summary>
        public static async Task<TygronCatalog> CreateAsync(Uri uri) //todo tygroncatalog as icredentiallistener
        {
            string url = uri.ToString();
            if (!IsTygronUrl(url))
                throw new ArgumentException("The provided URL is not a valid Tygron URL.", nameof(url));
            var catalog = new TygronCatalog(url);

            // TODO: Retrieve Tygron session information and populate catalog properties.
            await catalog.InitializeAsync();

            return catalog;
        }
        
        private async Task InitializeAsync()
        {
            if (string.IsNullOrEmpty(token))
                return;

            // TODO: Retrieve session information from Tygron.
            // Update Id, Title and Description using the session response.
        }

        private void EnsureAuthenticated()
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "A Tygron token must be provided before browsing this catalog."
                );
            }
        }

        #region Tygron API

        private async Task<TygronSession> GetSessionAsync()
        {
            // TODO:
            // Request Tygron session information using baseUrl and token.
            // Return the parsed session information.

            await Task.CompletedTask;

            throw new NotImplementedException(
                "Tygron session retrieval has not been implemented."
            );
        }

        private async Task<IEnumerable<TygronLayer>> GetLayersAsync()
        {
            // TODO:
            // Retrieve available Tygron layers.
            // Return the parsed layer information.

            await Task.CompletedTask;

            throw new NotImplementedException(
                "Tygron layer retrieval has not been implemented."
            );
        }

        #endregion

        #region Catalog mapping

        private IEnumerable<ICatalogItem> CreateFolders(
            IEnumerable<TygronLayer> layers)
        {
            return layers
                .GroupBy(layer => layer.Category)
                .Select(group =>
                    new FolderItem(
                        group.Key,
                        group.Key,
                        null,
                        new TygronCatalogPage(
                            group.Select(CreateRecord).ToList()
                        )
                    )
                );
        }

        private ICatalogItem CreateRecord(TygronLayer layer)
        {
            var record = new RecordItem(
                layer.Id,
                layer.Title,
                layer.Description,
                new Dictionary<string, object>
                {
                    { "name", layer.Name },
                    { "category", layer.Category },
                    { "catalogType", "Tygron" }
                }
            );

            // TODO:
            // Set the appropriate WMS/WFS endpoint and protocol
            // using the existing NL3D infrastructure.

            return record;
        }

        #endregion

        #region Models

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

        #endregion

        #region Catalog page

        private class TygronCatalogPage
            : BaseCatalogItemCollectionPage<List<ICatalogItem>>
        {
            private readonly List<ICatalogItem> items;

            protected override int MaxNumberOfItems => items.Count;

            public TygronCatalogPage(
                IEnumerable<ICatalogItem> items,
                Pagination pagination = null
            ) : base(items.ToList(), pagination)
            {
                this.items = items.ToList();
            }

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
            {
                return Task.FromResult<IEnumerable<ICatalogItem>>(items);
            }

            public override Task<ICatalogItem> GetAsync(string id)
            {
                return Task.FromResult(
                    items.FirstOrDefault(item => item.Id == id)
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(
                string query,
                Pagination pagination = null)
            {
                pagination ??= new Pagination();

                var filteredItems = items
                    .Where(item =>
                        item.Title?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase
                        ) == true ||
                        item.Description?.Contains(
                            query,
                            StringComparison.OrdinalIgnoreCase
                        ) == true
                    )
                    .ToList();

                return Task.FromResult<ICatalogItemCollection>(
                    new TygronCatalogPage(filteredItems, pagination)
                );
            }

            public override Task<ICatalogItemCollection> SearchAsync(
                Expression expression,
                Pagination pagination = null)
            {
                throw new NotSupportedException(
                    "Expression-based searching is not supported by Tygron."
                );
            }

            protected override Task<
                BaseCatalogItemCollectionPage<List<ICatalogItem>>
            > CreatePageAsyncInternal(
                List<ICatalogItem> source,
                Pagination pagination)
            {
                return Task.FromResult<
                    BaseCatalogItemCollectionPage<List<ICatalogItem>>
                >(
                    new TygronCatalogPage(source, pagination)
                );
            }
        }

        #endregion

        public Uri Uri { get; set; }
        public string UserName { get; set; }
        public string PasswordOrKeyOrTokenOrCode { get; set; }
        public UnityEvent<Uri, StoredAuthorization> OnAuthorizationHandled { get; set; }
        public UnityEvent<Uri, StoredAuthorization> OnAuthorizationUnchanged { get; set; }
        public StoredAuthorization Authorization { get; }
        public void ApplyCredentials()
        {
            throw new NotImplementedException();
        }

        public void ClearCredentials()
        {
            throw new NotImplementedException();
        }
    }
}
