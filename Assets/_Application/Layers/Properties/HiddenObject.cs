using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.CartesianTiles;
using Netherlands3D.Coordinates;
using Netherlands3D.Functionalities.ObjectInformation;
using Netherlands3D.LayerStyles;
using Netherlands3D.SubObjects;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.LayerTypes.CartesianTiles;
using Netherlands3D.Twin.Layers.Properties;
using UnityEngine;

namespace Netherlands3D.Twin.layers.properties
{
    [RequireComponent(typeof(LayerGameObject))]
    public class HiddenObject : MonoBehaviour, IVisualizationWithPropertyData
    {
        [SerializeField]  private Material selectionMaterial;
        
        public bool debugFeatures = false;
        
        private LayerGameObject visualization;
        private readonly HashSet<string> styledObjectIds = new();
        public event Action<ObjectMapping> PreparingMappingStyling;
        
        
        public void LoadProperties(List<LayerPropertyData> properties)
        {
            visualization = GetComponent<LayerGameObject>();
            visualization.InitProperty<HiddenObjectsPropertyData>(properties);
            
            //BC
            visualization.ConvertOldStylingDataIntoProperty(properties, HiddenObjectsPropertyData.VisibilityIdentifier, visualization.LayerData.GetProperty<HiddenObjectsPropertyData>());
            
            SetupFeatures();
        }

        private void SetupFeatures()
        {
            HiddenObjectsPropertyData hiddenObjectsPropertyData = visualization.LayerData.GetProperty<HiddenObjectsPropertyData>();
            hiddenObjectsPropertyData.SelectionMaterial = selectionMaterial;
            hiddenObjectsPropertyData.OnHiddenObjectDataStylingRuleRemoved.AddListener(OnHiddenObjectRemoved);
            
            visualization.OnStylingFeatureCreated += AddAttributesToLayerFeature;
            visualization.StylingChanged += OnStylingChanged;
            visualization.LayerData.LayerDestroyed.AddListener(OnDestroyLayer);
            visualization.LayerData.OnPrefabIdChanged.AddListener(OnDestroyLayer);
            
            if(debugFeatures)
            {
                SelectionService.MappingTree.OnMappingAdded.AddListener(OnDebugMapping);
            }   
            
            if(visualization is not CartesianTileLayerGameObject cartesianTile) return;
            if (cartesianTile.Layer is not BinaryMeshLayer binaryMeshLayer) return;

            //we have to apply styling when mappings are created, before we cannot load the values like from awake
            binaryMeshLayer.OnMappingCreated.AddListener(OnAddedMapping);         
            binaryMeshLayer.OnMappingRemoved.AddListener(OnRemovedMapping);
            OnStylingChanged();
        }
        
        private void UpdateFeatureColor(StylingFeature feature, Symbolizer symbolizer)
        {
            if (feature.Geometry is not ObjectMappingItem item) return;

            var layerId = visualization.LayerData.Id.ToString();
            var visibility = symbolizer?.GetVisibility();
            var fillColor = symbolizer?.GetFillColor();
            if (!visibility.HasValue && !fillColor.HasValue)
            {
                styledObjectIds.Remove(item.objectID);
                Interaction.RemoveLayerColor(layerId, item.objectID);
                return;
            }

            Color32 color = visibility == false ? Color.clear : fillColor ?? Color.white;
            styledObjectIds.Add(item.objectID);
            if (Interaction.TryGetLayerColor(layerId, item.objectID, out var currentColor) && currentColor.Equals(color))
                return;

            Interaction.AddLayerColor(layerId, item.objectID, color);
        }
        
        private void OnStylingChanged()
        {
            if(visualization is not CartesianTileLayerGameObject cartesianTile) return;
            if (cartesianTile.Layer is not BinaryMeshLayer binaryMeshLayer) return;
            
            foreach (KeyValuePair<Vector2Int, ObjectMapping> kv in binaryMeshLayer.Mappings)
            {
                OnAddedMapping(kv.Value);
            }
        }

        private void OnHiddenObjectRemoved(string id)
        {
            if (visualization is not CartesianTileLayerGameObject cartesianTile) return;
            if (cartesianTile.Layer is not BinaryMeshLayer binaryMeshLayer) return;

            foreach (KeyValuePair<Vector2Int, ObjectMapping> kv in binaryMeshLayer.Mappings)
            {
                if (kv.Value.items.ContainsKey(id))
                {
                    OnAddedMapping(kv.Value);
                }
            }
        }
        
         //a simple debugging method to have x items hidden on startup in the hiddenobjects property panel
        private void OnDebugMapping(IMapping mapping)
        {
            if (debugFeatures)
            {
                HiddenObjectsPropertyData hiddenPropertyData = visualization.LayerData.GetProperty<HiddenObjectsPropertyData>();
                if (mapping is BagMeshMapping map)
                {
                    for(int i = 0; i < 10; i++)
                    {
                        map.CacheItems();
                        ObjectMappingItem item = map.Items[i].ObjectMappingItem;
                        Coordinate coord = map.GetCoordinateForObjectMappingItem(map.ObjectMapping, item);
                        var layerFeature = visualization.CreateFeature(item);
                        hiddenPropertyData.SetVisibilityForSubObject(layerFeature, false, coord);
                    }                    
                }
                debugFeatures = false;
            }
        }
        
        private void OnAddedMapping(ObjectMapping mapping)
        {  
            HiddenObjectsPropertyData stylingPropertyData = visualization.LayerData.GetProperty<HiddenObjectsPropertyData>();
            if (stylingPropertyData == null) return;

            PreparingMappingStyling?.Invoke(mapping);
            
            var hasStyledObjects = false;

            // Only create features for persisted visibility rules; other style sources register their own features.
            foreach (KeyValuePair<string, StylingRule> kv in stylingPropertyData.StylingRules)
            {
                if (kv.Key.Contains(HiddenObjectsPropertyData.VisibilityIdentifier))
                {
                    string objectId = stylingPropertyData.GetStylingRuleName(kv.Key);
                    if (mapping.items.TryGetValue(objectId, out var item))
                    {
                        if (!visualization.StylingFeatures.ContainsKey(item))
                            visualization.StylingFeatures.Add(item, visualization.CreateFeature(item));
                    }
                }
            }

            foreach (var item in mapping.items.Values)
            {
                var feature = visualization.GetStylingFeatureByGeometry(item);
                if (feature == null) continue;

                // Another tile may already have removed this BAG-ID's shared color.
                hasStyledObjects = true;
                var symbolizer = visualization.GetStyling(feature);
                UpdateFeatureColor(feature, symbolizer);
            }

            if (hasStyledObjects)
            {
                Interaction.ApplyColors(mapping, visualization.LayerData.Id.ToString());
            }
        }
        

        private void OnRemovedMapping(ObjectMapping mapping)
        {
            foreach (ObjectMappingItem item in mapping.items.Values)
            {
                visualization.StylingFeatures.Remove(item);
                if (styledObjectIds.Contains(item.objectID) && visualization is CartesianTileLayerGameObject cartesianTile && cartesianTile.Layer is BinaryMeshLayer binaryMeshLayer &&
                    !binaryMeshLayer.Mappings.Values.Any(other => other && other.items.ContainsKey(item.objectID)))
                {
                    Interaction.RemoveLayerColor(visualization.LayerData.Id.ToString(), item.objectID);
                    styledObjectIds.Remove(item.objectID);
                }
            }
        }

        //todo check if this method probably needs a refactor since the between step of a layerfeature is not needed to store hiddenobject data
        public static StylingFeature GetLayerFeatureFromBagId(string bagId)
        {
            CartesianTileLayerGameObject[] cartesianTileLayerGameObjects = FindObjectsByType<CartesianTileLayerGameObject>(FindObjectsSortMode.None);
            foreach(CartesianTileLayerGameObject cartesian in cartesianTileLayerGameObjects)
            {
                if (cartesian.Layer is not BinaryMeshLayer binaryMeshLayer) continue;

                foreach (ObjectMapping mapping in binaryMeshLayer.Mappings.Values)
                {
                    foreach (ObjectMappingItem item in mapping.items.Values)
                    {
                        if (item.objectID == bagId)
                        {
                            var layerFeature = cartesian.CreateFeature(item);
                            return layerFeature;
                        }
                    }
                }
            }            
            return null;
        }
        
        protected StylingFeature AddAttributesToLayerFeature(StylingFeature feature)
        {
            if(feature.Geometry is ObjectMappingItem item)
            {
                feature.Attributes.Add(HiddenObjectsPropertyData.VisibilityAttributeIdentifier, item.objectID); 
            }
            return feature;
        }

        private void OnDestroyLayer()
        {
            HiddenObjectsPropertyData hiddenObjectsPropertyData = visualization.LayerData.GetProperty<HiddenObjectsPropertyData>();
            
            visualization.OnStylingFeatureCreated -= AddAttributesToLayerFeature;
            hiddenObjectsPropertyData.OnHiddenObjectDataStylingRuleRemoved.RemoveListener(OnHiddenObjectRemoved);
            visualization.StylingChanged -= OnStylingChanged;
            visualization.LayerData.LayerDestroyed.RemoveListener(OnDestroyLayer);
            visualization.LayerData.OnPrefabIdChanged.RemoveListener(OnDestroyLayer);
            foreach (var id in styledObjectIds)
                Interaction.RemoveLayerColor(visualization.LayerData.Id.ToString(), id);
            styledObjectIds.Clear();
            
            if(visualization is not CartesianTileLayerGameObject cartesianTile) return;
            if (cartesianTile.Layer is not BinaryMeshLayer binaryMeshLayer) return;
            
            binaryMeshLayer.OnMappingCreated.RemoveListener(OnAddedMapping);
            binaryMeshLayer.OnMappingRemoved.RemoveListener(OnRemovedMapping);
        }
    }
}
