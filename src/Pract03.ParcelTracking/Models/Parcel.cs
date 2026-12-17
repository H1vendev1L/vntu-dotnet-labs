namespace Pract03.ParcelTracking.Models;

/// <summary>
/// Посилка з номером відстеження, одержувачем, вагою та статусом.
/// </summary>
public class Parcel : IShipment
{
    public string TrackingNumber { get; }
    public string Recipient { get; }
    public decimal WeightKg { get; }
    public ShipmentStatus Status { get; set; }

    public Parcel(
        string trackingNumber,
        string recipient,
        decimal weightKg,
        ShipmentStatus status = ShipmentStatus.Created)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            throw new ArgumentException("Номер посилки не може бути порожнім.", nameof(trackingNumber));
        }

        if (string.IsNullOrWhiteSpace(recipient))
        {
            throw new ArgumentException("Ім'я одержувача не може бути порожнім.", nameof(recipient));
        }

        if (weightKg <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(weightKg),
                weightKg,
                "Вага посилки має бути більшою за 0 кг.");
        }

        TrackingNumber = trackingNumber.Trim().ToUpperInvariant();
        Recipient = recipient.Trim();
        WeightKg = weightKg;
        Status = status;
    }
}