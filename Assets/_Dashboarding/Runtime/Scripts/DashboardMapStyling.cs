using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.CityJson.Visualisation;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.LayerStyles;
using Netherlands3D.ProjectTime;
using Netherlands3D.SerializableGisExpressions;
using Netherlands3D.Tiles3D;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.LayerTypes.HierarchicalObject;
using Netherlands3D.Twin.Layers.Properties;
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
        private const string ColorKeyAttribute = "nl3d_dashboard_color";
        private readonly DashboardObjectBinding binding;
        private readonly TimeService timeService;
        private StylingPropertyData dashboardStyle;
        private DashboardMapLayer selectedLayer;
        private string selectedBlock;
        private readonly Dictionary<string, string> colorKeys = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<CityJSONLayerGameObject> cityLayers = new();
        private readonly Dictionary<HierarchicalObjectLayerGameObject, LayerStyleSubscription> layerSubscriptions = new();
        private readonly Dictionary<(MeshRenderer Renderer, int MaterialIndex), (HierarchicalObjectLayerGameObject Layer, MeshColorOverride Override)> meshOverrides = new();
        private bool colorsPending;

        internal IEnumerable<string> VisiblePhases => DashboardData.Phases.Where(phase => colorKeys.Values.Contains(DashboardColors.PhaseKey(phase)));

        public DashboardMapStyling(DashboardObjectBinding binding, TimeService timeService)
        {
            this.binding = binding;
            this.timeService = timeService;
            timeService.timeOfDayChanged.AddListener(OnTimeChanged);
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
            if (palette == null)
            {
                colorKeys.Clear();
                dashboardStyle = null;
                RestoreColors();
            }
            else
            {
                RefreshColorKeys(phase, nonHousing);
                dashboardStyle = new StylingPropertyData();
                dashboardStyle.StylingRules.Clear();
                foreach (var (key, color) in palette)
                {
                    var rule = new StylingRule(key, Expression.EqualTo(Expression.Get(ColorKeyAttribute), key));
                    rule.Symbolizer.SetFillColor(color);
                    rule.Symbolizer.SetStrokeColor(color);
                    dashboardStyle.StylingRules.Add(key, rule);
                }
                colorsPending = true;
            }
        }

        private void RefreshColorKeys(string phase, bool nonHousing)
        {
            colorKeys.Clear();
            if (!binding.HasData || selectedLayer == DashboardMapLayer.Base)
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
                    var source = phase == null ? DashboardSummary.GetLatestPlanningPhase(available) : available.Contains(phase) ? phase : null;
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
            RefreshLayerSubscriptions();
            RefreshCityColors();
            RefreshMeshColors();
        }

        public void Dispose()
        {
            timeService.timeOfDayChanged.RemoveListener(OnTimeChanged);
            RestoreColors();
            colorKeys.Clear();
            dashboardStyle = null;
        }

        private void RestoreColors()
        {
            foreach (var subscription in layerSubscriptions.Values)
                subscription.Dispose();
            layerSubscriptions.Clear();
            foreach (var (slot, entry) in meshOverrides)
                RestoreMeshColor(slot.Renderer, entry.Layer, entry.Override);
            meshOverrides.Clear();
            colorsPending = false;
            foreach (var visualization in cityLayers.ToArray())
                Restore(visualization);
        }

        private void RefreshLayerSubscriptions()
        {
            var targets = dashboardStyle != null && binding.HasData
                ? binding.Visualizations.Cast<HierarchicalObjectLayerGameObject>().Concat(binding.ObjVisualizations).Concat(binding.GlbVisualizations)
                    .Where(layer => DashboardObjectBinding.IsDashboardLayerName(layer.Name)).ToHashSet()
                : new HashSet<HierarchicalObjectLayerGameObject>();
            foreach (var layer in layerSubscriptions.Keys.Except(targets).ToArray())
            {
                layerSubscriptions[layer].Dispose();
                layerSubscriptions.Remove(layer);
            }
            foreach (var layer in targets)
            {
                if (!layerSubscriptions.ContainsKey(layer))
                    layerSubscriptions.Add(layer, new LayerStyleSubscription(layer.LayerData, OnStylingChanged));
            }
        }

        private void RefreshMeshColors()
        {
            var targets = dashboardStyle != null && binding.HasData
                ? binding.ObjVisualizations.Concat(binding.GlbVisualizations).Where(layer => DashboardObjectBinding.IsDashboardLayerName(layer.Name)).ToArray()
                : Array.Empty<HierarchicalObjectLayerGameObject>();
            var activeSlots = new HashSet<(MeshRenderer Renderer, int MaterialIndex)>();
            var glbLayers = binding.GlbVisualizations.ToHashSet();
            foreach (var layer in targets)
            {
                var styles = layer.LayerData.GetProperties<StylingPropertyData>().Append(dashboardStyle).ToArray();
                var isGlb = glbLayers.Contains(layer);
                foreach (var renderer in layer.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (renderer == null || renderer.GetComponentInParent<HierarchicalObjectLayerGameObject>(true) != layer)
                        continue;

                    var materials = renderer.sharedMaterials;
                    var feature = layer.GetStylingFeatureByGeometry(renderer) ?? StylingFeature.Create(layer, renderer);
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
                            var hasStyledColor = layer.GetStyling(feature)?.GetFillColor() != null;
                            entry = (layer, new MeshColorOverride(renderer, materialIndex, hasStyledColor));
                            meshOverrides.Add(slot, entry);
                        }
                        activeSlots.Add(slot);
                        var color = ResolveStyling(feature, block, styles).GetFillColor();
                        if (block != null && string.Equals(block.Block, selectedBlock, StringComparison.OrdinalIgnoreCase) && material.HasProperty(HighlightColorProperty))
                            color = material.GetColor(HighlightColorProperty);
                        if (color.HasValue)
                            entry.Override.Apply(color.Value);
                    }
                }
            }

            foreach (var slot in meshOverrides.Keys.Except(activeSlots).ToArray())
            {
                var entry = meshOverrides[slot];
                RestoreMeshColor(slot.Renderer, entry.Layer, entry.Override);
                meshOverrides.Remove(slot);
            }
        }

        private Symbolizer ResolveStyling(StylingFeature source, DashboardObjectData.BlockData block, IEnumerable<StylingPropertyData> styles)
        {
            var feature = StylingFeature.Create(source.Geometry);
            foreach (var attribute in source.Attributes)
                feature.Attributes.Add(attribute.Key, attribute.Value);
            feature.Attributes[ColorKeyAttribute] = GetCurrentColorKey(block);
            return StyleResolver.Instance.GetStyling(feature, styles);
        }

        private static void RestoreMeshColor(MeshRenderer renderer, HierarchicalObjectLayerGameObject layer, MeshColorOverride colorOverride)
        {
            Color? color = null;
            if (renderer != null && layer != null && layer.HasLayerData && !layer.LayerData.IsDisposed)
            {
                var feature = layer.GetStylingFeatureByGeometry(renderer) ?? StylingFeature.Create(layer, renderer);
                color = layer.GetStyling(feature)?.GetFillColor();
            }
            colorOverride.Restore(color);
        }

        internal sealed class MeshColorOverride
        {
            private readonly MeshRenderer renderer;
            private readonly int materialIndex;
            private readonly bool hadStyledColor;
            private readonly MaterialPropertyBlock original = new();
            private readonly MaterialPropertyBlock working = new();

            public MeshColorOverride(MeshRenderer renderer, int materialIndex, bool hadStyledColor)
            {
                this.renderer = renderer;
                this.materialIndex = materialIndex;
                this.hadStyledColor = hadStyledColor;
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

            public void Restore(Color? color)
            {
                if (renderer == null || materialIndex >= renderer.sharedMaterials.Length)
                    return;

                renderer.SetPropertyBlock(original.isEmpty ? null : original, materialIndex);
                if (!color.HasValue && !hadStyledColor)
                    return;

                // Removing a user color must also remove the color captured before dashboarding started.
                if (!color.HasValue)
                {
                    renderer.GetPropertyBlock(working);
                    var material = renderer.sharedMaterials[materialIndex];
                    if (material == null || !material.HasProperty(NL3DShaders.BaseColorShaderProperty))
                        return;
                    color = working.HasColor(NL3DShaders.BaseColorShaderProperty)
                        ? working.GetColor(NL3DShaders.BaseColorShaderProperty)
                        : material.GetColor(NL3DShaders.BaseColorShaderProperty);
                }
                Apply(color.Value);
            }
        }

        private void RefreshCityColors()
        {
            var targets = dashboardStyle != null && binding.HasData ? binding.Visualizations
                .Where(visualization => DashboardObjectBinding.IsDashboardLayerName(visualization.Name)).ToArray()
                : Array.Empty<CityJSONLayerGameObject>();
            foreach (var visualization in cityLayers.Except(targets).ToArray())
                Restore(visualization);

            foreach (var visualization in targets)
            {
                if (cityLayers.Add(visualization))
                    visualization.OnFeatureAdded.AddListener(OnFeatureAdded);

                var styles = visualization.LayerData.GetProperties<StylingPropertyData>().Append(dashboardStyle).ToArray();
                foreach (var feature in visualization.StylingFeatures.Values)
                {
                    if (feature.Geometry is not CityObjectVisualizer visualizer || visualizer == null || !visualizer.HasData || !visualizer.gameObject.activeInHierarchy || !binding.IsDashboardObject(visualizer.CityObject))
                        continue;

                    binding.Objects.TryGetValue(visualizer.CityObject, out var block);
                    var symbolizer = ResolveStyling(feature, block, styles);
                    visualizer.SetFillColor(symbolizer.GetFillColor());
                    visualizer.SetLineColor(symbolizer.GetStrokeColor());
                }
            }
        }

        private void OnFeatureAdded(CityObjectVisualizer visualizer) => colorsPending = true;

        private void OnStylingChanged() => colorsPending = true;

        private void OnTimeChanged(DateTime time)
        {
            if (dashboardStyle != null && cityLayers.Count > 0)
                colorsPending = true;
        }

        private void Restore(CityJSONLayerGameObject visualization)
        {
            cityLayers.Remove(visualization);
            if (visualization == null)
                return;

            visualization.OnFeatureAdded.RemoveListener(OnFeatureAdded);
            if (visualization.HasLayerData && !visualization.LayerData.IsDisposed)
                visualization.ApplyStyling();
        }

        private sealed class LayerStyleSubscription : IDisposable
        {
            private readonly LayerData layer;
            private readonly Action onChanged;
            private readonly HashSet<StylingPropertyData> styles = new();

            public LayerStyleSubscription(LayerData layer, Action onChanged)
            {
                this.layer = layer;
                this.onChanged = onChanged;
                layer.PropertySet.AddListener(OnPropertyChanged);
                layer.PropertyRemoved.AddListener(OnPropertyChanged);
                Refresh();
            }

            private void OnPropertyChanged(LayerPropertyData property)
            {
                if (property is not StylingPropertyData)
                    return;

                Refresh();
                onChanged();
            }

            private void Refresh()
            {
                var current = layer.GetProperties<StylingPropertyData>().ToHashSet();
                foreach (var style in styles.Except(current).ToArray())
                {
                    style.OnStylingChanged.RemoveListener(OnStylingChanged);
                    styles.Remove(style);
                }
                foreach (var style in current)
                {
                    if (styles.Add(style))
                        style.OnStylingChanged.AddListener(OnStylingChanged);
                }
            }

            private void OnStylingChanged() => onChanged();

            public void Dispose()
            {
                layer.PropertySet.RemoveListener(OnPropertyChanged);
                layer.PropertyRemoved.RemoveListener(OnPropertyChanged);
                foreach (var style in styles)
                    style.OnStylingChanged.RemoveListener(OnStylingChanged);
                styles.Clear();
            }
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
