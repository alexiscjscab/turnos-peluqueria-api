using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;

namespace BackTurnos.Application.Services;

public sealed class AuthenticationService(ISalonDbContext db, IConfiguration configuration, IPasswordHasher<StaffMember> passwordHasher, TimeProvider timeProvider)
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var staff = await db.Staff.SingleOrDefaultAsync(x => x.Email == email && x.IsActive, cancellationToken);
        if (staff is null || passwordHasher.VerifyHashedPassword(staff, staff.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var expires = timeProvider.GetUtcNow().AddHours(8);
        var issuer = configuration["Jwt:Issuer"] ?? "TurnosPeluqueria";
        var audience = configuration["Jwt:Audience"] ?? "TurnosPeluqueria.Client";
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, staff.Id.ToString()),
            new Claim(ClaimTypes.Name, staff.Name),
            new Claim(ClaimTypes.Role, staff.Role)
        };
        var token = new JwtSecurityToken(issuer, audience, claims, expires: expires.UtcDateTime, signingCredentials: credentials);
        return new(new JwtSecurityTokenHandler().WriteToken(token), expires, staff.Id, staff.Name, staff.Role);
    }
}
