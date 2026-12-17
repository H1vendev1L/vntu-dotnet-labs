using CarService.Api.Dtos;
using CarService.DAL.Entities;

namespace CarService.Api.Mapping;

/// <summary>
/// Методи розширення для перетворення між сутностями EF Core та DTO.
/// </summary>
public static class CatalogMappings
{
    public static ServiceCategoryDto ToDto(this ServiceCategory category) =>
        new(category.Id, category.Name, category.Description);

    public static ServiceCategory ToEntity(this SaveServiceCategoryDto dto) =>
        new()
        {
            Name = dto.Name.Trim(),
            Description = NormalizeOptionalText(dto.Description)
        };

    public static void UpdateFrom(this ServiceCategory category, SaveServiceCategoryDto dto)
    {
        category.Name = dto.Name.Trim();
        category.Description = NormalizeOptionalText(dto.Description);
    }

    public static ServiceDto ToDto(this Service service, string? categoryName = null) =>
        new(
            service.Id,
            service.ServiceCategoryId,
            categoryName ?? service.ServiceCategory?.Name ?? string.Empty,
            service.Code,
            service.Name,
            service.Price,
            service.NormHours);

    public static Service ToEntity(this SaveServiceDto dto, string normalizedCode) =>
        new()
        {
            ServiceCategoryId = dto.ServiceCategoryId,
            Code = normalizedCode,
            Name = dto.Name.Trim(),
            Price = dto.Price,
            NormHours = dto.NormHours
        };

    public static void UpdateFrom(this Service service, SaveServiceDto dto, string normalizedCode)
    {
        service.ServiceCategoryId = dto.ServiceCategoryId;
        service.Code = normalizedCode;
        service.Name = dto.Name.Trim();
        service.Price = dto.Price;
        service.NormHours = dto.NormHours;
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}