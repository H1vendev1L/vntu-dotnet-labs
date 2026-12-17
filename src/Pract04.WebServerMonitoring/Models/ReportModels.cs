namespace Pract04.WebServerMonitoring.Models;

/// <summary>
/// Результат агрегації статистики по одному серверу.
/// </summary>
public record ServerStatistics(
    string Server,
    string Region,
    int SlaMs,
    int TotalRequests,
    int InfoCount,
    int WarnCount,
    int ErrorCount,
    double? AverageResponseMs,
    int? MaxResponseMs,
    string Status);

/// <summary>
/// Запит, час відповіді якого перевищує SLA свого сервера.
/// </summary>
public record SlaViolation(
    string Server,
    string Region,
    DateTime Time,
    string Level,
    string Endpoint,
    int ResponseMs,
    int SlaMs,
    int ExceededByMs);

/// <summary>
/// Результат перевірки дотримання SLA конкретним сервером.
/// </summary>
public enum SlaCheckOutcome
{
    ServerNotFound,
    NoData,
    AllWithinSla,
    HasViolations
}

/// <summary>
/// Підсумок перевірки сервера через All.
/// </summary>
public record ServerSlaCheckResult(
    string ServerName,
    SlaCheckOutcome Outcome,
    int CheckedCount,
    int ViolationsCount,
    int? SlaMs);

/// <summary>
/// Метрики виконаного завантаження журналів.
/// </summary>
public record LoadResult(
    string Mode,
    int ServersCount,
    int TotalEntries,
    TimeSpan Elapsed);

/// <summary>
/// Структура JSON-файлу звіту зі статистикою.
/// </summary>
public record StatisticsReportFile(
    DateTime GeneratedAt,
    int TotalServers,
    int TotalLogEntries,
    IReadOnlyList<ServerStatistics> Servers);