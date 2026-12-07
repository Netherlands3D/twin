using System;
using Netherlands3D.Twin.Layers;
using Netherlands3D.Twin.Layers.LayerPresets;
using Netherlands3D.Twin.Layers.Properties;

namespace Netherlands3D.Functionalities.Wms.LayerPresets
{
    [LayerPreset("wms-layer")]
    public sealed class WmsLayerPreset : ILayerPreset<WmsLayerPreset.Args>
    {
        private const string PrefabIdentifier = "7ddb78a6acbf44d4e84910b5684042b7";

        public sealed class Args : LayerPresetArgs<WmsLayerPreset>
        {
            public Uri Url { get; }
            public MapFilters Filters { get; }
            public bool DefaultEnabled { get; }
            public string SessionId { get; }

            public Args(Uri uri, MapFilters filters, bool defaultEnabled = false, string sessionId = null) 
            {
                Url = uri ?? throw new ArgumentNullException(nameof(uri));
                Filters = filters;
                DefaultEnabled = defaultEnabled;
                SessionId = sessionId;
            }
        }

        public ILayerBuilder Apply(ILayerBuilder builder, Args args)
        {
            return builder
                .OfType(PrefabIdentifier)
                .NamedAs(args.Filters.title ?? args.Filters.name)
                .AddProperty(new LayerURLPropertyData(args.Filters.ToUrlBasedOn(args.Url), args.SessionId))
                .WhenBuilt(layerData => layerData.ActiveSelf = args.DefaultEnabled);
        }

        public ILayerBuilder Apply(ILayerBuilder builder, LayerPresetArgs args) => Apply(builder, (Args)args);
    }
}