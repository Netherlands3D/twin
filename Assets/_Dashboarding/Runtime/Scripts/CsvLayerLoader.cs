using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using CsvHelper;
using ICSharpCode.SharpZipLib.Zip;
using Netherlands3D.Dashboarding.DataSets;
using Netherlands3D.Dashboarding.Layers.LayerPresets;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Dashboarding
{
    internal sealed class CsvLayerLoader
    {
        private const int MaxSkippedRowsInMessage = 5;
        private const int MaxSkippedDetailsLength = 1000;
        private const int MaxSkippedReasonLength = 160;

        internal static CsvLayerLoader Instance { get; private set; }

        private readonly MonoBehaviour coroutineHost;
        private LoadRequest activeRequest;

        internal CsvLayerLoader(MonoBehaviour coroutineHost)
        {
            this.coroutineHost = coroutineHost;
        }

        internal void Enable() => Instance = this;

        internal void Disable()
        {
            CancelAll();
            if (ReferenceEquals(Instance, this))
                Instance = null;
        }

        internal void Load(LayerData layer)
        {
            var dashboard = layer.GetProperty<DashboardCsvPropertyData>();
            if (dashboard != null && dashboard.Data == null && activeRequest?.Layer != layer)
                StartLoad(layer, dashboard.Url);
        }

        internal void Replace(LayerData layer, Uri source, string fileName)
        {
            StartLoad(layer, source, fileName);
        }

        internal void ImportDashboard(Uri source, string fileName)
        {
            StartLoad(null, source, fileName);
        }

        private void StartLoad(LayerData layer, Uri source, string fileName = null)
        {
            if (!ReferenceEquals(Instance, this) || !DashboardingConfigurator.IsDashboardingEnabled || layer?.IsDisposed == true) return;

            CancelAll();

            var request = new LoadRequest
            {
                Layer = layer,
                Root = ProjectData.Current.RootLayer,
                Source = source,
                FileName = fileName
            };
            activeRequest = request;
            request.Coroutine = coroutineHost.StartCoroutine(Read(request));
        }

        private bool IsCurrent(LoadRequest request)
        {
            return ReferenceEquals(activeRequest, request) &&
                (request.Layer == null || !request.Layer.IsDisposed) && ReferenceEquals(request.Root, ProjectData.Current.RootLayer) && DashboardingConfigurator.IsDashboardingEnabled;
        }

        private IEnumerator Read(LoadRequest request)
        {
            // Let the synchronous import callbacks finish before reading the source.
            yield return null;

            Exception error = null;
            if (IsCurrent(request))
            {
                try
                {
                    request.Reader = Open(request);
                }
                catch (Exception exception)
                {
                    error = exception;
                }
            }

            while (error == null && IsCurrent(request))
            {
                var hasNext = false;
                try
                {
                    hasNext = request.Reader.MoveNext();
                }
                catch (Exception exception)
                {
                    error = exception;
                }

                if (error != null || !hasNext || !IsCurrent(request)) break;
                yield return request.Reader.Current;
            }
            Complete(request, error);
        }

        private IEnumerator Open(LoadRequest request)
        {
            var path = request.Source != null ? AssetUriFactory.GetLocalPath(request.Source) : null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                throw new FileNotFoundException("The dashboard source is not available locally.", path);

            if (DashboardXlsx.IsWorkbook(path))
                return DashboardXlsx.ReadAsync(path, data => request.Apply = () => ApplyDashboard(request, data));

            request.Stream = File.OpenText(path);
            return DashboardCsv.ReadAsync(request.Stream, data => request.Apply = () => ApplyDashboard(request, data));
        }

        private void Complete(LoadRequest request, Exception error)
        {
            var reportError = IsCurrent(request);
            var apply = reportError ? request.Apply : null;
            try
            {
                Release(request, false);
            }
            catch (Exception exception)
            {
                error ??= exception;
            }

            if (!reportError) return;
            if (error == null)
            {
                apply?.Invoke();
                return;
            }

            var format = GetDashboardFormat(request);
            var reason = error is DashboardImportFormatException ? error.Message : "Controleer het bestandsformaat.";
            App.Snackbar.DisplayError($"Dit {format}-bestand kan niet worden ingeladen. {reason}");
            if (error is IOException or UnauthorizedAccessException or CsvHelperException or FormatException or ZipException or XmlException)
                Debug.LogWarning($"{format} voor laag '{request.Layer?.Name ?? request.FileName}' kon niet worden ingelezen ({error.GetType().Name}).");
            else
                Debug.LogException(error);
            ResumePreviousSource(request);
        }

        private static string GetDashboardFormat(LoadRequest request) => DashboardXlsx.IsWorkbook(request.Source?.LocalPath) ? "XLSX" : "CSV";

        private static void ApplyDashboard(LoadRequest request, DashboardData data)
        {
            var format = GetDashboardFormat(request);
            if (data.Housing.Count == 0 && data.NonHousing.Count == 0 && data.ProgramChanges.Count == 0)
            {
                App.Snackbar.DisplayError($"Dit {format}-bestand bevat geen bruikbare gegevens." + GetSkippedLinesMessage(data));
                ResumePreviousSource(request);
                return;
            }

            if (request.Layer == null)
            {
                App.Layers.Add(new DashboardCsvPreset.Args(request.FileName, new DashboardCsvPropertyData(request.Source, data)));
            }
            else
            {
                var property = request.Layer.GetProperty<DashboardCsvPropertyData>();
                property.Url = request.Source;
                property.SetData(data);
                UpdateName(request);
            }
            if (data.SkippedRowCount > 0)
                App.Snackbar.DisplayError($"Het {format}-bestand is ingeladen met overgeslagen rijen." + GetSkippedLinesMessage(data));
        }

        private static void UpdateName(LoadRequest request)
        {
            if (request.FileName != null && request.Layer.Name != request.FileName)
                request.Layer.Name = request.FileName;
        }

        private static void ResumePreviousSource(LoadRequest request)
        {
            // A replacement may have interrupted the first load of the existing source.
            if (request.FileName != null && request.Layer != null && !request.Layer.IsDisposed)
                Instance.Load(request.Layer);
        }

        private static string GetSkippedLinesMessage(DashboardData data)
        {
            if (data.SkippedRowCount == 0)
                return string.Empty;

            var message = new StringBuilder($"\nOvergeslagen rijen: {data.SkippedRowCount}.");
            var shownRows = 0;
            foreach (var row in data.SkippedRows.Take(MaxSkippedRowsInMessage))
            {
                var prefix = $"\nRij {row.LineNumber}: ";
                var remainingRows = data.SkippedRowCount - shownRows - 1;
                var suffix = remainingRows > 0 ? $"\nNog {remainingRows} overgeslagen rijen worden niet getoond." : string.Empty;
                var availableLength = Math.Min(MaxSkippedReasonLength, MaxSkippedDetailsLength - message.Length - prefix.Length - suffix.Length);
                if (availableLength <= 3) break;

                var reasonLength = Math.Min(row.Reason.Length, availableLength);
                var truncated = reasonLength < row.Reason.Length;
                if (truncated)
                {
                    reasonLength -= 3;
                    if (reasonLength > 0 && char.IsHighSurrogate(row.Reason[reasonLength - 1]))
                        reasonLength--;
                }

                var reason = row.Reason.Substring(0, reasonLength).Replace('\r', ' ').Replace('\n', ' ');
                message.Append(prefix).Append(reason);
                if (truncated)
                    message.Append("...");
                shownRows++;
            }

            if (shownRows < data.SkippedRowCount)
                message.Append($"\nNog {data.SkippedRowCount - shownRows} overgeslagen rijen worden niet getoond.");

            return message.ToString();
        }

        internal void Cancel(LayerData layer)
        {
            if (activeRequest != null && activeRequest.Layer == layer)
                Release(activeRequest, true);
        }

        internal void CancelAll()
        {
            if (activeRequest != null)
                Release(activeRequest, true);
        }

        private void Release(LoadRequest request, bool stopCoroutine)
        {
            if (!ReferenceEquals(activeRequest, request)) return;

            activeRequest = null;
            if (stopCoroutine && request.Coroutine != null)
                coroutineHost.StopCoroutine(request.Coroutine);

            var reader = request.Reader as IDisposable;
            var stream = request.Stream;
            request.Reader = null;
            request.Stream = null;
            request.Apply = null;
            try
            {
                reader?.Dispose();
            }
            finally
            {
                stream?.Dispose();
            }
        }

        private sealed class LoadRequest
        {
            internal LayerData Layer;
            internal LayerData Root;
            internal Uri Source;
            internal string FileName;
            internal IEnumerator Reader;
            internal TextReader Stream;
            internal Coroutine Coroutine;
            internal Action Apply;
        }
    }
}
