using System.ComponentModel.DataAnnotations;

namespace CarService.Api.Dtos;

/// <summary>
/// DTO для створення та оновлення категорії робіт.
/// </summary>
public sealed class SaveServiceCategoryDto
{
    [Required(ErrorMessage = "Назва категорії є обов'язковою.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Назва категорії має містити від 2 до 100 символів.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Опис категорії не може перевищувати 500 символів.")]
    public string? Description { get; set; }
}