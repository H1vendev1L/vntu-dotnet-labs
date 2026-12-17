using System.ComponentModel.DataAnnotations;

namespace CarService.Api.Dtos;

public sealed class SaveServiceDto
{
    [Range(1, int.MaxValue, ErrorMessage = "ServiceCategoryId має бути додатним числом.")]
    public int ServiceCategoryId { get; set; }

    [Required(ErrorMessage = "Код послуги є обов'язковим.")]
    [RegularExpression(
        @"^[A-Z]{2}-\d{3}$",
        ErrorMessage = "Код послуги має відповідати формату XX-000 (2 великі латинські літери, дефіс, 3 цифри).")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Назва послуги є обов'язковою.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Назва послуги має містити від 2 до 150 символів.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 1_000_000, ErrorMessage = "Ціна має бути більшою за 0 (до 1 000 000).")]
    public decimal Price { get; set; }

    [Range(0.1, 40, ErrorMessage = "Кількість нормогодин має бути в межах від 0.1 до 40.")]
    public decimal NormHours { get; set; }
}