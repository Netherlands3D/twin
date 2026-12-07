using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CsvHelper;
using CsvHelper.Configuration;

namespace Netherlands3D.Dashboarding.DataSets
{
    public static class DashboardCsv
    {
        private static readonly string[] RequiredHeaders =
        {
            "Type", "Blok", "Planproduct", "Segment", "Kamers", "Min GBO",
            "Aantal woningen", "Categorie", "BVO", "Programma", "Afwijking"
        };

        internal static bool HasDashboardColumns(TextReader reader)
        {
            using var csv = Open(reader);
            if (!ReadNextRecord(csv, out _) || !csv.ReadHeader())
                return false;

            var headers = csv.Context.HeaderRecord;
            return !CartesianTileSubObjectColorCsv.HasColorColumns(headers) && RequiredHeaders.All(header => headers.Contains(header));
        }

        public static DashboardData Read(TextReader reader)
        {
            DashboardData data = null;
            var read = ReadAsync(reader, result => data = result);
            try
            {
                while (read.MoveNext())
                {
                }
            }
            finally
            {
                (read as IDisposable)?.Dispose();
            }
            return data;
        }

        internal static IEnumerator ReadAsync(TextReader reader, Action<DashboardData> onComplete, int maxParsesPerFrame = 100)
        {
            using var csv = Open(reader);
            if (!ReadNextRecord(csv, out _) || !csv.ReadHeader())
                throw new FormatException("The dashboard CSV has no header row.");

            var columnCount = csv.Context.HeaderRecord.Length;
            var headers = new HashSet<string>(csv.Context.HeaderRecord, StringComparer.Ordinal);
            if (headers.Count != columnCount || !RequiredHeaders.All(headers.Contains))
                throw new FormatException("The dashboard CSV has invalid column headers.");

            var housing = new List<DashboardData.HousingRow>();
            var nonHousing = new List<DashboardData.NonHousingRow>();
            var programChanges = new List<DashboardData.ProgramChangeRow>();
            var skippedLineNumbers = new List<int>();
            var count = 0;

            while (ReadNextRecord(csv, out var lineNumber))
            {
                if (count++ >= maxParsesPerFrame)
                {
                    count = 1;
                    yield return null;
                }

                if (csv.Context.Record.Length != columnCount)
                {
                    skippedLineNumbers.Add(lineNumber);
                    continue;
                }

                try
                {
                    var block = ReadText(csv, "Blok");
                    var phase = ReadText(csv, "Planproduct");

                    var accepted = ReadText(csv, "Type") switch
                    {
                        "Wonen" => TryAddRow(housing, new DashboardData.HousingRow(block, phase, ReadText(csv, "Segment"),
                            ReadInteger(csv, "Kamers"), ReadDecimal(csv, "Min GBO"), ReadInteger(csv, "Aantal woningen")), DashboardData.IsValid),
                        "Niet-wonen" => TryAddRow(nonHousing, new DashboardData.NonHousingRow(block, phase, ReadText(csv, "Categorie"), ReadDecimal(csv, "BVO")),
                            DashboardData.IsValid),
                        "Programmawijziging" => TryAddRow(programChanges, new DashboardData.ProgramChangeRow(block, phase, ReadText(csv, "Programma"),
                            ReadText(csv, "Afwijking")), DashboardData.IsValid),
                        _ => false
                    };

                    if (!accepted)
                        skippedLineNumbers.Add(lineNumber);
                }
                catch (Exception exception) when (exception is FormatException or OverflowException)
                {
                    skippedLineNumbers.Add(lineNumber);
                }
            }

            onComplete(new DashboardData(housing, nonHousing, programChanges, skippedLineNumbers));
        }

        private static bool TryAddRow<T>(List<T> rows, T row, Func<T, bool> isValid)
        {
            if (!isValid(row))
                return false;

            rows.Add(row);
            return true;
        }

        private static CsvReader Open(TextReader reader)
        {
            var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ";",
                HasHeaderRecord = true,
                IgnoreBlankLines = false
            };

            return new CsvReader(reader, configuration, leaveOpen: true);
        }

        private static bool ReadNextRecord(CsvReader csv, out int lineNumber)
        {
            do
            {
                // RawRow points to the final physical line once CsvHelper reads a multiline record.
                lineNumber = csv.Context.RawRow + 1;
                if (!csv.Read())
                    return false;
            }
            while (csv.Context.Record.Length == 0);

            return true;
        }

        private static string ReadText(IReaderRow csv, string header) => csv.GetField<string>(header)?.Trim();

        private static int? ReadInteger(IReaderRow csv, string header)
        {
            var value = ReadText(csv, header);
            return string.IsNullOrEmpty(value) ? null : int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);
        }

        private static decimal? ReadDecimal(IReaderRow csv, string header)
        {
            var value = ReadText(csv, header);
            return string.IsNullOrEmpty(value) ? null : decimal.Parse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);
        }
    }
}
