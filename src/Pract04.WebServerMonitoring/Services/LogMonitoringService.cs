using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using Pract04.WebServerMonitoring.Models;

namespace Pract04.WebServerMonitoring.Services;

/// <summary>
/// Сервіс асинхронного збору, LINQ-аналізу журналів вебсерверів та експорту статистики.
/// </summary>
public sealed class LogMonitoringService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // Конфігурація асинхронних джерел: назва сервера та штучна затримка мережі (мс)
    private static readonly (string Name, int DelayMs)[] ServerSources =
    [
        ("web-01", 800),
        ("web-02", 1200),
        ("web-03", 600),
        ("web-04", 500)
    ];

    // Друга колекція (довідник серверів) для Join та статистики
    private readonly List<ServerInfo> _servers =
    [
        new("web-01", "eu-central", 250),
        new("web-02", "eu-west", 300),
        new("web-03", "us-east", 400),
        new("web-04", "eu-north (резерв)", 250)
    ];

    private readonly List<LogEntry> _logs = [];

    public bool HasLoadedLogs { get; private set; }
    public int TotalLogsCount => _logs.Count;
    public TimeSpan? LastConcurrentElapsed { get; private set; }
    public TimeSpan? LastSequentialElapsed { get; private set; }

    public IReadOnlyList<ServerInfo> GetServers() => _servers;

    /// <summary>
    /// Імітує асинхронне завантаження журналу конкретного сервера із затримкою.
    /// </summary>
    public async Task<List<LogEntry>> LoadLogsAsync(
        string server,
        int delayMs,
        CancellationToken cancellationToken = default)
    {
        await Task.Delay(delayMs, cancellationToken);

        DateTime now = DateTime.Now;

        // web-01: 9 записів (є порушення SLA та ERROR)
        // web-02: 8 записів (є порушення SLA та ERROR)
        // web-03: 7 записів (усі в межах SLA 400 мс — для перевірки true в All)
        // web-04: порожній журнал (резервний сервер без запитів — граничний випадок)
        return server switch
        {
            "web-01" =>
            [
                new(server, now.AddMinutes(-42), "INFO",  "/api/products", 110),
                new(server, now.AddMinutes(-37), "ERROR", "/api/orders",   420),
                new(server, now.AddMinutes(-31), "INFO",  "/api/login",    95),
                new(server, now.AddMinutes(-26), "WARN",  "/api/orders",   285),
                new(server, now.AddMinutes(-20), "INFO",  "/api/products", 140),
                new(server, now.AddMinutes(-15), "ERROR", "/api/login",    310),
                new(server, now.AddMinutes(-11), "INFO",  "/api/users",    85),
                new(server, now.AddMinutes(-6),  "WARN",  "/api/products", 240),
                new(server, now.AddMinutes(-2),  "INFO",  "/api/orders",   190)
            ],
            "web-02" =>
            [
                new(server, now.AddMinutes(-48), "INFO",  "/api/products", 130),
                new(server, now.AddMinutes(-40), "WARN",  "/api/products", 360),
                new(server, now.AddMinutes(-33), "ERROR", "/api/orders",   540),
                new(server, now.AddMinutes(-27), "INFO",  "/api/login",    115),
                new(server, now.AddMinutes(-19), "INFO",  "/api/payments", 220),
                new(server, now.AddMinutes(-13), "ERROR", "/api/payments", 390),
                new(server, now.AddMinutes(-8),  "INFO",  "/api/users",    105),
                new(server, now.AddMinutes(-3),  "WARN",  "/api/orders",   295)
            ],
            "web-03" =>
            [
                new(server, now.AddMinutes(-45), "INFO",  "/api/products", 150),
                new(server, now.AddMinutes(-38), "INFO",  "/api/orders",   210),
                new(server, now.AddMinutes(-29), "ERROR", "/api/login",    140),
                new(server, now.AddMinutes(-22), "INFO",  "/api/users",    120),
                new(server, now.AddMinutes(-14), "WARN",  "/api/orders",   320),
                new(server, now.AddMinutes(-7),  "INFO",  "/api/products", 175),
                new(server, now.AddMinutes(-1),  "INFO",  "/api/login",    100)
            ],
            "web-04" => [],
            _ => []
        };
    }

    /// <summary>
    /// Одночасне завантаження журналів усіх серверів через Task.WhenAll.
    /// </summary>
    public async Task<LoadResult> LoadLogsConcurrentAsync(CancellationToken cancellationToken = default)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        List<Task<List<LogEntry>>> tasks = [];

        foreach (var (name, delayMs) in ServerSources)
        {
            tasks.Add(LoadLogsAsync(name, delayMs, cancellationToken));
        }

        List<LogEntry>[] results = await Task.WhenAll(tasks);
        stopwatch.Stop();

        _logs.Clear();
        foreach (List<LogEntry> batch in results)
        {
            _logs.AddRange(batch);
        }

        HasLoadedLogs = true;
        LastConcurrentElapsed = stopwatch.Elapsed;
        return new LoadResult("Одночасне (Task.WhenAll)", ServerSources.Length, _logs.Count, stopwatch.Elapsed);
    }

    /// <summary>
    /// Послідовне завантаження журналів серверів один за одним.
    /// </summary>
    public async Task<LoadResult> LoadLogsSequentialAsync(CancellationToken cancellationToken = default)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        List<LogEntry> collected = [];

        foreach (var (name, delayMs) in ServerSources)
        {
            List<LogEntry> batch = await LoadLogsAsync(name, delayMs, cancellationToken);
            collected.AddRange(batch);
        }

        stopwatch.Stop();

        _logs.Clear();
        _logs.AddRange(collected);

        HasLoadedLogs = true;
        LastSequentialElapsed = stopwatch.Elapsed;
        return new LoadResult("Послідовне (await у циклі)", ServerSources.Length, _logs.Count, stopwatch.Elapsed);
    }

    /// <summary>
    /// LINQ №1: статистика по всіх серверах із довідника (включно з порожнім web-04).
    /// </summary>
    public List<ServerStatistics> GetServerStatistics()
    {
        return _servers
            .GroupJoin(
                _logs,
                server => server.Name,
                log => log.Server,
                (server, serverLogs) =>
                {
                    List<LogEntry> entries = serverLogs.ToList();

                    // Граничний випадок: не викликаємо Average/Max на порожній послідовності
                    if (entries.Count == 0)
                    {
                        return new ServerStatistics(
                            Server: server.Name,
                            Region: server.Region,
                            SlaMs: server.SlaMs,
                            TotalRequests: 0,
                            InfoCount: 0,
                            WarnCount: 0,
                            ErrorCount: 0,
                            AverageResponseMs: null,
                            MaxResponseMs: null,
                            Status: "немає запитів");
                    }

                    return new ServerStatistics(
                        Server: server.Name,
                        Region: server.Region,
                        SlaMs: server.SlaMs,
                        TotalRequests: entries.Count,
                        InfoCount: entries.Count(e => e.Level == "INFO"),
                        WarnCount: entries.Count(e => e.Level == "WARN"),
                        ErrorCount: entries.Count(e => e.Level == "ERROR"),
                        AverageResponseMs: Math.Round(entries.Average(e => e.ResponseMs), 2),
                        MaxResponseMs: entries.Max(e => e.ResponseMs),
                        Status: "активний");
                })
            .ToList();
    }

    /// <summary>
    /// LINQ №2 (query-синтаксис із Join): запити, що перевищили SlaMs свого сервера.
    /// </summary>
    public List<SlaViolation> GetSlaViolations()
    {
        var query =
            from log in _logs
            join server in _servers on log.Server equals server.Name
            where log.ResponseMs > server.SlaMs
            orderby log.Server ascending, log.ResponseMs descending
            select new SlaViolation(
                Server: log.Server,
                Region: server.Region,
                Time: log.Time,
                Level: log.Level,
                Endpoint: log.Endpoint,
                ResponseMs: log.ResponseMs,
                SlaMs: server.SlaMs,
                ExceededByMs: log.ResponseMs - server.SlaMs);

        return query.ToList();
    }

    /// <summary>
    /// LINQ №3: записи рівня ERROR для заданого ендпоінта в хронологічному порядку.
    /// </summary>
    public List<LogEntry> GetErrorsByEndpoint(string endpoint)
    {
        string normalized = endpoint.Trim();

        return _logs
            .Where(log =>
                string.Equals(log.Level, "ERROR", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(log.Endpoint, normalized, StringComparison.OrdinalIgnoreCase))
            .OrderBy(log => log.Time)
            .ToList();
    }

    /// <summary>
    /// LINQ №4: перевірка через All, чи всі запити сервера вклалися в його SLA.
    /// </summary>
    public ServerSlaCheckResult CheckServerSla(string serverName)
    {
        string normalized = serverName.Trim();
        ServerInfo? server = _servers.FirstOrDefault(s =>
            string.Equals(s.Name, normalized, StringComparison.OrdinalIgnoreCase));

        if (server is null)
        {
            return new ServerSlaCheckResult(normalized, SlaCheckOutcome.ServerNotFound, 0, 0, null);
        }

        List<LogEntry> serverLogs = _logs
            .Where(log => string.Equals(log.Server, server.Name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Обов'язкова перевірка порожнього журналу: All() на порожній колекції повертає true!
        if (serverLogs.Count == 0)
        {
            return new ServerSlaCheckResult(server.Name, SlaCheckOutcome.NoData, 0, 0, server.SlaMs);
        }

        bool allWithinSla = serverLogs.All(log => log.ResponseMs <= server.SlaMs);
        int violationsCount = serverLogs.Count(log => log.ResponseMs > server.SlaMs);

        return new ServerSlaCheckResult(
            server.Name,
            allWithinSla ? SlaCheckOutcome.AllWithinSla : SlaCheckOutcome.HasViolations,
            serverLogs.Count,
            violationsCount,
            server.SlaMs);
    }

    /// <summary>
    /// Бонусний запит LINQ: топ-N найповільніших запитів (OrderByDescending + Take).
    /// </summary>
    public List<LogEntry> GetTopSlowestRequests(int count = 5)
    {
        return _logs
            .OrderByDescending(log => log.ResponseMs)
            .Take(count)
            .ToList();
    }

    /// <summary>
    /// Асинхронно зберігає зведену статистику по серверах у JSON-файл.
    /// </summary>
    public async Task<string> SaveStatisticsToJsonAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        List<ServerStatistics> stats = GetServerStatistics();
        StatisticsReportFile report = new(
            GeneratedAt: DateTime.Now,
            TotalServers: stats.Count,
            TotalLogEntries: _logs.Count,
            Servers: stats);

        string fullPath = Path.GetFullPath(filePath);

        await using FileStream stream = new(
            fullPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            useAsync: true);

        await JsonSerializer.SerializeAsync(stream, report, JsonOptions, cancellationToken);
        return fullPath;
    }
}