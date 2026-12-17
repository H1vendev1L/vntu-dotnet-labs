namespace Pract03.ParcelTracking.Models;

/// <summary>
/// Спільний інтерфейс для будь-яких відправлень, з якими працює Tracker&lt;T&gt;.
/// </summary>
public interface IShipment
{
    string TrackingNumber { get; }
    decimal WeightKg { get; }
    ShipmentStatus Status { get; set; }
}