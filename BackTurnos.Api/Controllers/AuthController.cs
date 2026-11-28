using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using BackTurnos.Application.Contracts;
using BackTurnos.Application.Domain;
using BackTurnos.Application.Services;

namespace BackTurnos.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthenticationService authenticationService) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var response = await authenticationService.LoginAsync(request, cancellationToken);
        return response is null ? Unauthorized(new { error = "Email o contraseña incorrectos." }) : Ok(response);
    }
}
