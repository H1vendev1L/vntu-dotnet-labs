namespace Pract04.WebServerMonitoring.Models;

/// <summary>
/// Запис журналу вебсервера.
/// </summary>
public record LogEntry(
    string Server,
    DateTime Time,
    string Level,
    string Endpoint,
    int ResponseMs);

/// <summary>
/// Довідникова інформація про сервер і допустимий час відповіді за SLA.
/// </summary>
public record ServerInfo(
    string Name,
    string Region,
    int SlaMs);