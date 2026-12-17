namespace CarService.Api.Dtos;

public sealed record ServiceDetailsDto(
    int Id,
    int ServiceCategoryId,
    string CategoryName,
    string Code,
    string Name,
    decimal Price,
    decimal NormHours);