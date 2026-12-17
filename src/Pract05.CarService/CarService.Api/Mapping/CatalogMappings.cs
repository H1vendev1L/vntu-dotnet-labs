using CarService.Api.Dtos;
using CarService.DAL.Entities;

namespace CarService.Api.Mapping;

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

    public static ServiceListItemDto ToListItemDto(this Service service) =>
        new(
            service.Id,
            service.Code,
            service.Name,
            service.ServiceCategory?.Name ?? string.Empty,
            service.Price,
            service.NormHours);

    public static ServiceDetailsDto ToDetailsDto(this Service service, string? categoryName = null) =>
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

    public static WorkOrderListItemDto ToListItemDto(this WorkOrder order) =>
        new(
            order.Id,
            order.Client?.FullName ?? string.Empty,
            order.CarModel,
            order.PlateNumber,
            order.Status,
            order.CreatedAt,
            order.Lines.Count,
            order.Lines.Sum(l => l.Price));

    public static WorkOrderLineDto ToDto(this WorkOrderLine line, Service? service = null)
    {
        Service? resolvedService = service ?? line.Service;
        return new WorkOrderLineDto(
            line.Id,
            line.ServiceId,
            resolvedService?.Code ?? string.Empty,
            resolvedService?.Name ?? string.Empty,
            line.Price,
            line.Comment);
    }

    public static WorkOrderDetailsDto ToDetailsDto(this WorkOrder order)
    {
        List<WorkOrderLineDto> lines = order.Lines
            .OrderBy(l => l.Id)
            .Select(l => l.ToDto())
            .ToList();

        return new WorkOrderDetailsDto(
            order.Id,
            order.ClientId,
            order.Client?.FullName ?? string.Empty,
            order.CarModel,
            order.PlateNumber,
            order.Status,
            order.CreatedAt,
            lines,
            lines.Sum(l => l.Price));
    }

    public static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
