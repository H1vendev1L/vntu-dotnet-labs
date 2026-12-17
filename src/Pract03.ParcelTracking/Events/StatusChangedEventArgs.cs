using Pract03.ParcelTracking.Models;

namespace Pract03.ParcelTracking.Events;

/// <summary>
/// Аргументи події зміни статусу відправлення.
/// </summary>
public class StatusChangedEventArgs<T> : EventArgs where T : IShipment
{
    public T Shipment { get; }
    public ShipmentStatus OldStatus { get; }
    public ShipmentStatus NewStatus { get; }
    public DateTime ChangedAt { get; }

    public StatusChangedEventArgs(T shipment, ShipmentStatus oldStatus, ShipmentStatus newStatus)
    {
        ArgumentNullException.ThrowIfNull(shipment);

        Shipment = shipment;
        OldStatus = oldStatus;
        NewStatus = newStatus;
        ChangedAt = DateTime.Now;
    }
}