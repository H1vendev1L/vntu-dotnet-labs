using System.ComponentModel.DataAnnotations;
using CarService.DAL.Entities;

namespace CarService.Api.Common;

public class PageQuery
{
    [Range(1, int.MaxValue, ErrorMessage = "Номер сторінки має бути не меншим за 1.")]
    public int Page { get; set; } = 1;

    [Range(1, 100, ErrorMessage = "Розмір сторінки має бути в межах від 1 до 100.")]
    public int PageSize { get; set; } = 10;
}

public sealed class ServiceQuery : PageQuery
{
    public int? CategoryId { get; set; }

    [StringLength(100, ErrorMessage = "Пошуковий запит не може перевищувати 100 символів.")]
    public string? Search { get; set; }

    /// <summary>
    /// Допустимі значення: price, normHours (за замовчуванням — сортування за кодом).
    /// </summary>
    public string? SortBy { get; set; }

    public bool SortDesc { get; set; }
}

public sealed class WorkOrderQuery : PageQuery
{
    public WorkOrderStatus? Status { get; set; }

    [StringLength(20, ErrorMessage = "Держномер для фільтра не може перевищувати 20 символів.")]
    public string? PlateNumber { get; set; }

    /// <summary>
    /// Сортування за CreatedAt: true — спочатку найновіші (за замовчуванням).
    /// </summary>
    public bool SortDesc { get; set; } = true;
}