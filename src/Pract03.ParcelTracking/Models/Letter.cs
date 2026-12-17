namespace Pract03.ParcelTracking.Models;

/// <summary>
/// Лист (другий тип відправлення для демонстрації узагальненого Tracker&lt;Letter&gt;).
/// </summary>
public class Letter : IShipment
{
    public string TrackingNumber { get; }
    public string Recipient { get; }
    public decimal WeightKg { get; }
    public bool IsRegistered { get; }
    public ShipmentStatus Status { get; set; }

    public Letter(
        string trackingNumber,
        string recipient,
        decimal weightKg,
        bool isRegistered = false,
        ShipmentStatus status = ShipmentStatus.Created)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            throw new ArgumentException("Номер листа не може бути порожнім.", nameof(trackingNumber));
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
                "Вага листа має бути більшою за 0 кг.");
        }

        TrackingNumber = trackingNumber.Trim().ToUpperInvariant();
        Recipient = recipient.Trim();
        WeightKg = weightKg;
        IsRegistered = isRegistered;
        Status = status;
    }
}