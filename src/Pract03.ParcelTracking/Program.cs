using System.Text;
using Pract03.ParcelTracking.Events;
using Pract03.ParcelTracking.Models;
using Pract03.ParcelTracking.Services;
using Pract03.ParcelTracking.UI;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

Tracker<Parcel> parcelTracker = new();
List<string> statusHistory = [];
string currentTariffName = "стандартний";

// Підписник №1: SMS-сповіщення одержувачу (з кодом отримання і вартістю для статусу Arrived)
parcelTracker.StatusChanged += (_, e) =>
{
    string statusText = FormatStatusUkr(e.NewStatus);

    if (e.NewStatus == ShipmentStatus.Arrived)
    {
        decimal cost = parcelTracker.GetCost(e.Shipment);
        int pickupCode = Random.Shared.Next(1000, 10000);
        ConsoleHelper.PrintSuccess(
            $"SMS для {e.Shipment.Recipient}: посилка {e.Shipment.TrackingNumber} {statusText}. " +
            $"До сплати: {cost:F2} грн, код отримання: {pickupCode}");
    }
    else
    {
        ConsoleHelper.PrintSuccess(
            $"SMS для {e.Shipment.Recipient}: посилка {e.Shipment.TrackingNumber} {statusText}");
    }
};

// Підписник №2: запис кожної зміни статусу в історію сесії
parcelTracker.StatusChanged += (_, e) =>
{
    decimal cost = parcelTracker.GetCost(e.Shipment);
    statusHistory.Add(
        $"[{e.ChangedAt:HH:mm:ss}] {e.Shipment.TrackingNumber} ({e.Shipment.Recipient}): " +
        $"{e.OldStatus} -> {e.NewStatus} | тариф: {currentTariffName}, {cost:F2} грн");
};

// Передзаповнені дані (включно з прикладом UA-1001 із методички)
parcelTracker.Add(new Parcel("UA-1001", "Олена", 2m, ShipmentStatus.Created));
parcelTracker.Add(new Parcel("UA-1002", "Максим", 4.5m, ShipmentStatus.InTransit));
parcelTracker.Add(new Parcel("UA-1003", "Ірина", 1.2m, ShipmentStatus.Arrived));
parcelTracker.Add(new Parcel("UA-1004", "Дмитро", 3m, ShipmentStatus.Received));

bool isRunning = true;

while (isRunning)
{
    ConsoleHelper.PrintHeader("ВІДСТЕЖЕННЯ ПОСИЛОК (.NET 10)");
    Console.WriteLine($"Активний тариф: {currentTariffName}");
    Console.WriteLine(new string('-', 46));
    Console.WriteLine("1. Додати посилку");
    Console.WriteLine("2. Показати посилки");
    Console.WriteLine("3. Оновити статус посилки");
    Console.WriteLine("4. Обрати тариф доставки");
    Console.WriteLine("5. Показати історію статусів");
    Console.WriteLine("6. Демонстрація Tracker<Letter> (другий тип + відписка)");
    Console.WriteLine("0. Вихід");
    Console.WriteLine(new string('-', 46));

    int choice = ConsoleHelper.ReadIntInRange("Оберіть пункт меню: ", 0, 6);

    Action action = choice switch
    {
        1 => () => HandleAddParcel(parcelTracker),
        2 => () => HandleShowParcels(parcelTracker, currentTariffName),
        3 => () => HandleAdvanceStatus(parcelTracker),
        4 => () =>
        {
            currentTariffName = HandleSelectTariff(parcelTracker, currentTariffName);
            HandleShowParcels(parcelTracker, currentTariffName);
        },
        5 => () => HandleShowHistory(statusHistory),
        6 => RunLetterTrackerDemo,
        0 => () =>
        {
            ConsoleHelper.PrintSuccess("\nРоботу програми завершено. До побачення!");
            isRunning = false;
        },
        _ => () => ConsoleHelper.PrintError("Невідомий пункт меню.")
    };

    action.Invoke();
}

static void HandleAddParcel(Tracker<Parcel> tracker)
{
    ConsoleHelper.PrintHeader("ДОДАВАННЯ НОВОЇ ПОСИЛКИ");

    string trackingNumber = ConsoleHelper.ReadNonEmptyString("Номер посилки (наприклад, UA-1005): ");
    string recipient = ConsoleHelper.ReadNonEmptyString("Одержувач: ");
    decimal weightKg = ConsoleHelper.ReadPositiveDecimal("Вага (кг): ");

    try
    {
        Parcel parcel = new(trackingNumber, recipient, weightKg);
        tracker.Add(parcel);
        ConsoleHelper.PrintSuccess(
            $"\nПосилку додано: {parcel.TrackingNumber} ({parcel.Recipient}, {parcel.WeightKg:G} кг, {parcel.Status}).");
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
    {
        ConsoleHelper.PrintError(ex.Message);
    }
}

static void HandleShowParcels(Tracker<Parcel> tracker, string tariffName)
{
    ConsoleHelper.PrintHeader($"ПОСИЛКИ (тариф: {tariffName})");

    if (tracker.Count == 0)
    {
        ConsoleHelper.PrintWarning("Список посилок порожній.");
        return;
    }

    // Демонстрація методу ForEach(Action<T>)
    tracker.ForEach(parcel =>
    {
        decimal cost = tracker.GetCost(parcel);
        Console.WriteLine(
            $"  {parcel.TrackingNumber}: {parcel.Status}, {parcel.WeightKg:G} кг, {cost:F2} грн " +
            $"(одержувач: {parcel.Recipient})");
    });
}

static void HandleAdvanceStatus(Tracker<Parcel> tracker)
{
    ConsoleHelper.PrintHeader("ОНОВЛЕННЯ СТАТУСУ ПОСИЛКИ");

    string trackingNumber = ConsoleHelper.ReadNonEmptyString("Введіть номер посилки: ");
    Parcel? parcel = tracker.Find(p =>
        string.Equals(p.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase));

    if (parcel is null)
    {
        ConsoleHelper.PrintError($"Посилку з номером «{trackingNumber}» не знайдено.");
        return;
    }

    if (parcel.Status == ShipmentStatus.Received)
    {
        ConsoleHelper.PrintWarning(
            $"Посилка {parcel.TrackingNumber} уже отримана (статус: Received). Подальше оновлення неможливе.");
        return;
    }

    bool updated = tracker.AdvanceStatus(trackingNumber);
    if (!updated)
    {
        ConsoleHelper.PrintError("Не вдалося оновити статус посилки.");
    }
}

static string HandleSelectTariff(Tracker<Parcel> tracker, string currentName)
{
    ConsoleHelper.PrintHeader("ВИБІР ТАРИФУ ДОСТАВКИ");
    Console.WriteLine("1. Стандартний (WeightKg * 40 грн) — SetTariff(null)");
    Console.WriteLine("2. Фіксований  (p => 70m)");
    Console.WriteLine("3. Експрес     (p => 100 + p.WeightKg * 60)");
    Console.WriteLine("4. Акційний    (p => p.WeightKg * 40 * 0.8m)");

    int choice = ConsoleHelper.ReadIntInRange("Оберіть тариф (1-4): ", 1, 4);

    switch (choice)
    {
        case 1:
            tracker.SetTariff(null);
            ConsoleHelper.PrintSuccess("Активовано стандартний тариф.");
            return "стандартний";
        case 2:
            tracker.SetTariff(p => 70m);
            ConsoleHelper.PrintSuccess("Активовано фіксований тариф (70 грн).");
            return "фіксований";
        case 3:
            tracker.SetTariff(p => 100m + p.WeightKg * 60m);
            ConsoleHelper.PrintSuccess("Активовано експрес-тариф.");
            return "експрес";
        case 4:
            tracker.SetTariff(p => p.WeightKg * 40m * 0.8m);
            ConsoleHelper.PrintSuccess("Активовано акційний тариф (знижка 20%).");
            return "акційний";
        default:
            return currentName;
    }
}

static void HandleShowHistory(List<string> history)
{
    ConsoleHelper.PrintHeader("ІСТОРІЯ ЗМІН СТАТУСІВ");

    if (history.Count == 0)
    {
        ConsoleHelper.PrintWarning("Історія статусів порожня. Оновіть статус хоча б однієї посилки.");
        return;
    }

    for (int i = 0; i < history.Count; i++)
    {
        Console.WriteLine($"{i + 1,2}. {history[i]}");
    }
}

static void RunLetterTrackerDemo()
{
    ConsoleHelper.PrintHeader("ДЕМОНСТРАЦІЯ Tracker<Letter> (УЗАГАЛЬНЕННЯ + ВІДПИСКА)");

    Tracker<Letter> letterTracker = new();
    letterTracker.SetTariff(letter => letter.IsRegistered ? 45m : 20m);

    EventHandler<StatusChangedEventArgs<Letter>> handler = (_, e) =>
    {
        ConsoleHelper.PrintSuccess(
            $"[Подія листа] {e.Shipment.TrackingNumber} ({e.Shipment.Recipient}): {e.OldStatus} -> {e.NewStatus}");
    };

    letterTracker.StatusChanged += handler;

    letterTracker.Add(new Letter("LT-2001", "Андрій", 0.05m, isRegistered: true));
    letterTracker.Add(new Letter("LT-2002", "Софія", 0.02m, isRegistered: false));

    Console.WriteLine("Зареєстровані листи:");
    letterTracker.ForEach(letter =>
    {
        string typeLabel = letter.IsRegistered ? "рекомендований" : "простий";
        Console.WriteLine(
            $"  {letter.TrackingNumber} ({typeLabel}): {letter.Status}, {letter.WeightKg:G} кг, {letterTracker.GetCost(letter):F2} грн");
    });

    Console.WriteLine("\nОновлення статусу LT-2001 із підписником:");
    letterTracker.AdvanceStatus("LT-2001");

    // Демонстрація відписки (-=)
    letterTracker.StatusChanged -= handler;
    Console.WriteLine("\nПісля відписки (-=) від події оновлюємо LT-2002 (сповіщення не виведеться):");
    letterTracker.AdvanceStatus("LT-2002");

    Letter? updatedLetter = letterTracker.Find(l => l.TrackingNumber == "LT-2002");
    if (updatedLetter is not null)
    {
        Console.WriteLine($"Фактичний статус LT-2002: {updatedLetter.Status}");
    }
}

static string FormatStatusUkr(ShipmentStatus status) => status switch
{
    ShipmentStatus.Created => "створена",
    ShipmentStatus.InTransit => "у дорозі",
    ShipmentStatus.Arrived => "прибула до відділення",
    ShipmentStatus.Received => "отримана",
    _ => status.ToString()
};