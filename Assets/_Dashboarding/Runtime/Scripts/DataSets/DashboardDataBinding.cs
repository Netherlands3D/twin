using System;
using Netherlands3D.Dashboarding.Layers.Properties;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Projects;
using UnityEngine.Events;
using LayerService = Netherlands3D.Twin.Services.Layers;

namespace Netherlands3D.Dashboarding.DataSets
{
    internal sealed class DashboardDataBinding : IDisposable
    {
        private readonly LayerService layers;
        private readonly ProjectData project;

        public DashboardCsvPropertyData Source { get; private set; }
        public DashboardData Data => Source?.Data;
        public UnityEvent Changed { get; } = new();

        public DashboardDataBinding(LayerService layers)
        {
            this.layers = layers;
            project = ProjectData.Current;
            layers.LayerAdded.AddListener(OnLayerAdded);
            layers.LayerRemoved.AddListener(OnLayerRemoved);
            project.OnDataChanged.AddListener(OnProjectLoaded);
            Refresh();
        }

        public void Dispose()
        {
            layers.LayerAdded.RemoveListener(OnLayerAdded);
            layers.LayerRemoved.RemoveListener(OnLayerRemoved);
            project.OnDataChanged.RemoveListener(OnProjectLoaded);
            Source?.DataChanged.RemoveListener(Refresh);
            Source = null;
        }

        private void OnLayerAdded(LayerData layer)
        {
            if (layer.HasProperty<DashboardCsvPropertyData>())
                Refresh();
        }

        private void OnLayerRemoved(LayerData layer, bool isRemovalRoot) => OnLayerAdded(layer);

        private void OnProjectLoaded(ProjectData project) => Refresh();

        private void Refresh()
        {
            DashboardCsvPropertyData nextSource = null;
            foreach (var layer in project.RootLayer.GetFlatHierarchy())
            {
                if (layer.IsDisposed || layer.GetProperty<DashboardCsvPropertyData>() is not { } candidate)
                    continue;

                // Prefer loaded data, but also observe a source whose project asset is still loading.
                nextSource ??= candidate;
                if (candidate.Data == null)
                    continue;

                nextSource = candidate;
                break;
            }

            if (!ReferenceEquals(Source, nextSource))
            {
                Source?.DataChanged.RemoveListener(Refresh);
                Source = nextSource;
                Source?.DataChanged.AddListener(Refresh);
            }

            Changed.Invoke();
        }
    }
}
