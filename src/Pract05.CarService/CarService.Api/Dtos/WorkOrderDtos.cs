using System.ComponentModel.DataAnnotations;
using CarService.DAL.Entities;

namespace CarService.Api.Dtos;

public sealed record WorkOrderListItemDto(
    int Id,
    string ClientName,
    string CarModel,
    string PlateNumber,
    WorkOrderStatus Status,
    DateTime CreatedAt,
    int LinesCount,
    decimal TotalAmount);

public sealed record WorkOrderLineDto(
    int Id,
    int ServiceId,
    string ServiceCode,
    string ServiceName,
    decimal Price,
    string? Comment);

public sealed record WorkOrderDetailsDto(
    int Id,
    int ClientId,
    string ClientName,
    string CarModel,
    string PlateNumber,
    WorkOrderStatus Status,
    DateTime CreatedAt,
    IReadOnlyList<WorkOrderLineDto> Lines,
    decimal TotalAmount);

public sealed class CreateWorkOrderDto
{
    [Range(1, int.MaxValue, ErrorMessage = "ClientId має бути додатним числом.")]
    public int? ClientId { get; set; }

    [Required(ErrorMessage = "Модель автомобіля є обов'язковою.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Модель автомобіля має містити від 2 до 100 символів.")]
    public string CarModel { get; set; } = string.Empty;

    [Required(ErrorMessage = "Держномер є обов'язковим.")]
    [RegularExpression(
        @"^[A-ZА-ЯІЇЄ]{2}\d{4}[A-ZА-ЯІЇЄ]{2}$",
        ErrorMessage = "Держномер має відповідати шаблону AA1234BB (2 великі літери, 4 цифри, 2 великі літери).")]
    public string PlateNumber { get; set; } = string.Empty;
}

public sealed class AddWorkOrderLineDto
{
    [Range(1, int.MaxValue, ErrorMessage = "ServiceId має бути додатним числом.")]
    public int ServiceId { get; set; }

    [StringLength(500, ErrorMessage = "Коментар не може перевищувати 500 символів.")]
    public string? Comment { get; set; }
}

public sealed class UpdateWorkOrderLineDto
{
    [StringLength(500, ErrorMessage = "Коментар не може перевищувати 500 символів.")]
    public string? Comment { get; set; }
}
