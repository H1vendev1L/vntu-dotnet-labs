using System.Text;
using Pract04.WebServerMonitoring.Models;
using Pract04.WebServerMonitoring.Services;
using Pract04.WebServerMonitoring.UI;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

LogMonitoringService monitoringService = new();
bool isRunning = true;

while (isRunning)
{
    ConsoleHelper.PrintHeader("МОНІТОРИНГ ВЕБСЕРВЕРІВ — LINQ, ASYNC, JSON (.NET 10)");
    string loadStatus = monitoringService.HasLoadedLogs
        ? $"завантажено {monitoringService.TotalLogsCount} записів"
        : "журнали ще не завантажено";
    Console.WriteLine($"Стан: {loadStatus}");
    Console.WriteLine(new string('-', 60));
    Console.WriteLine("1. Завантажити журнали (одночасно — Task.WhenAll)");
    Console.WriteLine("2. Завантажити журнали (послідовно)");
    Console.WriteLine("3. Статистика по серверах");
    Console.WriteLine("4. Порушення SLA (LINQ query-синтаксис + Join)");
    Console.WriteLine("5. Помилки (ERROR) за ендпоінтом");
    Console.WriteLine("6. Перевірка сервера на дотримання SLA (All)");
    Console.WriteLine("7. Топ-5 найповільніших запитів (бонус)");
    Console.WriteLine("8. Зберегти статистику по серверах у JSON-файл");
    Console.WriteLine("0. Вихід");
    Console.WriteLine(new string('-', 60));

    int choice = ConsoleHelper.ReadIntInRange("Оберіть пункт меню: ", 0, 8);

    switch (choice)
    {
        case 1:
            await HandleLoadAsync(monitoringService, concurrent: true);
            break;
        case 2:
            await HandleLoadAsync(monitoringService, concurrent: false);
            break;
        case 3:
            HandleShowStatistics(monitoringService);
            break;
        case 4:
            HandleShowSlaViolations(monitoringService);
            break;
        case 5:
            HandleShowErrorsByEndpoint(monitoringService);
            break;
        case 6:
            HandleCheckServerSla(monitoringService);
            break;
        case 7:
            HandleShowTopSlowest(monitoringService);
            break;
        case 8:
            await HandleSaveJsonAsync(monitoringService);
            break;
        case 0:
            ConsoleHelper.PrintSuccess("\nРоботу програми завершено. До побачення!");
            isRunning = false;
            break;
    }
}

static async Task HandleLoadAsync(LogMonitoringService service, bool concurrent)
{
    ConsoleHelper.PrintHeader(
        concurrent
            ? "ОДНОЧАСНЕ ЗАВАНТАЖЕННЯ ЖУРНАЛІВ (Task.WhenAll)"
            : "ПОСЛІДОВНЕ ЗАВАНТАЖЕННЯ ЖУРНАЛІВ");

    Console.WriteLine("Завантаження з 4 серверів (таймаут: 5 секунд)...");

    // Бонус: таймаут завантаження через CancellationTokenSource
    using CancellationTokenSource cts = new(TimeSpan.FromSeconds(5));

    try
    {
        LoadResult result = concurrent
            ? await service.LoadLogsConcurrentAsync(cts.Token)
            : await service.LoadLogsSequentialAsync(cts.Token);

        ConsoleHelper.PrintSuccess(
            $"\nГотово! Режим: {result.Mode}\n" +
            $"Серверів опитано : {result.ServersCount}\n" +
            $"Зібрано записів  : {result.TotalEntries}\n" +
            $"Витрачено часу   : {result.Elapsed.TotalMilliseconds:F0} мс");

        if (service.LastConcurrentElapsed is TimeSpan conc && service.LastSequentialElapsed is TimeSpan seq)
        {
            double speedup = conc.TotalMilliseconds > 0
                ? seq.TotalMilliseconds / conc.TotalMilliseconds
                : 0;
            Console.WriteLine(new string('-', 50));
            Console.WriteLine(
                $"Порівняння: одночасно = {conc.TotalMilliseconds:F0} мс | " +
                $"послідовно = {seq.TotalMilliseconds:F0} мс | " +
                $"прискорення ≈ {speedup:F2}x");
        }
    }
    catch (OperationCanceledException)
    {
        ConsoleHelper.PrintError("Час очікування завантаження вичерпано (таймаут).");
    }
}

static bool EnsureLogsLoaded(LogMonitoringService service)
{
    if (!service.HasLoadedLogs)
    {
        ConsoleHelper.PrintWarning("Журнали ще не завантажено. Спочатку виконайте пункт 1 або 2.");
        return false;
    }

    return true;
}

static void HandleShowStatistics(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("СТАТИСТИКА ПО СЕРВЕРАХ");
    List<ServerStatistics> stats = service.GetServerStatistics();

    foreach (ServerStatistics s in stats)
    {
        Console.WriteLine($"\nСервер: {s.Server} | Регіон: {s.Region} | SLA: {s.SlaMs} мс");

        if (s.TotalRequests == 0)
        {
            ConsoleHelper.PrintWarning($"  Статус: {s.Status}");
            continue;
        }

        Console.WriteLine(
            $"  Усього: {s.TotalRequests} (INFO: {s.InfoCount}, WARN: {s.WarnCount}, ERROR: {s.ErrorCount})");
        Console.WriteLine(
            $"  Середній час: {s.AverageResponseMs:F2} мс | Максимальний час: {s.MaxResponseMs} мс");
    }
}

static void HandleShowSlaViolations(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("ПОРУШЕННЯ SLA (Join журналу з довідником)");
    List<SlaViolation> violations = service.GetSlaViolations();

    if (violations.Count == 0)
    {
        ConsoleHelper.PrintSuccess("Порушень SLA не виявлено.");
        return;
    }

    foreach (SlaViolation v in violations)
    {
        Console.WriteLine(
            $"  [{v.Server} | {v.Region}] {v.Time:HH:mm:ss} | {v.Level,-5} | {v.Endpoint,-14} | " +
            $"{v.ResponseMs} мс (ліміт: {v.SlaMs} мс, +{v.ExceededByMs} мс)");
    }
}

static void HandleShowErrorsByEndpoint(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("ПОМИЛКИ (ERROR) ЗА ЕНДПОІНТОМ");
    Console.WriteLine("Приклади ендпоінтів: /api/orders, /api/login, /api/payments");
    string endpoint = ConsoleHelper.ReadNonEmptyString("Введіть ендпоінт: ");

    List<LogEntry> errors = service.GetErrorsByEndpoint(endpoint);

    if (errors.Count == 0)
    {
        ConsoleHelper.PrintWarning($"Записів рівня ERROR для «{endpoint}» не знайдено.");
        return;
    }

    Console.WriteLine($"\nЗнайдено помилок ({errors.Count}) у хронологічному порядку:");
    foreach (LogEntry error in errors)
    {
        Console.WriteLine($"  {error.Time:HH:mm:ss} | {error.Server} | {error.Endpoint} | {error.ResponseMs} мс");
    }
}

static void HandleCheckServerSla(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("ПЕРЕВІРКА СЕРВЕРА НА ДОТРИМАННЯ SLA (All)");
    string available = string.Join(", ", service.GetServers().Select(s => s.Name));
    Console.WriteLine($"Доступні сервери: {available}");

    string serverName = ConsoleHelper.ReadNonEmptyString("Введіть назву сервера: ");
    ServerSlaCheckResult result = service.CheckServerSla(serverName);

    switch (result.Outcome)
    {
        case SlaCheckOutcome.ServerNotFound:
            ConsoleHelper.PrintError($"Сервер «{result.ServerName}» відсутній у довіднику.");
            break;
        case SlaCheckOutcome.NoData:
            ConsoleHelper.PrintWarning($"Сервер {result.ServerName}: немає даних для перевірки.");
            break;
        case SlaCheckOutcome.AllWithinSla:
            ConsoleHelper.PrintSuccess(
                $"Сервер {result.ServerName}: усі запити ({result.CheckedCount}) вклалися в SLA (<= {result.SlaMs} мс).");
            break;
        case SlaCheckOutcome.HasViolations:
            ConsoleHelper.PrintError(
                $"Сервер {result.ServerName}: виявлено порушень SLA — {result.ViolationsCount} із {result.CheckedCount} (ліміт: {result.SlaMs} мс).");
            break;
    }
}

static void HandleShowTopSlowest(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("ТОП-5 НАЙПОВІЛЬНІШИХ ЗАПИТІВ");
    List<LogEntry> top = service.GetTopSlowestRequests(5);

    for (int i = 0; i < top.Count; i++)
    {
        LogEntry e = top[i];
        Console.WriteLine(
            $"  {i + 1}. {e.ResponseMs,3} мс | {e.Server} | {e.Level,-5} | {e.Endpoint,-14} | {e.Time:HH:mm:ss}");
    }
}

static async Task HandleSaveJsonAsync(LogMonitoringService service)
{
    if (!EnsureLogsLoaded(service))
    {
        return;
    }

    ConsoleHelper.PrintHeader("ЗБЕРЕЖЕННЯ СТАТИСТИКИ У JSON");
    string path = ConsoleHelper.ReadStringOrDefault(
        "Шлях до файлу (Enter = server-statistics.json): ",
        "server-statistics.json");

    try
    {
        string savedPath = await service.SaveStatisticsToJsonAsync(path);
        ConsoleHelper.PrintSuccess($"\nСтатистику успішно збережено у файл:\n  {savedPath}");
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
    {
        ConsoleHelper.PrintError($"Не вдалося записати JSON-файл «{path}»: {ex.Message}");
    }
}