namespace CarService.Api.Dtos;

public sealed record ServiceListItemDto(
    int Id,
    string Code,
    string Name,
    string CategoryName,
    decimal Price,
    decimal NormHours);