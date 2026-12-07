using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.CityJson.Visualisation;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.LayerStyles;
using Netherlands3D.Tiles3D;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.LayerTypes.HierarchicalObject;
using UnityEngine;

namespace Netherlands3D.Dashboarding
{
    internal enum DashboardMapLayer
    {
        Base,
        Segment,
        Dwellings,
        Phase
    }

    // Temporarily overrides displayed colors while leaving saved layer styles unchanged.
    internal sealed class DashboardMapStyling : IDisposable
    {
        private static readonly int HighlightColorProperty = Shader.PropertyToID("_HighlightColor");
        private readonly DashboardObjectBinding binding;
        private IReadOnlyDictionary<string, Color> colors;
        private DashboardMapLayer selectedLayer;
        private string selectedBlock;
        private readonly HashSet<CityJSONLayerGameObject> cityLayers = new();
        private readonly Dictionary<HierarchicalObjectLayerGameObject, Action> meshLayers = new();
        private readonly Dictionary<(MeshRenderer Renderer, int MaterialIndex), (HierarchicalObjectLayerGameObject Layer, MeshColorOverride Override)> meshOverrides = new();
        private bool colorsPending;

        public DashboardMapStyling(DashboardObjectBinding binding)
        {
            this.binding = binding;
        }

        public void Update(DashboardMapLayer layer, IReadOnlyDictionary<string, Color> palette)
        {
            selectedLayer = layer;
            colors = palette;
            if (palette == null)
                RestoreColors();
            else
                colorsPending = true;
        }

        internal void SelectBlock(string block)
        {
            selectedBlock = block;
            colorsPending = true;
        }

        public void ApplyPendingColors()
        {
            if (!colorsPending)
                return;

            colorsPending = false;
            RefreshCityColors();
            RefreshMeshColors();
        }

        public void Dispose()
        {
            RestoreColors();
            colors = null;
        }

        private void RestoreColors()
        {
            foreach (var layer in meshLayers.Keys.ToArray())
                UnsubscribeMeshLayer(layer);
            foreach (var entry in meshOverrides.Values)
                entry.Override.Restore();
            meshOverrides.Clear();
            colorsPending = false;
            foreach (var visualization in cityLayers.ToArray())
                Restore(visualization);
        }

        private void RefreshMeshColors()
        {
            var targets = colors != null && binding.HasData
                ? binding.ObjVisualizations.Concat(binding.GlbVisualizations).Where(layer => DashboardObjectBinding.IsDashboardLayerName(layer.Name)).ToArray()
                : Array.Empty<HierarchicalObjectLayerGameObject>();
            foreach (var layer in meshLayers.Keys.Except(targets).ToArray())
                UnsubscribeMeshLayer(layer);

            var activeSlots = new HashSet<(MeshRenderer Renderer, int MaterialIndex)>();
            var glbLayers = binding.GlbVisualizations.ToHashSet();
            foreach (var layer in targets)
            {
                if (!meshLayers.ContainsKey(layer))
                {
                    Action listener = () => OnMeshStylingChanged(layer);
                    meshLayers.Add(layer, listener);
                    layer.StylingChanged += listener;
                }

                var isGlb = glbLayers.Contains(layer);
                foreach (var renderer in layer.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer == null || renderer.GetComponentInParent<HierarchicalObjectLayerGameObject>(true) != layer)
                        continue;

                    var materials = renderer.sharedMaterials;
                    for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                    {
                        var material = materials[materialIndex];
                        if (material == null || !material.HasProperty(NL3DShaders.BaseColorShaderProperty))
                            continue;

                        DashboardObjectData.BlockData block;
                        if (isGlb)
                            binding.GlbObjects.TryGetValue(renderer, out block);
                        else
                            binding.ObjObjects.TryGetValue(material, out block);

                        var slot = (renderer, materialIndex);
                        if (!meshOverrides.TryGetValue(slot, out var entry))
                        {
                            entry = (layer, new MeshColorOverride(renderer, materialIndex));
                            meshOverrides.Add(slot, entry);
                        }
                        activeSlots.Add(slot);
                        var color = colors[GetColorKey(block, selectedLayer)];
                        if (block != null && string.Equals(block.Block, selectedBlock, StringComparison.OrdinalIgnoreCase) && material.HasProperty(HighlightColorProperty))
                            color = material.GetColor(HighlightColorProperty);
                        entry.Override.Apply(color);
                    }
                }
            }

            foreach (var slot in meshOverrides.Keys.Except(activeSlots).ToArray())
            {
                meshOverrides[slot].Override.Restore();
                meshOverrides.Remove(slot);
            }
        }

        private void OnMeshStylingChanged(HierarchicalObjectLayerGameObject layer)
        {
            if (layer == null || !layer.HasLayerData || layer.LayerData.IsDisposed)
                return;

            // NL3D has applied the user style before raising StylingChanged.
            foreach (var (slot, entry) in meshOverrides)
            {
                if (entry.Layer != layer || slot.Renderer == null)
                    continue;

                var feature = layer.GetStylingFeatureByGeometry(slot.Renderer) ?? StylingFeature.Create(layer, slot.Renderer);
                entry.Override.SetOriginalColor(layer.GetStyling(feature).GetFillColor());
            }
            colorsPending = true;
        }

        private void UnsubscribeMeshLayer(HierarchicalObjectLayerGameObject layer)
        {
            if (layer != null)
                layer.StylingChanged -= meshLayers[layer];
            meshLayers.Remove(layer);
        }

        internal sealed class MeshColorOverride
        {
            private readonly MeshRenderer renderer;
            private readonly int materialIndex;
            private readonly MaterialPropertyBlock original = new();
            private readonly MaterialPropertyBlock working = new();

            public MeshColorOverride(MeshRenderer renderer, int materialIndex)
            {
                this.renderer = renderer;
                this.materialIndex = materialIndex;
                renderer.GetPropertyBlock(original, materialIndex);
            }

            public void Apply(Color color)
            {
                renderer.GetPropertyBlock(working, materialIndex);
                if (working.isEmpty)
                    renderer.GetPropertyBlock(working);
                working.SetColor(NL3DShaders.BaseColorShaderProperty, color);
                renderer.SetPropertyBlock(working, materialIndex);
            }

            public void SetOriginalColor(Color? color)
            {
                if (!color.HasValue || renderer == null)
                    return;

                if (original.isEmpty)
                    renderer.GetPropertyBlock(original);
                original.SetColor(NL3DShaders.BaseColorShaderProperty, color.Value);
            }

            public void Restore()
            {
                if (renderer == null || materialIndex >= renderer.sharedMaterials.Length)
                    return;

                renderer.SetPropertyBlock(original.isEmpty ? null : original, materialIndex);
            }
        }

        private void RefreshCityColors()
        {
            var targets = colors != null && binding.HasData ? binding.Visualizations
                .Where(visualization => DashboardObjectBinding.IsDashboardLayerName(visualization.Name)).ToArray()
                : Array.Empty<CityJSONLayerGameObject>();
            foreach (var visualization in cityLayers.Except(targets).ToArray())
                Restore(visualization);

            foreach (var visualization in targets)
            {
                if (cityLayers.Add(visualization))
                {
                    visualization.StylingChanged += OnCityStylingChanged;
                    visualization.OnFeatureAdded.AddListener(OnFeatureAdded);
                }

                foreach (var feature in visualization.StylingFeatures.Values)
                {
                    if (feature.Geometry is not CityObjectVisualizer visualizer || visualizer == null || !visualizer.HasData || !binding.IsDashboardObject(visualizer.CityObject))
                        continue;

                    binding.Objects.TryGetValue(visualizer.CityObject, out var block);
                    var color = colors[GetColorKey(block, selectedLayer)];
                    visualizer.SetFillColor(color);
                    visualizer.SetLineColor(color);
                }
            }
        }

        private void OnFeatureAdded(CityObjectVisualizer visualizer) => colorsPending = true;

        private void OnCityStylingChanged() => colorsPending = true;

        private void Restore(CityJSONLayerGameObject visualization)
        {
            cityLayers.Remove(visualization);
            if (visualization == null)
                return;

            visualization.StylingChanged -= OnCityStylingChanged;
            visualization.OnFeatureAdded.RemoveListener(OnFeatureAdded);
            if (visualization.HasLayerData && !visualization.LayerData.IsDisposed)
                visualization.ApplyStyling();
        }

        internal static string GetColorKey(DashboardObjectData.BlockData block, DashboardMapLayer layer)
        {
            if (block == null || layer == DashboardMapLayer.Base)
                return "base";
            if (layer == DashboardMapLayer.Phase)
                return block.LatestPhase != null ? DashboardColors.PhaseKey(block.LatestPhase) : "base";

            var housing = block.HousingSummary;
            if (!housing.Total.CompleteValue.HasValue)
                return "base";
            if (layer == DashboardMapLayer.Dwellings)
                return housing.Total.Value < 300 ? "low" : housing.Total.Value < 600 ? "medium" : "high";
            if (housing.Total.Value == 0)
                return "base";

            var dominant = Enumerable.Range(0, housing.Segments.Length).OrderByDescending(index => housing.Values[index].Value).First();
            return DashboardColors.SegmentKey(housing.Segments[dominant]);
        }
    }
}
