using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.CartesianTiles;
using Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.LayerStyles;
using Netherlands3D.SubObjects;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.LayerTypes.CartesianTiles;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.layers.properties;
using Netherlands3D.Twin.Utility;
using UnityEngine;
using UnityEngine.Events;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding.Layers.LayerTypes.CartesianTiles
{
    public class CartesianTileSubObjectColorLayerGameObject : LayerGameObject, IVisualizationWithPropertyData
    {
        private static CartesianTileSubObjectColorLayerGameObject activeColorLayer;
        private CartesianTileSubObjectColorPropertyData propertyData;
        private readonly Dictionary<LayerGameObject, BuildingStyleBinding> styledLayers = new();
        private readonly Dictionary<Color, StylingPropertyData> stylesByColor = new();
        private Func<StylingFeature, StylingPropertyData> styleSource;
        private LayerService layerService;

        public override BoundingBox Bounds => StandardBoundingBoxes.RDBounds;
        public int PriorityIndex
        {
            get { return transform.GetSiblingIndex(); }
            set { transform.SetSiblingIndex(value); }
        }

        public UnityEvent<float> progressEvent = new();

        public void LoadProperties(List<LayerPropertyData> properties)
        {
            propertyData = properties.OfType<CartesianTileSubObjectColorPropertyData>().FirstOrDefault();
            styleSource = GetStyle;
        }

        protected override void RegisterEventListeners()
        {
            base.RegisterEventListeners();
            if (propertyData != null)
                propertyData.ColorsChanged += OnColorsChanged;

            layerService = App.Layers;
            layerService.VisualizationCreated.AddListener(OnVisualizationCreated);
            layerService.LayerRemoved.AddListener(OnLayerRemoved);
        }

        protected override void UnregisterEventListeners()
        {
            RemoveColorListeners();
            ClearColors();
            base.UnregisterEventListeners();
        }

        protected override void OnVisualizationReady()
        {
            if (propertyData?.Colors != null)
                progressEvent.Invoke(1f);
        }

        public override void OnLayerActiveInHierarchyChanged(bool isActive)
        {
            base.OnLayerActiveInHierarchyChanged(isActive);
            UpdateColors(isActive);
        }

        private void OnColorsChanged()
        {
            stylesByColor.Clear();
            UpdateColors(LayerData.ActiveInHierarchy);
            if (propertyData.Colors != null)
                progressEvent.Invoke(1f);
        }

        private void UpdateColors(bool isActive)
        {
            if (isActive && propertyData?.Colors is { Count: > 0 })
            {
                if (activeColorLayer && activeColorLayer != this)
                    activeColorLayer.ClearColors();

                activeColorLayer = this;
                RemoveDestroyedLayers();
                foreach (var layer in FindObjectsByType<CartesianTileLayerGameObject>(FindObjectsSortMode.None))
                    RegisterStyleSource(layer);
            }
            else
            {
                ClearColors();
            }
        }

        private void ClearColors()
        {
            if (ReferenceEquals(activeColorLayer, this))
                activeColorLayer = null;

            foreach (var binding in styledLayers.Values)
                binding.Dispose();
            styledLayers.Clear();
            stylesByColor.Clear();
        }

        private StylingPropertyData GetStyle(StylingFeature feature)
        {
            if (feature.Geometry is not ObjectMappingItem item || propertyData?.Colors == null ||
                !propertyData.Colors.TryGetValue(item.objectID, out var color) || color == Interaction.NO_OVERRIDE_COLOR)
                return null;

            if (!stylesByColor.TryGetValue(color, out var style))
            {
                style = new StylingPropertyData();
                style.AnyFeature.Symbolizer.SetFillColor(color);
                stylesByColor.Add(color, style);
            }
            return style;
        }

        private void RegisterStyleSource(LayerGameObject layer)
        {
            if (layer is not CartesianTileLayerGameObject || !layer.TryGetComponent<HiddenObject>(out var styling) || !layer.TryGetComponent<BinaryMeshLayer>(out var binaryMeshLayer))
                return;

            if (styledLayers.TryGetValue(layer, out var binding))
                binding.Refresh();
            else
                styledLayers.Add(layer, new BuildingStyleBinding(layer, binaryMeshLayer, styling, this));
        }

        private void OnVisualizationCreated(LayerGameObject layer)
        {
            if (!ReferenceEquals(activeColorLayer, this)) return;

            RemoveDestroyedLayers();
            RegisterStyleSource(layer);
        }

        private void OnLayerRemoved(LayerData layerData, bool isRemovalRoot)
        {
            foreach (var layer in styledLayers.Keys.Where(target => !target || target.LayerData == layerData).ToArray())
            {
                RemoveStyleSource(layer);
            }
        }

        private void RemoveStyleSource(LayerGameObject layer)
        {
            if (!styledLayers.Remove(layer, out var binding)) return;

            binding.Dispose();
        }

        private void RemoveDestroyedLayers()
        {
            foreach (var layer in styledLayers.Keys.Where(target => !target).ToArray())
            {
                RemoveStyleSource(layer);
            }
        }

        private void RemoveColorListeners()
        {
            if (propertyData != null)
                propertyData.ColorsChanged -= OnColorsChanged;
            if (layerService)
            {
                layerService.VisualizationCreated.RemoveListener(OnVisualizationCreated);
                layerService.LayerRemoved.RemoveListener(OnLayerRemoved);
            }
        }

        private void OnDestroy()
        {
            RemoveColorListeners();
            ClearColors();
        }

        private sealed class BuildingStyleBinding : IDisposable
        {
            private readonly LayerGameObject layer;
            private readonly BinaryMeshLayer binaryMeshLayer;
            private readonly HiddenObject styling;
            private readonly CartesianTileSubObjectColorLayerGameObject owner;
            private readonly Func<StylingFeature, StylingPropertyData> styleSource;
            private readonly Dictionary<ObjectMappingItem, StylingFeature> ownedFeatures = new();
            private LayerData layerData;

            public BuildingStyleBinding(LayerGameObject layer, BinaryMeshLayer binaryMeshLayer, HiddenObject styling, CartesianTileSubObjectColorLayerGameObject owner)
            {
                this.layer = layer;
                this.binaryMeshLayer = binaryMeshLayer;
                this.styling = styling;
                this.owner = owner;
                styleSource = owner.styleSource;
                styling.PreparingMappingStyling += RegisterFeatures;
                binaryMeshLayer.OnMappingRemoved.AddListener(OnMappingRemoved);
                if (layer.HasLayerData)
                    RegisterLayerListeners();
                else
                    layer.StylingChanged += OnStylingInitialized;
                layer.RegisterRuntimeStyleSource(styleSource);
            }

            private void OnStylingInitialized()
            {
                RegisterLayerListeners();
                layer.StylingChanged -= OnStylingInitialized;
            }

            private void RegisterLayerListeners()
            {
                layerData = layer.LayerData;
                layerData.OnPrefabIdChanged.AddListener(OnVisualizationRemoved);
                layerData.LayerDestroyed.AddListener(OnVisualizationRemoved);
            }

            private void OnVisualizationRemoved()
            {
                owner.RemoveStyleSource(layer);
            }

            public void Refresh()
            {
                if (!layer || !layer.HasLayerData || layer.LayerData.IsDisposed) return;

                layer.ApplyStyling();
                foreach (var item in ownedFeatures.Keys.Where(item => styleSource(ownedFeatures[item]) == null).ToArray())
                    ReleaseFeature(item);
            }

            private void RegisterFeatures(ObjectMapping mapping)
            {
                if (!layer || !layer.HasLayerData || layer.LayerData.IsDisposed) return;

                foreach (var item in mapping.items.Values)
                {
                    if (layer.StylingFeatures.ContainsKey(item)) continue;
                    if (owner.propertyData?.Colors == null || !owner.propertyData.Colors.TryGetValue(item.objectID, out var color) || color == Interaction.NO_OVERRIDE_COLOR) continue;

                    var feature = layer.CreateFeature(item);
                    layer.StylingFeatures.Add(item, feature);
                    ownedFeatures.Add(item, feature);
                }
            }

            private void OnMappingRemoved(ObjectMapping mapping)
            {
                foreach (var item in mapping.items.Values)
                {
                    if (!ownedFeatures.Remove(item, out var feature)) continue;
                    if (layer && ReferenceEquals(layer.GetStylingFeatureByGeometry(item), feature))
                        layer.StylingFeatures.Remove(item);
                }
            }

            private void ReleaseFeature(ObjectMappingItem item)
            {
                var feature = ownedFeatures[item];
                ownedFeatures.Remove(item);
                if (!ReferenceEquals(layer.GetStylingFeatureByGeometry(item), feature)) return;

                // A saved style may now need this feature, so leave that registration intact.
                var symbolizer = layer.GetStyling(feature);
                if (symbolizer?.GetVisibility().HasValue == true || symbolizer?.GetFillColor().HasValue == true) return;

                layer.StylingFeatures.Remove(item);
            }

            public void Dispose()
            {
                if (binaryMeshLayer)
                {
                    binaryMeshLayer.OnMappingRemoved.RemoveListener(OnMappingRemoved);
                }
                styling.PreparingMappingStyling -= RegisterFeatures;
                if (layerData != null)
                {
                    layerData.OnPrefabIdChanged.RemoveListener(OnVisualizationRemoved);
                    layerData.LayerDestroyed.RemoveListener(OnVisualizationRemoved);
                }
                layer.StylingChanged -= OnStylingInitialized;
                if (layer && layer.HasLayerData && !layer.LayerData.IsDisposed)
                {
                    layer.UnregisterRuntimeStyleSource(styleSource);
                    foreach (var item in ownedFeatures.Keys.ToArray())
                        ReleaseFeature(item);
                }
                ownedFeatures.Clear();
            }
        }
    }
}
