using Backend.DTOs.Auth;
using Backend.Interfaces.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Backend.Services.Auth;
using System.Security.Cryptography;
using System.ComponentModel.DataAnnotations;
using Microsoft.IdentityModel.Tokens;

namespace Backend.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public sealed record GoogleRequest([Required, MaxLength(12000)] string Credential, string? Role, string? CompanyName, string? ExistingPassword);

    [HttpGet("google/config")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult GoogleConfig([FromServices] IConfiguration configuration)
    {
        var clientId = configuration["Authentication:Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId)) return Ok(new { enabled = false });
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        Response.Cookies.Append("googleNonce", nonce, new CookieOptions { HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromMinutes(10), Path = "/api/auth/google" });
        return Ok(new { enabled = true, clientId, nonce });
    }

    [HttpPost("google")]
    public async Task<IActionResult> GoogleSignIn(GoogleRequest request, [FromServices] GoogleIdentityVerifier verifier, CancellationToken cancellationToken)
    {
        var nonce = Request.Cookies["googleNonce"];
        Response.Cookies.Delete("googleNonce", new CookieOptions { Path = "/api/auth/google" });
        if (string.IsNullOrWhiteSpace(nonce)) return BadRequest(new { message = "Google sign-in session expired. Please refresh the page and try again." });
        try
        {
            var identity = await verifier.VerifyAsync(request.Credential, nonce, cancellationToken);
            var result = await _authService.GoogleLoginAsync(identity, request.Role, request.CompanyName, request.ExistingPassword, cancellationToken);
            if (!result.Success) return Unauthorized(result);
            if (!string.IsNullOrWhiteSpace(result.Token)) SetRefreshTokenCookie(result);
            return Ok(result);
        }
        catch (SecurityTokenException) { return Unauthorized(new { message = "Google identity verification failed. Please try again." }); }
        catch (ArgumentException) { return BadRequest(new { message = "Invalid Google sign-in credential." }); }
        catch (InvalidOperationException) { return StatusCode(503, new { message = "Google sign-in is temporarily unavailable." }); }
    }
    public AuthController(
        IAuthService authService)
    {
        _authService = authService;
    }
    [HttpPost("register")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Register(
    RegisterRequestDto request,
    CancellationToken cancellationToken)
    {
        try
        {
            var result = await _authService.RegisterAsync(request, cancellationToken);
            if (!result.Success) return BadRequest(result);
            return Ok(new { requiresOtp = true, result.ChallengeId });
        }
        catch (OtpLimitException)
        {
            return StatusCode(429, new { message = "Wait 60 seconds between codes. Maximum 5 codes every 15 minutes." });
        }
        catch (OtpDeliveryException)
        {
            return StatusCode(503, new { message = "Could not send your code. Check your email address and try again later." });
        }
    }

    [HttpPost("register/verify")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> VerifyRegistration(VerifyRequest request, CancellationToken cancellationToken)
    {
        var result = await _authService.VerifyRegistrationAsync(request.ChallengeId, request.Code, cancellationToken);
        if (!result.Success) return BadRequest(result);
        return Ok(result);
    }
    [HttpPost("login")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Login(
    LoginRequestDto request,
    CancellationToken cancellationToken)
    {
        try
        {
            var result = await _authService.LoginAsync(request, cancellationToken);
            if (!result.Success) return Unauthorized(result);
            return Ok(new { requiresOtp = true, result.ChallengeId });
        }
        catch (OtpLimitException)
        {
            return StatusCode(429, new { message = "Wait 60 seconds between codes. Maximum 5 codes every 15 minutes." });
        }
        catch (OtpDeliveryException)
        {
            return StatusCode(503, new { message = "Could not send the email code. Please try again later." });
        }
    }

    public sealed record VerifyRequest(Guid ChallengeId, [Required, RegularExpression("^[0-9]{6}$")] string Code);

    [HttpPost("login/verify")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> VerifyLogin(VerifyRequest request, CancellationToken cancellationToken)
    {
        var response = await _authService.VerifyLoginAsync(request.ChallengeId, request.Code, cancellationToken);
        if (!response.Success)
            return Unauthorized(response);
        SetRefreshTokenCookie(response);
        return Ok(response);
    }
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
    CancellationToken cancellationToken)
    {
        var token =
            Request.Cookies["refreshToken"]
            ?? string.Empty;
        var response =
            await _authService.RefreshAsync(
                token,
                cancellationToken);
        if (!response.Success)
        {
            Response.Cookies.Delete(
                "refreshToken");
            return Unauthorized(response);
        }
        SetRefreshTokenCookie(response);
        return Ok(response);
    }
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok(new
        {
            Id =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier),
            Name =
            User.FindFirst("Name")?.Value,
            Email =
            User.FindFirstValue(
                ClaimTypes.Email),
            Role =
            User.FindFirstValue(
                ClaimTypes.Role)
        });
    }

    //logout api
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
    CancellationToken cancellationToken)
    {
        await _authService.RevokeRefreshTokenAsync(
            Request.Cookies["refreshToken"]
            ?? string.Empty,
            cancellationToken);
        Response.Cookies.Delete(
            "refreshToken");
        return NoContent();
    }

    // this is a private helper method not an api endpoint and the use of this method is to set the cookie of refresh token
    private void SetRefreshTokenCookie(
        AuthResponseDto response)
    {
        if (string.IsNullOrWhiteSpace(response.RefreshToken)
           ||
           response.RefreshTokenExpiresAt == null)
        {
            return;
        }
        Response.Cookies.Append(
            "refreshToken",
            response.RefreshToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite =
                    SameSiteMode.Strict,
                Expires =
                    response.RefreshTokenExpiresAt,
                Path = "/"
            }
        );
    }
}
