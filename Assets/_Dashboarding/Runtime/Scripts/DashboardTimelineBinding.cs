using System;
using System.Collections.Generic;
using System.Linq;
using Netherlands3D.ProjectTime;
using Netherlands3D.Timeline;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.Twin.Projects;
using LayerService = Netherlands3D.Twin.Services.Layers;
using TimelineControl = Netherlands3D.UI.Components.Timeline;

namespace Netherlands3D.Dashboarding
{
    internal sealed class DashboardTimelineBinding : IDisposable
    {
        private readonly TimelineControl timeline;
        private readonly LayerService layers;
        private readonly TimeService timeService;
        private readonly ProjectData project;
        private readonly HashSet<LayerData> trackedLayers = new();
        private readonly HashSet<TimelineStatusStylingLayerPropertyData> trackedProperties = new();

        internal DashboardTimelineBinding(TimelineControl timeline, LayerService layers, TimeService timeService)
        {
            this.timeline = timeline;
            this.layers = layers;
            this.timeService = timeService;
            project = ProjectData.Current;
            layers.LayerAdded.AddListener(OnLayerAdded);
            layers.LayerRemoved.AddListener(OnLayerRemoved);
            project.OnDataChanged.AddListener(OnProjectChanged);
            OnProjectChanged(project);
        }

        private void OnProjectChanged(ProjectData data)
        {
            var currentLayers = data.RootLayer.GetFlatHierarchy().Where(layer => !layer.IsDisposed).ToHashSet();
            foreach (var layer in trackedLayers.Except(currentLayers).ToArray())
                UntrackLayer(layer);
            foreach (var layer in currentLayers)
                TrackLayer(layer);
            RefreshProperties();
        }

        private void OnLayerAdded(LayerData layer)
        {
            TrackLayer(layer);
            RefreshProperties();
        }

        private void OnLayerRemoved(LayerData layer, bool isRemovalRoot)
        {
            UntrackLayer(layer);
            RefreshProperties();
        }

        private void TrackLayer(LayerData layer)
        {
            if (layer.IsDisposed || !trackedLayers.Add(layer))
                return;

            layer.PropertySet.AddListener(OnPropertyChanged);
            layer.PropertyRemoved.AddListener(OnPropertyChanged);
        }

        private void UntrackLayer(LayerData layer)
        {
            if (!trackedLayers.Remove(layer))
                return;

            layer.PropertySet.RemoveListener(OnPropertyChanged);
            layer.PropertyRemoved.RemoveListener(OnPropertyChanged);
        }

        private void OnPropertyChanged(LayerPropertyData property)
        {
            if (property is TimelineStatusStylingLayerPropertyData)
                RefreshProperties();
        }

        private void RefreshProperties()
        {
            var current = trackedLayers.Where(layer => !layer.IsDisposed)
                .SelectMany(layer => layer.GetProperties<TimelineStatusStylingLayerPropertyData>()).ToHashSet();
            foreach (var property in trackedProperties.Except(current).ToArray())
                UntrackProperty(property);
            foreach (var property in current)
            {
                if (!trackedProperties.Add(property))
                    continue;

                property.TimestampCollectionAdded.AddListener(OnTimestampAdded);
                property.TimestampCollectionRemoved.AddListener(OnTimestampRemoved);
            }
            UpdateRange();
        }

        private void UntrackProperty(TimelineStatusStylingLayerPropertyData property)
        {
            property.TimestampCollectionAdded.RemoveListener(OnTimestampAdded);
            property.TimestampCollectionRemoved.RemoveListener(OnTimestampRemoved);
            trackedProperties.Remove(property);
        }

        private void OnTimestampAdded(object feature, TimestampCollection collection)
        {
            if (collection.Timestamps.Count > 0)
                timeline.IncludeTimeRange(collection.LowestTimestamp.timestamp, collection.HighestTimestamp.timestamp);
        }

        private void OnTimestampRemoved(object feature) => UpdateRange();

        private void UpdateRange()
        {
            var current = timeService.Time;
            var min = current;
            var max = current;
            foreach (var collection in trackedProperties.SelectMany(property => property.TimestampCollections.Values))
            {
                if (collection.Timestamps.Count == 0)
                    continue;

                if (collection.LowestTimestamp.timestamp < min)
                    min = collection.LowestTimestamp.timestamp;
                if (collection.HighestTimestamp.timestamp > max)
                    max = collection.HighestTimestamp.timestamp;
            }
            timeline.CurrentValue = current;
            timeline.IncludeTimeRange(min, max);
            timeline.UpdateTimelineVisibility(trackedProperties.Count > 0);
        }

        public void Dispose()
        {
            layers.LayerAdded.RemoveListener(OnLayerAdded);
            layers.LayerRemoved.RemoveListener(OnLayerRemoved);
            project.OnDataChanged.RemoveListener(OnProjectChanged);
            foreach (var layer in trackedLayers.ToArray())
                UntrackLayer(layer);
            foreach (var property in trackedProperties.ToArray())
                UntrackProperty(property);
            timeline.UpdateTimelineVisibility(false);
        }
    }
}
