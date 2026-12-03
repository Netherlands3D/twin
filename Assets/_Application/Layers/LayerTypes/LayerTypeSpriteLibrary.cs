using System;
using System.Collections.Generic;
using Netherlands3D.Functionalities.LASImporter;
using Netherlands3D.Functionalities.OGC3DTiles;
using Netherlands3D.Functionalities.Wms;
using Netherlands3D.Twin.Layers.LayerTypes.CartesianTiles;
using Netherlands3D.Twin.Layers.LayerTypes.CartesianTiles.Properties;
using Netherlands3D.Twin.Layers.LayerTypes.GeoJsonLayers;
using Netherlands3D.Twin.Layers.LayerTypes.HierarchicalObject;
using Netherlands3D.Twin.Layers.LayerTypes.Polygons;
using Netherlands3D.Twin.Layers.LayerTypes.Polygons.Properties;
using Netherlands3D.Twin.Projects;
using Netherlands3D.FirstPersonViewer.Layers;
using UnityEngine;
using Netherlands3D.Twin.Layers.Properties;
using Netherlands3D.UI_Toolkit.Scripts;

namespace Netherlands3D.Twin.Layers.LayerTypes
{
    public static class LayerTypeSpriteLibrary
    {
        //todo UI Toolkit in the future we hope to refactor this class away, and have a presets for sprites which we can use also for prefabassetentries
        //the refactor will be dependent on the icon refactor story https://gemeente-amsterdam.atlassian.net/browse/S3DA-2101

        private static readonly Dictionary<Type, Func<LayerPropertyData, string>> iconsByProperty = new();
        private static readonly Dictionary<Type, Func<LayerGameObject, string>> iconsByLayer = new();

        static LayerTypeSpriteLibrary()
        {
            //TODO: Registering icons should be done externally for all icons.
            RegisterIconByProperty<FolderPropertyData>(p => p.IsScenario ? IconImage.SCENARIO : IconImage.FOLDER);
            RegisterIconByProperty<PolygonSelectionLayerPropertyData>(p =>
                p.ShapeType switch
                {
                    ShapeType.Line => IconImage.LINE,
                    ShapeType.Grid => IconImage.ORTHOGONAL_VIEW,
                    _ => IconImage.POLYGON
                });

            RegisterIconByLayer<WMSLayerGameObject>(IconImage.MAP);
            RegisterIconByLayer<GeoJsonLayerGameObject>(IconImage.MAP);
            RegisterIconByLayer<CartesianTileLayerGameObject>(IconImage.TILE);
            RegisterIconByLayer<Tile3DLayerGameObject>(IconImage.TILE);
            RegisterIconByLayer<GroundPlaneLayerGameObject>(IconImage.TILE);
            RegisterIconByLayer<WorldAnnotationLayerGameObject>(IconImage.ANNOTATION);
            RegisterIconByLayer<CameraPositionLayerGameObject>(IconImage.VIDEO_CAMERA);
            RegisterIconByLayer<FirstPersonCameraLayerGameObject>(IconImage.FPV);
            RegisterIconByLayer<HierarchicalObjectLayerGameObject>(IconImage.OBJECT);
            RegisterIconByLayer<ObjectScatterLayerGameObject>(IconImage.SCATTER_OBJECT);
            RegisterIconByLayer<LASPointCloudLayer>(IconImage.POINT);
            RegisterIconByLayer<PolygonSelectionLayerGameObject>(IconImage.POLYGON);
        }

        public static void RegisterIconByProperty<T>(string icon) where T : LayerPropertyData
        {
            RegisterIconByProperty<T>(_ => icon);
        }

        public static void RegisterIconByProperty<T>(Func<T, string> function) where T : LayerPropertyData
        {
            iconsByProperty[typeof(T)] = property => function((T)property);
        }

        public static void RegisterIconByLayer<T>(string icon) where T : LayerGameObject
        {
            RegisterIconByLayer<T>(_ => icon);
        }

        public static void RegisterIconByLayer<T>(Func<T, string> function) where T : LayerGameObject
        {
            iconsByLayer[typeof(T)] = layer => function((T)layer);
        }
    
        public static string GetIconImage(LayerData layer)
        {
            foreach (var property in layer.LayerProperties)
            {
                if (iconsByProperty.TryGetValue(property.GetType(), out var function))
                    return function(property);
            }
            
            /*
            TODO: Fix or move to appropriate location. (blocked by https://gemeente-amsterdam.atlassian.net/browse/S3DA-2436)
            var source = layer.GetProperty<LayerURLPropertyData>()?.Url ?? layer.GetProperty<CartesianTileSubObjectColorPropertyData>()?.Data;
            if (source?.IsAbsoluteUri == true && source.AbsolutePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                return IconImage.CSV;
            */
            
            if (layer.PrefabIdentifier == null) 
            {
                Debug.LogError($"layer has no prefabIdentifier specified");
                return IconImage.HELP;
            }

            return GetIconImage(layer.PrefabIdentifier);
        }

        public static string GetIconImage(string prefabId)
        {
            if (string.IsNullOrEmpty(prefabId))
            {
                throw new ArgumentException("prefabId can't be null or empty");
            }

            var template = App.Layers.AssetLibrary.GetPrefabById(prefabId);

            if (iconsByLayer.TryGetValue(template.GetType(), out var function))
            {
                return function(template);
            }
            
            Debug.LogError($"layer type of {template.GetType()} is not specified");
            return IconImage.HELP;
            
        }
    }
}
