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
        Phase,
        Category,
        GrossFloorArea
    }

    // Temporarily overrides displayed colors while leaving saved layer styles unchanged.
    internal sealed class DashboardMapStyling : IDisposable
    {
        private static readonly int HighlightColorProperty = Shader.PropertyToID("_HighlightColor");
        private readonly DashboardObjectBinding binding;
        private IReadOnlyDictionary<string, Color> colors;
        private DashboardMapLayer selectedLayer;
        private string selectedBlock;
        private readonly Dictionary<string, string> colorKeys = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<CityJSONLayerGameObject> cityLayers = new();
        private readonly Dictionary<HierarchicalObjectLayerGameObject, Action> meshLayers = new();
        private readonly Dictionary<(MeshRenderer Renderer, int MaterialIndex), (HierarchicalObjectLayerGameObject Layer, MeshColorOverride Override)> meshOverrides = new();
        private bool colorsPending;

        internal IEnumerable<string> VisiblePhases => DashboardData.Phases.Where(phase => colorKeys.Values.Contains(DashboardColors.PhaseKey(phase)));

        public DashboardMapStyling(DashboardObjectBinding binding)
        {
            this.binding = binding;
        }

        public void Update(DashboardMapLayer layer, IReadOnlyDictionary<string, Color> palette)
        {
            Update(layer, palette, null);
        }

        public void Update(DashboardMapLayer layer, IReadOnlyDictionary<string, Color> palette, string phase)
        {
            Update(layer, palette, phase, false);
        }

        public void Update(DashboardMapLayer layer, IReadOnlyDictionary<string, Color> palette, string phase, bool nonHousing)
        {
            selectedLayer = layer;
            colors = palette;
            RefreshColorKeys(phase, nonHousing);
            if (palette == null)
                RestoreColors();
            else
                colorsPending = true;
        }

        private void RefreshColorKeys(string phase, bool nonHousing)
        {
            colorKeys.Clear();
            if (colors == null || !binding.HasData || selectedLayer == DashboardMapLayer.Base)
                return;

            var housing = !nonHousing && phase != null && selectedLayer != DashboardMapLayer.Phase
                ? DashboardSummary.CalculateHousingBlocks(binding.Data, phase)
                    .ToDictionary(summary => summary.Block, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, DashboardSummary.HousingBlockSummary>(StringComparer.OrdinalIgnoreCase);
            var nonHousingBlocks = nonHousing && selectedLayer != DashboardMapLayer.Phase
                ? DashboardSummary.CalculateNonHousingBlocks(binding.Data, phase).ToDictionary(summary => summary.Block, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, DashboardSummary.NonHousingBlockSummary>(StringComparer.OrdinalIgnoreCase);

            foreach (var block in binding.Objects.Values.Concat(binding.ObjObjects.Values).Concat(binding.GlbObjects.Values).Distinct())
            {
                if (selectedLayer == DashboardMapLayer.Phase)
                {
                    var phases = nonHousing ? block.NonHousing.Select(row => row.Phase) : block.Housing.Select(row => row.Phase);
                    var available = phases.ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var source = phase == null ? DashboardData.Phases.LastOrDefault(available.Contains) : available.Contains(phase) ? phase : null;
                    colorKeys[block.Block] = source == null ? "base" : DashboardColors.PhaseKey(source);
                    continue;
                }

                if (nonHousing)
                {
                    nonHousingBlocks.TryGetValue(block.Block, out var summary);
                    colorKeys[block.Block] = GetNonHousingColorKey(summary, selectedLayer);
                }
                else
                {
                    housing.TryGetValue(block.Block, out var summary);
                    colorKeys[block.Block] = GetColorKey(phase == null ? block.HousingSummary : summary, selectedLayer);
                }
            }
        }

        private string GetCurrentColorKey(DashboardObjectData.BlockData block) =>
            block != null && colorKeys.TryGetValue(block.Block, out var key) ? key : "base";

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
                        var color = colors[GetCurrentColorKey(block)];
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
                    var color = colors[GetCurrentColorKey(block)];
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

        private static string GetNonHousingColorKey(DashboardSummary.NonHousingBlockSummary summary, DashboardMapLayer layer)
        {
            if (!summary.Total.CompleteValue.HasValue)
                return "base";
            if (layer == DashboardMapLayer.GrossFloorArea)
                return summary.Total.Value < 5000 ? "bvo-low" : summary.Total.Value < 15000 ? "bvo-medium" : "bvo-high";
            if (summary.Total.Value == 0)
                return "base";

            var dominant = Enumerable.Range(0, summary.Categories.Length).OrderByDescending(index => summary.Values[index].Value).First();
            return DashboardColors.CategoryKey(summary.Categories[dominant]);
        }

        private static string GetColorKey(DashboardSummary.HousingBlockSummary housing, DashboardMapLayer layer)
        {
            if (layer == DashboardMapLayer.Base)
                return "base";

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
