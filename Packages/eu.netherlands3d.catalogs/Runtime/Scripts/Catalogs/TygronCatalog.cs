
using System;
using System.Collections.Generic;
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
            if (authorization == null || authorization is FailedOrUnsupported)
                throw new InvalidOperationException(
                    "Tygron authentication is required.");
            
          
            var uri = authorization.SanitizeUrl(new Uri(baseUrl));
            string requestUrl = BuildRequestUrl(uri, authorization);
            string response = await GetAsync(requestUrl);
            Debug.Log("Tygron response: " + response);

            // Catalog items will be added after the request works.
            return null;
        }
        
        private string BuildRequestUrl(Uri uri, StoredAuthorization storedAuthorization)
        {
            var builder = new UriBuilder(uri);
            if (storedAuthorization is Token token)
            {
                string query = builder.Query.TrimStart('?');
                if (!string.IsNullOrEmpty(query))
                    query += "&";

                query += $"{Uri.EscapeDataString(token.QueryKeyName)}=" + $"{Uri.EscapeDataString(token.QueryKeyValue)}";
                builder.Query = query;
            }
            return builder.Uri.ToString();
        }

        public Task<ICatalogItemCollection> SearchAsync(
            string query, Pagination pagination = null)
        {
            throw new NotImplementedException();
        }

        public Task<ICatalogItemCollection> SearchAsync(
            Expression expression, Pagination pagination = null)
        {
            throw new NotImplementedException();
        }

        private async Task<string> GetAsync(string url)
        {
            using var request = UnityWebRequest.Get(url);

            // TODO: Apply authorization to the request.

            var operation = request.SendWebRequest();

            while (!operation.isDone)
                await Task.Yield();

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception(
                    $"Tygron request failed: {request.error}\nURL: {url}");
            }

            return request.downloadHandler.text;
        }
    }
}
