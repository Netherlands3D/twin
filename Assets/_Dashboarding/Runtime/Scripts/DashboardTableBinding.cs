using System;
using System.Globalization;
using System.Linq;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Dashboarding.UI;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using UnityEngine.UIElements;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding
{
    internal sealed class DashboardTableBinding
    {
        private static readonly CultureInfo NumberCulture = CultureInfo.GetCultureInfo("nl-NL");
        private const string SquareMetres = " m\u00b2";

        private readonly DashboardBlockOverview blockOverview;
        private readonly DashboardPhaseComparisonPanel phaseComparison;
        private readonly ProjectDataHandler projectLoader;
        private LayerService layers;
        private DashboardCsvPropertyData source;
        private DashboardData displayedData;

        internal DashboardTableBinding(DashboardHUD hud, ProjectDataHandler projectLoader)
        {
            blockOverview = hud.Q<DashboardBlockOverview>();
            phaseComparison = hud.Q<DashboardPhaseComparisonPanel>();
            this.projectLoader = projectLoader;
        }

        internal void Enable()
        {
            if (layers != null)
                return;

            layers = App.Layers;
            layers.LayerAdded.AddListener(OnLayerAdded);
            layers.LayerRemoved.AddListener(OnLayerRemoved);
            projectLoader.OnLoadStarted.AddListener(OnLoadStarted);
            projectLoader.OnLoadCompleted.AddListener(RefreshData);
            projectLoader.OnLoadFailed.AddListener(OnLoadFailed);
            RefreshData(ProjectData.Current);
        }

        internal void Disable()
        {
            if (layers == null)
                return;

            layers.LayerAdded.RemoveListener(OnLayerAdded);
            layers.LayerRemoved.RemoveListener(OnLayerRemoved);
            projectLoader.OnLoadStarted.RemoveListener(OnLoadStarted);
            projectLoader.OnLoadCompleted.RemoveListener(RefreshData);
            projectLoader.OnLoadFailed.RemoveListener(OnLoadFailed);
            layers = null;
            SetSource(null);
        }

        private void OnLoadStarted() => SetSource(null);

        private void OnLoadFailed() => RefreshData(ProjectData.Current);

        private void OnLayerAdded(LayerData layer)
        {
            if (layer.HasProperty<DashboardCsvPropertyData>())
                RefreshData(ProjectData.Current);
        }

        private void OnLayerRemoved(LayerData layer, bool isRemovalRoot) => OnLayerAdded(layer);

        private void RefreshData(ProjectData project)
        {
            var property = project?.RootLayer?.GetFlatHierarchy()
                .Where(layer => !layer.IsDisposed)
                .Select(layer => layer.GetProperty<DashboardCsvPropertyData>())
                .FirstOrDefault(candidate => candidate != null);
            SetSource(property);
        }

        private void SetSource(DashboardCsvPropertyData property)
        {
            if (!ReferenceEquals(source, property))
            {
                if (source != null)
                    source.DataChanged -= OnDataChanged;
                source = property;
                if (source != null)
                    source.DataChanged += OnDataChanged;
            }

            ShowData(source?.Data);
        }

        private void OnDataChanged() => ShowData(source?.Data);

        private void ShowData(DashboardData data)
        {
            if (ReferenceEquals(displayedData, data))
                return;

            displayedData = data;
            var summary = DashboardSummary.Calculate(data);
            var phases = summary.Phases;

            phaseComparison.SetKeyFigureData(
                phases.Select(phase => FormatNumber(phase.Dwellings)).ToArray(),
                FormatChanges(phases, phase => phase.Dwellings, ""),
                phases.Select(phase => FormatNumber(phase.AverageMinimumFloorArea, SquareMetres)).ToArray(),
                FormatChanges(phases, phase => phase.AverageMinimumFloorArea, SquareMetres),
                phases.Select(phase => FormatNumber(phase.GrossFloorArea, SquareMetres)).ToArray(),
                FormatChanges(phases, phase => phase.GrossFloorArea, SquareMetres));

            phaseComparison.SetBreakdownData(
                summary.Segments.Select(row => (row.Label, row.Values.Select((value, i) => FormatSegment(value, phases[i].Dwellings)).ToArray())).ToArray(),
                FormatBreakdown(summary.Rooms),
                FormatBreakdown(summary.Categories, SquareMetres),
                FormatBreakdown(summary.SocialFacilities, SquareMetres));

            phaseComparison.SetSourceData(
                phases.Any(phase => phase.HousingSources.HasData), phases.Any(phase => phase.NonHousingSources.HasData),
                phases.Select(phase => FormatSources(phase.HousingSources)).ToArray(),
                phases.Select(phase => FormatSources(phase.NonHousingSources)).ToArray());
            phaseComparison.Refresh();

            var block = DashboardSummary.FirstBlockWithData(data);
            var blockPhases = block == null ? Array.Empty<DashboardSummary.PhaseTotals>() : DashboardSummary.CalculatePhases(data, block);
            var availablePhases = blockPhases.Where(phase => phase.HasData).ToArray();
            var housingPhase = availablePhases.LastOrDefault(phase => phase.HousingSources.HasData);
            var nonHousingPhase = availablePhases.LastOrDefault(phase => phase.NonHousingSources.HasData);
            var sourcePhases = new[]
            {
                housingPhase.HasData ? $"Wonen: {housingPhase.Phase}" : null,
                nonHousingPhase.HasData ? $"Niet-wonen: {nonHousingPhase.Phase}" : null
            }.Where(source => source != null);

            blockOverview.HeaderText = availablePhases.Length > 0 ? $"Overzicht {DashboardSummary.BlockName(block)} ({string.Join(", ", sourcePhases)})" : "Bouwblokoverzicht";
            blockOverview.TotalDwellings = FormatNumber(housingPhase.Dwellings);
            blockOverview.SocialDwellings = FormatNumber(housingPhase.SocialDwellings);
            blockOverview.MidRentDwellings = FormatNumber(housingPhase.MidRentDwellings);
            blockOverview.FreeSectorDwellings = FormatNumber(housingPhase.FreeSectorDwellings);
            blockOverview.AverageMinimumFloorArea = FormatNumber(housingPhase.AverageMinimumFloorArea, SquareMetres);
            blockOverview.AvailablePhases = string.Join(" / ", availablePhases.Select(phase => phase.Phase));
            blockOverview.NonHousingGrossFloorArea = FormatNumber(nonHousingPhase.GrossFloorArea, SquareMetres);
        }

        private static (string Label, string[] Cells)[] FormatBreakdown(DashboardSummary.BreakdownRow[] rows, string unit = "")
        {
            return rows.Select(row => (row.Label, row.Values.Select(value => FormatNumber(value, unit)).ToArray())).ToArray();
        }

        private static string FormatSources(DashboardSummary.PhaseSources sources)
        {
            var sourceCounts = DashboardData.Phases.Select(phase => (Phase: phase, Count: sources.BlockPhases.Count(entry => string.Equals(entry.Value, phase, StringComparison.OrdinalIgnoreCase))))
                .Where(source => source.Count > 0).Select(source => $"{source.Phase}: {source.Count}");
            return $"{sources.Phase}: {sources.ExactBlocks} blokken met gegevens van deze fase, {sources.EarlierBlocks} met een eerdere uitwerking, {sources.MissingBlocks} zonder uitwerking.\nBronfasen: {string.Join(", ", sourceCounts)}. Lege numerieke waarden blijven onbekend.";
        }

        private static string FormatSegment(DashboardSummary.NumericResult value, DashboardSummary.NumericResult phaseTotal)
        {
            var count = FormatNumber(value);
            var share = DashboardSummary.CalculateSegmentShare(value, phaseTotal);
            return share.CompleteValue.HasValue ? $"{count} ({share.CompleteValue.Value.ToString("0%", NumberCulture)})" : count;
        }

        private static string FormatNumber(DashboardSummary.NumericResult result, string unit = "")
        {
            if (result.Status == DashboardSummary.ResultStatus.NotApplicable)
                return "n.v.t.";

            if (!result.Value.HasValue)
                return string.Empty;

            var number = result.Value.Value.ToString("#,0.##", NumberCulture) + unit;
            return result.Status == DashboardSummary.ResultStatus.Partial ? $"{number}*" : number;
        }

        private static string[] FormatChanges(DashboardSummary.PhaseTotals[] phases, Func<DashboardSummary.PhaseTotals, DashboardSummary.NumericResult> selectValue,
            string unit)
        {
            var changes = DashboardSummary.CalculateChanges(phases.Select(selectValue).ToArray());
            return changes.Select(change =>
            {
                if (!change.Difference.Value.HasValue)
                    return string.Empty;

                var difference = change.Difference.Value.Value.ToString("+#,0.##;-#,0.##;0", NumberCulture) + unit;
                var formatted = change.RelativeChange.Value.HasValue
                    ? $"{difference} ({change.RelativeChange.Value.Value.ToString("+0%;-0%;0%", NumberCulture)})"
                    : difference;
                return change.Difference.Status == DashboardSummary.ResultStatus.Partial ? $"{formatted}*" : formatted;
            }).ToArray();
        }
    }
}
