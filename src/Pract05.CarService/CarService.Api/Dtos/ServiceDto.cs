namespace CarService.Api.Dtos;

/// <summary>
/// DTO для повернення послуги автосервісу клієнту.
/// </summary>
public sealed record ServiceDto(
    int Id,
    int ServiceCategoryId,
    string CategoryName,
    string Code,
    string Name,
    decimal Price,
    decimal NormHours);