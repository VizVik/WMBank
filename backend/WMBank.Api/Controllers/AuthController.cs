using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WMBank.Api.DTOs;
using WMBank.Api.Models;
using WMBank.Api.Services;

namespace WMBank.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(IAntiforgery antiforgery, CustomerRegistration registration,
    SignInManager<ApplicationUser> signIn) : ControllerBase
{
    [HttpGet("csrf")]
    public CsrfResponse Csrf() => new(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);

    [HttpPost("register")]
    [EnableRateLimiting("credentials")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        if (User.Identity!.IsAuthenticated) return Forbid();
        var result = await registration.RegisterAsync(request);
        if (result.Succeeded) return StatusCode(StatusCodes.Status201Created);
        if (result.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            return Problem(statusCode: 409, title: "An account already uses this email.");
        return Problem(statusCode: 400, title: "Check your email and password requirements.");
    }

    [HttpPost("login")]
    [EnableRateLimiting("credentials")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (User.Identity!.IsAuthenticated) return Forbid();
        var result = await signIn.PasswordSignInAsync(request.Email.Trim(), request.Password,
            isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
            return Problem(statusCode: 401, title: "Invalid email or password.");
        return NoContent();
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<SessionResponse> Me()
    {
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (role is null) return Forbid();
        return new SessionResponse(User.Identity!.Name!, role);
    }
}
