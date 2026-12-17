using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using UnityEngine.Events;

namespace Netherlands3D.Twin.Layers.Properties
{
    [DataContract(Namespace = "https://netherlands3d.eu/schemas/projects/layers/properties", Name = "Url")]
    public class LayerURLPropertyData : LayerPropertyData, ILayerPropertyDataWithAssets
    {
        [DataMember] protected Uri url;
        [DataMember] protected string sessionId;

        [JsonIgnore] public readonly UnityEvent<Uri> OnUrlChanged = new();

        [JsonIgnore]
        public Uri Url
        {
            get => url;
            set
            {
                url = value;
                OnUrlChanged.Invoke(value);
            }
        }

        [JsonIgnore]
        public string SessionId
        {
            get => sessionId;
            set => sessionId = value;
        }

        public LayerURLPropertyData()
        {
            
        }

        public LayerURLPropertyData(Uri url, string sessionId = null)
        {
            this.url = url;
            this.sessionId = sessionId;
        }

        public IEnumerable<LayerAsset> GetAssets()
        {
            return new List<LayerAsset>()
            {
                new (this, url != null ? url : null)
            };
        }
    }
}
