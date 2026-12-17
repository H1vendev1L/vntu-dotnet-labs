namespace CarService.Api.Dtos;

/// <summary>
/// DTO для повернення категорії робіт клієнту.
/// </summary>
public sealed record ServiceCategoryDto(
    int Id,
    string Name,
    string? Description);