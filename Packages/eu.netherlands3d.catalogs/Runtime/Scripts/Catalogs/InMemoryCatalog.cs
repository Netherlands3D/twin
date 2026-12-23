using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.SerializableGisExpressions;
using UnityEngine;
using ExpressionEvaluator = Netherlands3D.SerializableGisExpressions.ExpressionEvaluator;

namespace Netherlands3D.Catalogs.Catalogs
{
    public class InMemoryCatalog : IWritableCatalog, ISearchable
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public IDictionary<string, object> Metadata { get; }
        public Uri Uri { get; }

        private readonly List<ICatalogItem> allRecords;

        public InMemoryCatalog(
            string id, 
            string title, 
            string description = null, 
            IEnumerable<ICatalogItem> records = null
        ) {
            Id = id;
            Title = title;
            Description = description;
            Metadata = new Dictionary<string, object>();
            allRecords = (records ?? Array.Empty<ICatalogItem>()).ToList();
        }
        
        public Task<ICatalogItemCollection> BrowseAsync(Pagination pagination = null)
        {
            var page = new CatalogItemCollectionPage(allRecords, pagination);

            return Task.FromResult<ICatalogItemCollection>(page);
        }
        
        public async Task<ICatalogItem> GetAsync(string id)
        {
            // Recursively scan for items by their id
            foreach (var item in allRecords)
            {
                if (item is RecordItem recordItem && recordItem.Id == id)
                {
                    return recordItem;
                }

                if (item is ICatalogItem catalogItem && catalogItem.Id == id)
                {
                    return catalogItem;
                }

                if (item is ICatalogItemCollection collection)
                {
                    // Allow for collections to refuse to implement this method as it may be computationally expensive
                    // or because it still needs to be made
                    try
                    {
                        var foundItem = await collection.GetAsync(id);
                        if (foundItem != null) return foundItem;
                    }
                    catch (NotImplementedException _)
                    {
                        Debug.LogWarning(
                            "Collection " + collection + " does not support retrieving items by their id"
                        );
                    }
                }
            }
            
            return null;
        }

        public Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
        {
            // Simple search: match on title or part thereof
            return SearchAsync(Expression.In(query, Expression.Get("Title")), pagination);
        }

        public Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
        {
            var page = new CatalogItemCollectionPage(FilteredItems(allRecords), pagination);
            
            return Task.FromResult<ICatalogItemCollection>(page);

            // use a function yielding results to avoid allocations and linq 
            IEnumerable<ICatalogItem> FilteredItems(IEnumerable<ICatalogItem> items)
            {
                // Prepare the context and catalog item feature once and reuse it to reduce allocations.
                var catalogItemFeature = new CatalogItemFeature();
                var context = new ExpressionContext(catalogItemFeature);

                foreach (var item in items)
                {
                    catalogItemFeature.ReplaceCatalogItem(item);

                    if (ExpressionEvaluator.Evaluate(expression, context)) yield return item;
                }
            }
        }

        public void Add(ICatalogItem record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            allRecords.Add(record);
        }

        public bool Remove(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            
            return allRecords.RemoveAll(r => r.Id == id) > 0;
        }

        public bool Contains(ICatalogItem item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));

            return allRecords.Contains(item);
        }

        public void Clear() => allRecords.Clear();

        public static RecordItem CreateRecord(string id, string title, string description = "", Uri uri = null)
        {
            return new RecordItem(id, title, description, url: uri);
        }

        public static RecordItem CreateRectordWithMetaData(string id, string title, IDictionary<string, object> metaData, string description = "", Uri uri = null)
        {
            return new RecordItem(id, title,  description, metaData, uri);
        }

        public static FolderItem CreateFolder(
            string id, 
            string title, 
            string description, 
            IEnumerable<ICatalogItem> records,
            Pagination pagination = null
        ) {
            return new FolderItem(id, title, description, new CatalogItemCollectionPage(records, pagination));       
        }
        
        public static ICatalogItem CreateDataset(
            string id, 
            string title, 
            string description, 
            IEnumerable<ICatalogItem> records,
            Pagination pagination = null
        ) {
            return new DataSetItem(id, title, description, new CatalogItemCollectionPage(records, pagination));       
        }

        private class CatalogItemFeature : IFeatureForExpression
        {
            private ICatalogItem CatalogItem { get; set; } = null;

            public object Geometry => null;

            public Dictionary<string, string> Attributes => null;

            public void ReplaceCatalogItem(ICatalogItem item)
            {
                CatalogItem = item;
            }

            public string GetAttribute(string attributeKey)
            {
                if (CatalogItem == null) return null;

                switch (attributeKey)
                {
                    case "Id": return CatalogItem.Id;
                    case "Title": return CatalogItem.Title;
                    case "Description": return CatalogItem.Description;

                    // .. otherwise try to grab it from the metadata
                    default:
                        CatalogItem.Metadata.TryGetValue(attributeKey, out var haystackValue);

                        return haystackValue?.ToString();
                }
            }
        }

        private class CatalogItemCollectionPage : BaseCatalogItemCollectionPage<List<ICatalogItem>>
        {
            private readonly List<ICatalogItem> items;
            private readonly Filter filter;
            protected override int MaxNumberOfItems => source.Count;

            public CatalogItemCollectionPage(IEnumerable<ICatalogItem> source, Pagination pagination)
                : base(source.ToList(), pagination)
            {
                this.filter = new Filter();
                items = this.source
                    .Skip(this.pagination.Offset)
                    .Take(this.pagination.Limit)
                    .ToList();
            }

            public override Task<ICatalogItem> GetAsync(string id)
            {
                return Task.FromResult(items.FirstOrDefault(item => item.Id == id));
            }

            public override Task<IEnumerable<ICatalogItem>> GetItemsAsync()
                => Task.FromResult<IEnumerable<ICatalogItem>>(items);
            
            public override Task<ICatalogItemCollection> SearchAsync(string query, Pagination pagination = null)
            {
                // Simple search: match on title or part thereof
                return SearchAsync(Expression.In(query, Expression.Get("Title")), pagination);
            }

            public override Task<ICatalogItemCollection> SearchAsync(Expression expression, Pagination pagination = null)
            {
                var filteredCatalogItems = filter.Perform(source, expression);
                var page = new CatalogItemCollectionPage(filteredCatalogItems, pagination);
            
                return Task.FromResult<ICatalogItemCollection>(page);
            }

            protected override Task<BaseCatalogItemCollectionPage<List<ICatalogItem>>> CreatePageAsyncInternal(List<ICatalogItem> src, Pagination p)
                => Task.FromResult<BaseCatalogItemCollectionPage<List<ICatalogItem>>>(new CatalogItemCollectionPage(src, p));
            
            private class Filter
            {
                // Prepare the context and catalog item feature once and reuse it to reduce allocations.
                private readonly CatalogItemFeature reusableCatalogItemFeature = new();
                private readonly ExpressionContext reusableExpressionContext;

                public Filter()
                {
                    reusableExpressionContext = new ExpressionContext(reusableCatalogItemFeature);
                }

                // use a function yielding results to avoid allocations and linq 
                public IEnumerable<ICatalogItem> Perform(IEnumerable<ICatalogItem> itemsToFilter, Expression expression)
                {
                    foreach (var item in itemsToFilter)
                    {
                        reusableCatalogItemFeature.ReplaceCatalogItem(item);

                        if (ExpressionEvaluator.Evaluate(expression, reusableExpressionContext)) yield return item;
                    }
                }
            }
        }
    }
}