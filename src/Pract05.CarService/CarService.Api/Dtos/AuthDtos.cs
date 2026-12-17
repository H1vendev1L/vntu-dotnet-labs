using System.ComponentModel.DataAnnotations;

namespace CarService.Api.Dtos;

public sealed class RegisterDto
{
    [Required(ErrorMessage = "Email є обов'язковим.")]
    [EmailAddress(ErrorMessage = "Некоректний формат email.")]
    [StringLength(200, ErrorMessage = "Email не може перевищувати 200 символів.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль є обов'язковим.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Пароль має містити від 6 до 100 символів.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "ПІБ (fullName) є обов'язковим.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "ПІБ має містити від 2 до 150 символів.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Телефон (phone) є обов'язковим.")]
    [RegularExpression(
        @"^[\d\+\-\(\)\s]{7,25}$",
        ErrorMessage = "Некоректний формат номера телефону.")]
    public string Phone { get; set; } = string.Empty;
}

public sealed class LoginDto
{
    [Required(ErrorMessage = "Email є обов'язковим.")]
    [EmailAddress(ErrorMessage = "Некоректний формат email.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль є обов'язковим.")]
    public string Password { get; set; } = string.Empty;
}

public sealed record AuthResponseDto(
    string AccessToken,
    DateTime ExpiresAtUtc,
    int UserId,
    string Email,
    IReadOnlyList<string> Roles,
    int? ClientId);

public sealed record MeDto(
    int Id,
    string Email,
    IReadOnlyList<string> Roles,
    int? ClientId,
    string? FullName,
    string? Phone);