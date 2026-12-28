using GuessTheCharacter.Api.Security;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GuessTheCharacter.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly AuthCookieManager _cookieManager;

    public AuthController(AuthService authService, AuthCookieManager cookieManager)
    {
        _authService = authService;
        _cookieManager = cookieManager;
    }

    [HttpGet("csrf")]
    public IActionResult GetCsrfToken()
    {
        string existing = Request.Cookies[AuthCookieNames.CsrfToken] ?? string.Empty;
        string token = _cookieManager.EnsureCsrfCookie(Response, existing);
        return Ok(new { csrfToken = token });
    }

    [HttpPost("request-otp")]
    public async Task<IActionResult> RequestOtp(
        [FromBody] RequestOtpBody body,
        CancellationToken cancellationToken)
    {
        string clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        await _authService.RequestOtpAsync(new RequestOtpCommand(body.Email, clientIp), cancellationToken);
        return Ok(new { message = "If the email address is valid, a 6-digit login code has been sent." });
    }

    [HttpPost("verify-otp")]
    public async Task<IActionResult> VerifyOtp(
        [FromBody] VerifyOtpBody body,
        CancellationToken cancellationToken)
    {
        IssuedSessionTokens issued = await _authService.VerifyOtpAsync(
            new VerifyOtpCommand(body.Email, body.Code, body.RemainSignedIn),
            cancellationToken);

        string csrfToken = _cookieManager.SetSessionCookies(Response, issued);
        return Ok(new AuthSessionResponse(issued.User, csrfToken, issued.AccessTokenExpiresAtUtc));
    }

    [HttpPost("guest")]
    public async Task<IActionResult> StartGuest(CancellationToken cancellationToken)
    {
        IssuedSessionTokens issued = await _authService.StartGuestSessionAsync(cancellationToken);
        string csrfToken = _cookieManager.SetSessionCookies(Response, issued);
        return Ok(new AuthSessionResponse(issued.User, csrfToken, issued.AccessTokenExpiresAtUtc));
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        string? refreshToken = Request.Cookies[AuthCookieNames.RefreshToken];
        IssuedSessionTokens rotated = await _authService.RefreshAsync(refreshToken, cancellationToken);
        string csrfToken = _cookieManager.SetSessionCookies(Response, rotated);
        return Ok(new AuthSessionResponse(rotated.User, csrfToken, rotated.AccessTokenExpiresAtUtc));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        string? refreshToken = Request.Cookies[AuthCookieNames.RefreshToken];
        await _authService.LogoutAsync(refreshToken, cancellationToken);
        _cookieManager.ClearSessionCookies(Response);
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        AuthenticatedUserDto user = await _authService.GetCurrentUserAsync(userId, cancellationToken);
        string csrfToken = _cookieManager.EnsureCsrfCookie(Response, Request.Cookies[AuthCookieNames.CsrfToken]);
        return Ok(new { user, csrfToken });
    }

    [Authorize]
    [HttpPut("username")]
    public async Task<IActionResult> UpdateUsername(
        [FromBody] UpdateUsernameBody body,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        AuthenticatedUserDto updated = await _authService.UpdateUsernameAsync(
            userId,
            new UpdateUsernameCommand(body.Username),
            cancellationToken);
        return Ok(new { user = updated });
    }

    public sealed record RequestOtpBody(string Email);
    public sealed record VerifyOtpBody(string Email, string Code, bool RemainSignedIn);
    public sealed record UpdateUsernameBody(string Username);
    public sealed record AuthSessionResponse(
        AuthenticatedUserDto User,
        string CsrfToken,
        DateTimeOffset AccessTokenExpiresAtUtc);
}
