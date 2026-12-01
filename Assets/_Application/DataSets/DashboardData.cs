using System;
using System.Collections.Generic;
using System.Linq;

namespace Netherlands3D.Twin.DataSets
{
    public sealed class DashboardData
    {
        internal static IReadOnlyList<string> Phases { get; } = Array.AsReadOnly(new[] { "BBP", "SO", "VO", "DO" });
        internal IReadOnlyList<string> AvailablePhases { get; }
        public string ProjectTitle { get; }
        public int SourceRowCount { get; }
        public int SkippedRowCount => SkippedLineNumbers.Count;
        public IReadOnlyList<int> SkippedLineNumbers { get; }
        internal IReadOnlyList<(int LineNumber, string Reason)> SkippedRows { get; }
        public IReadOnlyList<HousingRow> Housing { get; }
        public IReadOnlyList<NonHousingRow> NonHousing { get; }
        public IReadOnlyList<ProgramChangeRow> ProgramChanges { get; }

        public DashboardData(IReadOnlyList<HousingRow> housing, IReadOnlyList<NonHousingRow> nonHousing, IReadOnlyList<ProgramChangeRow> programChanges)
            : this(housing, nonHousing, programChanges, Array.Empty<(int, string)>())
        {
        }

        internal DashboardData(IReadOnlyList<HousingRow> housing, IReadOnlyList<NonHousingRow> nonHousing, IReadOnlyList<ProgramChangeRow> programChanges, IReadOnlyList<(int LineNumber, string Reason)> skippedRows, string projectTitle = null)
        {
            ProjectTitle = projectTitle;
            SkippedRows = skippedRows.ToArray();
            SkippedLineNumbers = SkippedRows.Select(row => row.LineNumber).ToArray();
            SourceRowCount = housing.Count + nonHousing.Count + programChanges.Count + SkippedRowCount;
            Housing = housing.Where(IsValid).ToArray();
            NonHousing = nonHousing.Where(IsValid).ToArray();
            ProgramChanges = programChanges.Where(IsValid).ToArray();
            var availablePhases = Housing.Select(row => row.Phase).Concat(NonHousing.Select(row => row.Phase))
                .Concat(ProgramChanges.Select(row => row.Phase)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            AvailablePhases = Phases.Where(availablePhases.Contains).ToArray();
        }

        internal static bool IsValid(HousingRow row) =>
            HasBlockAndPhase(row.Block, row.Phase) && !string.IsNullOrWhiteSpace(row.Segment) && (!row.DwellingCount.HasValue || row.DwellingCount.Value >= 0);

        internal static bool IsValid(NonHousingRow row) =>
            HasBlockAndPhase(row.Block, row.Phase) && !string.IsNullOrWhiteSpace(row.Category) && (!row.GrossFloorArea.HasValue || row.GrossFloorArea.Value >= 0);

        internal static bool IsValid(ProgramChangeRow row) =>
            HasBlockAndPhase(row.Block, row.Phase) && !string.IsNullOrWhiteSpace(row.Deviation);

        private static bool HasBlockAndPhase(string block, string phase) =>
            !string.IsNullOrWhiteSpace(block) && Phases.Contains(phase, StringComparer.OrdinalIgnoreCase);

        public sealed class HousingRow
        {
            public string Block { get; }
            public string Phase { get; }
            public DateTime? SubmissionDate { get; }
            public string Segment { get; }
            public int? Rooms { get; }
            public decimal? MinimumUsableFloorArea { get; }
            public int? DwellingCount { get; }

            public HousingRow(string block, string phase, string segment, int? rooms, decimal? minimumUsableFloorArea, int? dwellingCount)
                : this(block, phase, null, segment, rooms, minimumUsableFloorArea, dwellingCount)
            {
            }

            public HousingRow(string block, string phase, DateTime? submissionDate, string segment, int? rooms, decimal? minimumUsableFloorArea, int? dwellingCount)
            {
                Block = block;
                Phase = phase;
                SubmissionDate = submissionDate;
                Segment = segment;
                Rooms = rooms;
                MinimumUsableFloorArea = minimumUsableFloorArea;
                DwellingCount = dwellingCount;
            }
        }

        public sealed class NonHousingRow
        {
            public string Block { get; }
            public string Phase { get; }
            public string Category { get; }
            public decimal? GrossFloorArea { get; }

            public NonHousingRow(string block, string phase, string category, decimal? grossFloorArea)
            {
                Block = block;
                Phase = phase;
                Category = category;
                GrossFloorArea = grossFloorArea;
            }
        }

        public sealed class ProgramChangeRow
        {
            public string Block { get; }
            public string Phase { get; }
            public string Program { get; }
            public string Deviation { get; }

            public ProgramChangeRow(string block, string phase, string program, string deviation)
            {
                Block = block;
                Phase = phase;
                Program = program;
                Deviation = deviation;
            }
        }
    }
}
