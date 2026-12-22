using System;
using System.IO;
using Netherlands3D.Credentials;
using Netherlands3D.Credentials.StoredAuthorization;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Functionalities.Wms.LayerPresets;
using Netherlands3D.Legend;
using Netherlands3D.OgcWebServices.Shared;
using Netherlands3D.Services;
using Netherlands3D.Twin.Layers.LayerPresets;
using UnityEngine;

namespace Netherlands3D.Functionalities.Wms
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/WMSImportAdapter", fileName = "WMSImportAdapter", order = 0)]
    public class WMSImportAdapter : ScriptableObject, IDataTypeAdapter<LayerPresetResult>, IAdapterWithStoredAuthorization
    {
        [SerializeField] private WMSLayerGameObject layerPrefab;
        private StoredAuthorization storedAuthorization;

        public bool Supports(LocalFile localFile)
        {
            var cachedDataPath = localFile.LocalFilePath;
            var url = OgcWebServicesUtility.NormalizeUrl(localFile.SourceUrl);
            
            if(string.IsNullOrEmpty(cachedDataPath)) return false;

            var bodyContents = File.ReadAllText(cachedDataPath);

            // if this is not a capabilities uri, it should be a GetMap uri; otherwise we do not support this
            if (!OgcWebServicesUtility.IsSupportedGetCapabilitiesUrl(url, bodyContents, ServiceType.Wms))
            {
                return OgcWebServicesUtility.IsValidUrl(url, ServiceType.Wms, RequestType.GetMap);
            }

            var request = new WmsGetCapabilities(url, bodyContents);

            // it should not just be a capabilities file, we also want to support BBOX!
            if (!request.CapableOfBoundingBoxes)
            {
                Debug.Log("<color=orange>WMS BBOX filter not supported.</color>");
                return false;
            }

            return true;
        }
        public LayerPresetResult Execute(LocalFile localFile)
        {
            var url = OgcWebServicesUtility.NormalizeUrl(localFile.SourceUrl);
            var folderPreset = new FolderPreset.Args(url.AbsoluteUri); //todo: this folder should not be here, because it is not part of the imported data. This will be removed in a future ticket when selecting individual maps will be made possible

            var cachedDataPath = localFile.LocalFilePath;
            var bodyContents = File.ReadAllText(cachedDataPath);

            if (OgcWebServicesUtility.IsSupportedGetCapabilitiesUrl(url, bodyContents, ServiceType.Wms))
            {
                var request = new WmsGetCapabilities(url, bodyContents);
                BoundingBoxCache.AddBoundingBoxContainer(request);
                
                //since we already have the GetCapabilities downloaded, we can set the legend urls. this will save a webrequest to re-download the GetCapabilities when the legends are requested.
                var legends = request.GetLegendUrls();
                ServiceLocator.GetService<LegendBehaviour>().SetLegendUrls(url.ToString(), legends);

                var maps = request.GetMaps(
                    layerPrefab.PreferredImageSize.x,
                    layerPrefab.PreferredImageSize.y,
                    layerPrefab.TransparencyEnabled
                );

                var presets = new LayerPresetArgs[maps.Count];
                for (var i = 0; i < maps.Count; i++) //todo test if this is now performant due to async visualisations
                {
                    var map = maps[i];
                    var preset = CreatePreset(map, url, i < layerPrefab.DefaultEnabledLayersMax);
                    presets[i] = preset;
                }
                return new LayerPresetResult() { parent = folderPreset, children = presets };
            }

            if (OgcWebServicesUtility.IsValidUrl(url, ServiceType.Wms, RequestType.GetMap))
            {
                var request = new GetMapRequest(url, bodyContents);
                var map = request.CreateMapFromCapabilitiesUrl(
                    url,
                    layerPrefab.PreferredImageSize.x,
                    layerPrefab.PreferredImageSize.y,
                    layerPrefab.TransparencyEnabled
                );
                var preset = CreatePreset(map, url, true);
                return new LayerPresetResult() { parent = preset, children = null };
            }

            throw new ArgumentException("Unrecognized WMS request type: " + url);
        }

        private LayerPresetArgs CreatePreset(MapFilters mapFilters, Uri url, bool defaultEnabled)
        {
            string sessionId = null;
            if(storedAuthorization != null && storedAuthorization is SessionToken)//todo make generic
                sessionId = ((SessionToken)storedAuthorization).SessionId;
            return new WmsLayerPreset.Args(url, mapFilters, defaultEnabled, sessionId);
        }

        public void SetStoredAuthorization(StoredAuthorization storedAuthorization)
        {
            this.storedAuthorization  = storedAuthorization;
        }
    }
}