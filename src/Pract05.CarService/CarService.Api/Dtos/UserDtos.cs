using System.ComponentModel.DataAnnotations;

namespace CarService.Api.Dtos;

public sealed record UserDto(
    int Id,
    string Email,
    IReadOnlyList<string> Roles,
    int? ClientId,
    string? ClientName);

public sealed class UpdateUserRolesDto
{
    [Required(ErrorMessage = "Список ролей є обов'язковим.")]
    [MinLength(1, ErrorMessage = "Користувач має мати щонайменше одну роль.")]
    public List<string> Roles { get; set; } = [];
}