using System.Security.Claims;
using CarService.DAL.Entities;

namespace CarService.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal)
    {
        string? raw = principal.FindFirstValue(AppClaims.UserId);
        return int.TryParse(raw, out int userId)
            ? userId
            : throw new InvalidOperationException("У токені відсутній коректний claim sub.");
    }

    public static string? GetEmail(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(AppClaims.Email);

    public static int? GetClientId(this ClaimsPrincipal principal)
    {
        string? raw = principal.FindFirstValue(AppClaims.ClientId);
        return int.TryParse(raw, out int clientId) ? clientId : null;
    }

    public static IReadOnlyList<string> GetRoles(this ClaimsPrincipal principal) =>
        principal.FindAll(AppClaims.Role).Select(c => c.Value).ToList();

    public static bool IsStaffOrAdmin(this ClaimsPrincipal principal) =>
        principal.IsInRole(RoleNames.Staff) || principal.IsInRole(RoleNames.Admin);

    public static bool IsAdmin(this ClaimsPrincipal principal) =>
        principal.IsInRole(RoleNames.Admin);
}