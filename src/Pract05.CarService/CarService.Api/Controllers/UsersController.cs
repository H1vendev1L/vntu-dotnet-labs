using CarService.Api.Auth;
using CarService.Api.Dtos;
using CarService.Api.Exceptions;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /api/users
    [HttpGet]
    [ProducesResponseType<List<UserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<List<UserDto>>> GetAll(CancellationToken cancellationToken)
    {
        List<User> users = await _db.Users
            .AsNoTracking()
            .Include(u => u.Roles)
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

        Dictionary<int, Client> clientsByUserId = await _db.Clients
            .AsNoTracking()
            .Where(c => c.UserId != null)
            .ToDictionaryAsync(c => c.UserId!.Value, cancellationToken);

        List<UserDto> result = users.Select(u =>
        {
            clientsByUserId.TryGetValue(u.Id, out Client? client);
            return new UserDto(
                u.Id,
                u.Email,
                u.Roles.Select(r => r.Name).OrderBy(n => n).ToList(),
                client?.Id,
                client?.FullName);
        }).ToList();

        return Ok(result);
    }

    // GET: /api/users/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetById(int id, CancellationToken cancellationToken)
    {
        User user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Користувача з Id = {id} не знайдено.");

        Client? client = await _db.Clients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == id, cancellationToken);

        return Ok(new UserDto(
            user.Id,
            user.Email,
            user.Roles.Select(r => r.Name).OrderBy(n => n).ToList(),
            client?.Id,
            client?.FullName));
    }

    // PUT: /api/users/{id}/roles
    [HttpPut("{id:int}/roles")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> UpdateRoles(
        int id,
        UpdateUserRolesDto dto,
        CancellationToken cancellationToken)
    {
        User user = await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Користувача з Id = {id} не знайдено.");

        List<string> requestedNames = dto.Roles
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requestedNames.Count == 0)
        {
            throw new BadRequestException("Потрібно вказати щонайменше одну роль.");
        }

        List<Role> allRoles = await _db.Roles.ToListAsync(cancellationToken);
        List<Role> matchedRoles = [];

        foreach (string requestedName in requestedNames)
        {
            Role role = allRoles.FirstOrDefault(r =>
                string.Equals(r.Name, requestedName, StringComparison.OrdinalIgnoreCase))
                ?? throw new BadRequestException($"Невідома роль: «{requestedName}».");

            matchedRoles.Add(role);
        }

        // Захист: адміністратор не може зняти роль Admin із самого себе
        int currentUserId = User.GetUserId();
        bool keepsAdmin = matchedRoles.Any(r =>
            string.Equals(r.Name, RoleNames.Admin, StringComparison.OrdinalIgnoreCase));

        if (id == currentUserId && !keepsAdmin)
        {
            throw new ConflictException("Адміністратор не може зняти роль Admin із самого себе.");
        }

        user.Roles.Clear();
        foreach (Role role in matchedRoles)
        {
            user.Roles.Add(role);
        }

        await _db.SaveChangesAsync(cancellationToken);

        Client? client = await _db.Clients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == id, cancellationToken);

        return Ok(new UserDto(
            user.Id,
            user.Email,
            user.Roles.Select(r => r.Name).OrderBy(n => n).ToList(),
            client?.Id,
            client?.FullName));
    }
}