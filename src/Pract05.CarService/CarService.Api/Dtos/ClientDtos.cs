namespace CarService.Api.Dtos;

public sealed record ClientDto(
    int Id,
    int? UserId,
    string FullName,
    string Phone);