using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CarService.DAL.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CarService.Api.Auth;

public sealed record TokenResult(string AccessToken, DateTime ExpiresAtUtc);

public sealed class TokenService
{
    private readonly JwtOptions _options;
    private readonly SigningCredentials _signingCredentials;

    public TokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(_options.Key));
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public TokenResult CreateAccessToken(User user, int? clientId)
    {
        DateTime now = DateTime.UtcNow;
        DateTime expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        List<Claim> claims =
        [
            new(AppClaims.UserId, user.Id.ToString()),
            new(AppClaims.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        ];

        foreach (Role role in user.Roles)
        {
            claims.Add(new Claim(AppClaims.Role, role.Name));
        }

        if (clientId.HasValue)
        {
            claims.Add(new Claim(AppClaims.ClientId, clientId.Value.ToString()));
        }

        JwtSecurityToken token = new(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: _signingCredentials);

        return new TokenResult(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}