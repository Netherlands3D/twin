using System;

namespace Netherlands3D.Twin.Layers.Properties
{
    public interface ILayerPropertyDataWithAvailability
    {
        bool IsAvailable { get; }
        event Action AvailabilityChanged;
    }
}
