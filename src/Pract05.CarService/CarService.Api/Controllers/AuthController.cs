using CarService.Api.Auth;
using CarService.Api.Dtos;
using CarService.Api.Exceptions;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly TokenService _tokenService;

    public AuthController(
        AppDbContext db,
        IPasswordHasher<User> passwordHasher,
        TokenService tokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    // POST: /api/auth/register
    [HttpPost("register")]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> Register(
        RegisterDto dto,
        CancellationToken cancellationToken)
    {
        string normalizedEmail = dto.Email.Trim().ToLowerInvariant();

        bool emailExists = await _db.Users
            .AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (emailExists)
        {
            throw new ConflictException($"Користувач з email «{dto.Email.Trim()}» уже зареєстрований.");
        }

        Role customerRole = await _db.Roles
            .FirstOrDefaultAsync(r => r.Name == RoleNames.Customer, cancellationToken)
            ?? throw new InvalidOperationException($"У базі даних відсутня роль '{RoleNames.Customer}'.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        User user = new()
        {
            Email = normalizedEmail
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);
        user.Roles.Add(customerRole);

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        Client client = new()
        {
            UserId = user.Id,
            FullName = dto.FullName.Trim(),
            Phone = dto.Phone.Trim()
        };

        _db.Clients.Add(client);
        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        TokenResult token = _tokenService.CreateAccessToken(user, client.Id);
        AuthResponseDto response = new(
            token.AccessToken,
            token.ExpiresAtUtc,
            user.Id,
            user.Email,
            user.Roles.Select(r => r.Name).ToList(),
            client.Id);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    // POST: /api/auth/login
    [HttpPost("login")]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> Login(
        LoginDto dto,
        CancellationToken cancellationToken)
    {
        string normalizedEmail = dto.Email.Trim().ToLowerInvariant();

        User? user = await _db.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("Невірний email або пароль.");
        }

        PasswordVerificationResult verification = _passwordHasher.VerifyHashedPassword(
            user, user.PasswordHash, dto.Password);

        if (verification == PasswordVerificationResult.Failed)
        {
            throw new UnauthorizedException("Невірний email або пароль.");
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);
            await _db.SaveChangesAsync(cancellationToken);
        }

        int? clientId = await _db.Clients
            .AsNoTracking()
            .Where(c => c.UserId == user.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        TokenResult token = _tokenService.CreateAccessToken(user, clientId);
        return Ok(new AuthResponseDto(
            token.AccessToken,
            token.ExpiresAtUtc,
            user.Id,
            user.Email,
            user.Roles.Select(r => r.Name).ToList(),
            clientId));
    }
}