namespace CarService.Api.Helpers;

/// <summary>
/// Нормалізує коди послуг автосервісу перед збереженням та пошуком (наприклад, " en-001 " -> "EN-001").
/// </summary>
public interface IRepairCodeFormatter
{
    string Normalize(string code);
}