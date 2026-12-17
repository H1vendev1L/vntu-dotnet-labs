namespace Pract03.ParcelTracking.Models;

/// <summary>
/// Статуси життєвого циклу відправлення.
/// </summary>
public enum ShipmentStatus
{
    Created,
    InTransit,
    Arrived,
    Received
}