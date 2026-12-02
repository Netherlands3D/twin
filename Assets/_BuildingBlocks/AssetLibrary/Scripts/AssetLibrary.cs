using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Netherlands3D.AssetLibrary.Entries;
using Netherlands3D.Catalogs;
using Netherlands3D.Catalogs.CatalogItems;
using Netherlands3D.Catalogs.Catalogs;
using Netherlands3D.Catalogs.Catalogs.Strategies;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.Events;
using Netherlands3D.Functionalities.AssetBundles;
using Netherlands3D.Functionalities.LayerPresets;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using Netherlands3D.Twin.Projects.ExtensionMethods;
using UnityEngine;

namespace Netherlands3D.AssetLibrary
{
    /// <summary>
    /// This scriptable object is the basis for our application catalog and is, intentionally, a wrapper
    /// around an instance of InMemoryCatalog so that we can populate the InMemoryCatalog from within Unity instead of
    /// purely through code.
    ///
    /// Other services and instances can use the Import method in this ScriptableObject to enrich the application
    /// catalog in runtime.
    ///
    /// This catalog will feature all items that can be exposed in the Asset Library UI, and you can use the AssetLoader
    /// service to spawn them.
    /// </summary>
    [CreateAssetMenu(menuName = "Netherlands3D/ApplicationCatalog")]
    public class AssetLibrary : ScriptableObject
    {
        public const string PREFAB_IDENTIFIER = "prefab-library";

        [SerializeField] private List<AssetLibraryEntry> items = new();
        [SerializeField] private List<LayerGameObject> hiddenItems = new();
        [SerializeField] private List<string> extraCatalogs = new();
        [SerializeField] private LayerGameObject fallbackPrefab;

        // Cached list of scriptable object events that have been registered
        private readonly Dictionary<int, ScriptableObject> scriptableObjectEvents = new();
        private readonly Dictionary<string, LayerGameObject> prefabs = new();

        [field: NonSerialized] public InMemoryCatalog Catalog { get; private set; }

        public void InitializePrefabs()
        {
            foreach (var entry in hiddenItems)
            {
                prefabs[entry.PrefabIdentifier] = entry;
            }
            foreach (var entry in items)
            {
                foreach (var prefab in entry.CollectPrefabs())
                {
                    prefabs[prefab.PrefabIdentifier] = prefab;
                }
            }
        }
        
        public async Task InitializeCatalogs()
        {
            Catalog = new InMemoryCatalog(
                "application",
                "Application",
                "Built from ApplicationCatalog asset"
            );
            
            

            // Register all top-level entries, the entries themselves will ensure their children are registered
            foreach (var entry in items)
            {
                RegisterEntry(entry);
            }


            foreach (var uri in ProjectData.Current.storedCatalogs)
            {
                try
                {
                    if (TygronCatalog.IsTygronUrl(uri.ToString()))
                    {
                        var catalog = await TygronCatalog.CreateAsync(uri,null);
                        if (catalog != null)
                            Import(catalog);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to load catalog {uri}: {e}");
                }
            }


            // // Register extra catalogs as OGC API catalogs
            // // TODO: when we introduce extra types of remote Catalogs - make a service that detects the type of catalog
            // // and use the correct object construction
            // //temporary solution to make tyrgron catalog work
            // foreach (var extraCatalog in extraCatalogs)
            // {
            //     // if (TygronCatalog.IsTygronUrl(extraCatalog))
            //     // {
            //     //     Import(await TygronCatalog.CreateAsync(extraCatalog));
            //     // }
            //     // else
            //     {
            //         Import(await OgcApiCatalog.CreateAsync(extraCatalog));
            //     }
            // }
        }

        public LayerGameObject GetPrefabById(string identifier)
        {
            if (!prefabs.TryGetValue(identifier, out var prefab))
            {
                Debug.LogError($"Prefab with identifier '{identifier}' could not be found, defaulting to fallback prefab");
                return fallbackPrefab;
            }
            
            return prefab;
        }

        private void RegisterEntry(AssetLibraryEntry entry)
        {
            foreach (var @event in entry.CollectEvents())
            {
                scriptableObjectEvents[@event.GetInstanceID()] = @event;
            }

            // Convert the entry and its children to catalog items
            var catalogItem = entry.ToCatalogItem();
            if (catalogItem == null)
            {
                Debug.LogError($"Couldn't find any catalog item for {entry.name} ({entry.Id})");
                return;
            }

            Import(catalogItem);
        }

        public void Import(ICatalogItem catalogItem)
        {
            if (catalogItem == null) return;

            Catalog.Add(catalogItem);
            
            if (!ProjectData.Current.storedCatalogs.Contains(catalogItem.Uri))
                ProjectData.Current.storedCatalogs.Add(catalogItem.Uri);
        }

        public async void Load(string id)
        {
            var item = await Catalog.GetAsync(id);
            if (item is RecordItem recordItem) Load(recordItem);
            if (item is DataService processItem) Trigger(processItem);
        }

        public void Load(RecordItem recordItem)
        {
            if (recordItem.Url.IsRemoteAsset())
                 App.Layers.AddFromUrl(recordItem.Url, recordItem.StoredAuthorization); //todo: Exceptions should still be handled
            else if (recordItem.Url.IsStreamingAssets())
                App.Layers.Add(new AssetBundleLayerPreset.Args(recordItem.Url, recordItem.Title));
            else
                App.Layers.Add(LayerBuilder.Create().NamedAs(recordItem.Title).OfType(recordItem.Url.AbsolutePath.Trim('/')));
        }

        public void Trigger(DataService dataService)
        {
            var endpoint = dataService.Endpoint;
            if (endpoint?.Scheme != "event")
            {
                Debug.LogWarning("Data services other than events are not supported yet");
                return;
            }

            var eventIdAsString = endpoint.AbsolutePath.Trim('/');
            if (!int.TryParse(eventIdAsString, out var eventId))
            {
                Debug.LogError("Event identifier was not an integer, found: " + eventIdAsString);
                return;
            }

            if (!scriptableObjectEvents.TryGetValue(eventId, out var soEvent))
            {
                Debug.LogError($"Event with identifier '{eventId}' could not be found");
                return;
            }

            if (soEvent is not TriggerEvent invoker)
            {
                Debug.LogError($"Event was not of type TriggerEvent, other types are not supported at the moment");
                return;
            }

            invoker.InvokeStarted();
        }
    }
}