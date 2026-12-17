using Pract03.ParcelTracking.Events;
using Pract03.ParcelTracking.Models;

namespace Pract03.ParcelTracking.Services;

/// <summary>
/// Узагальнений сервіс відстеження відправлень, розрахунку тарифу та сповіщення через події.
/// </summary>
public class Tracker<T> where T : IShipment
{
    public const decimal DefaultRatePerKg = 40m;

    private readonly List<T> _items = [];
    private Func<T, decimal>? _tariff;

    /// <summary>
    /// Подія, що виникає при переведенні відправлення на наступний статус.
    /// </summary>
    public event EventHandler<StatusChangedEventArgs<T>>? StatusChanged;

    public int Count => _items.Count;

    /// <summary>
    /// Додає відправлення до трекера (з перевіркою унікальності трек-номера).
    /// </summary>
    public void Add(T item)
    {
        ArgumentNullException.ThrowIfNull(item);

        bool alreadyExists = Find(existing =>
            string.Equals(existing.TrackingNumber, item.TrackingNumber, StringComparison.OrdinalIgnoreCase)) is not null;

        if (alreadyExists)
        {
            throw new InvalidOperationException(
                $"Відправлення з номером {item.TrackingNumber} уже існує в системі.");
        }

        _items.Add(item);
    }

    /// <summary>
    /// Переводить відправлення на наступний статус.
    /// Повертає false, якщо номер не знайдено або статус уже Received.
    /// </summary>
    public bool AdvanceStatus(string trackingNumber)
    {
        if (string.IsNullOrWhiteSpace(trackingNumber))
        {
            return false;
        }

        string normalized = trackingNumber.Trim();
        T? item = Find(x =>
            string.Equals(x.TrackingNumber, normalized, StringComparison.OrdinalIgnoreCase));

        if (item is null || item.Status == ShipmentStatus.Received)
        {
            return false;
        }

        ShipmentStatus oldStatus = item.Status;
        ShipmentStatus nextStatus = (ShipmentStatus)((int)item.Status + 1);
        item.Status = nextStatus;

        OnStatusChanged(new StatusChangedEventArgs<T>(item, oldStatus, nextStatus));
        return true;
    }

    /// <summary>
    /// Розраховує вартість доставки за активним тарифом або стандартною формулою (WeightKg * 40).
    /// </summary>
    public decimal GetCost(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _tariff is not null ? _tariff(item) : item.WeightKg * DefaultRatePerKg;
    }

    /// <summary>
    /// Виконує передану дію для кожного відправлення в трекері.
    /// </summary>
    public void ForEach(Action<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        foreach (T item in _items)
        {
            action(item);
        }
    }

    /// <summary>
    /// Задає правило розрахунку тарифу або скидає його на стандартний (null).
    /// </summary>
    public void SetTariff(Func<T, decimal>? tariff)
    {
        _tariff = tariff;
    }

    /// <summary>
    /// Пошук першого відправлення за предикатом (демонстрація параметра-делегата).
    /// </summary>
    public T? Find(Predicate<T> match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return _items.Find(match);
    }

    /// <summary>
    /// Захищений метод виклику події зміни статусу (за стандартним шаблоном .NET).
    /// </summary>
    protected virtual void OnStatusChanged(StatusChangedEventArgs<T> e)
    {
        StatusChanged?.Invoke(this, e);
    }
}