using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Platform.IdentityServer.Contracts;
using Platform.IdentityServer.Models;
using Platform.IdentityServer.Services;


namespace Platform.IdentityServer.Controllers;


[Route("auth")]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IRefreshTokenService tokens,
    AccountEmails emails,
    ILogger<AuthController> logger) : ApiControllerBase
{
    private const string RefreshCookie = "refreshToken";
    private const string CookiePath = "/auth";    



    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var user = new ApplicationUser { UserName = request.UserName, Email = request.Email };

        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) return IdentityErrors(created);

        var role = await users.AddToRoleAsync(user, AppRoles.User);
        if (!role.Succeeded)
        {
            logger.LogError("Could not assign role {Role} to {UserId}: {Errors}", AppRoles.User, user.Id,
                string.Join("; ", role.Errors.Select(e => e.Description)));
            await users.DeleteAsync(user);
            return Error(500, "Помилка реєстрації", "Не вдалося призначити роль користувачу.");
        }

        await emails.SendEmailConfirmationAsync(user, ct);

        return StatusCode(StatusCodes.Status201Created,
            new RegisterResponse(user.Id, user.UserName!, user.Email!, EmailConfirmationRequired: true));
    }

    [AllowAnonymous]
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request)
    {
        var user = await users.FindByIdAsync(request.UserId);
        if (user is null || !AccountEmails.TryDecodeToken(request.Token, out var token))
            return Error(400, "Недійсне посилання", "Посилання підтвердження недійсне.");

        if (user.EmailConfirmed) return NoContent();           

        var result = await users.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            return Error(400, "Недійсне посилання", "Токен недійсний або прострочений. Запросіть новий лист.");

        await users.UpdateSecurityStampAsync(user);
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification(EmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is not null && !user.EmailConfirmed)
            await emails.SendEmailConfirmationAsync(user, ct);

        return Accepted();
    }


    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByNameAsync(request.UserNameOrEmail)
                   ?? await users.FindByEmailAsync(request.UserNameOrEmail);

        if (user is null) return Error(401, "Помилка автентифікації", "Невірні облікові дані.");

        var check = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return Error(423, "Обліковий запис заблоковано", "Забагато невдалих спроб. Спробуйте пізніше.");
        if (!check.Succeeded) return Error(401, "Помилка автентифікації", "Невірні облікові дані.");

        if (!user.EmailConfirmed)
            return Error(403, "Email не підтверджено", "Підтвердіть email за посиланням із листа.");

        var pair = await tokens.IssueAsync(user, ClientIp, ct);
        SetRefreshCookie(pair);
        return Ok(ToResponse(pair));
    }

    [AllowAnonymous]
    [HttpPost("refresh-token")]
    public async Task<ActionResult<AuthResponse>> RefreshToken(CancellationToken ct)
    {
        if (!Request.Cookies.TryGetValue(RefreshCookie, out var refreshToken) || string.IsNullOrWhiteSpace(refreshToken))
            return Error(401, "Помилка автентифікації", "Refresh-токен відсутній.");

        var pair = await tokens.RotateAsync(refreshToken, ClientIp, ct);
        if (pair is null)
        {
            DeleteRefreshCookie();
            return Error(401, "Помилка автентифікації", "Refresh-токен недійсний. Увійдіть знову.");
        }

        SetRefreshCookie(pair);
        return Ok(ToResponse(pair));
    }

    [Authorize]
    [HttpPost("revoke-token")]
    public async Task<IActionResult> RevokeToken(RevokeTokenRequest? request, CancellationToken ct)
    {
        var cookieToken = Request.Cookies[RefreshCookie];
        var token = string.IsNullOrWhiteSpace(request?.Token) ? cookieToken : request.Token;
        if (string.IsNullOrWhiteSpace(token))
            return Error(400, "Токен не вказано", "Передайте токен у тілі запиту або використайте cookie.");

        if (!await tokens.RevokeAsync(token, ClientIp, CurrentUserId, ct))
            return Error(404, "Токен не знайдено", "Активного токена цього користувача не знайдено.");

        if (token == cookieToken) DeleteRefreshCookie();
        return NoContent();
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (Request.Cookies.TryGetValue(RefreshCookie, out var refreshToken) && !string.IsNullOrWhiteSpace(refreshToken))
            await tokens.RevokeAsync(refreshToken, ClientIp, CurrentUserId, ct);

        DeleteRefreshCookie();
        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is not null && user.EmailConfirmed)
            await emails.SendPasswordResetAsync(user, ct);

        return Accepted();
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !AccountEmails.TryDecodeToken(request.Token, out var token))
            return Error(400, "Недійсне посилання", "Посилання для скидання пароля недійсне.");

        var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!result.Succeeded) return IdentityErrors(result);

        await tokens.RevokeAllAsync(user.Id, ClientIp, ct);       
        return NoContent();
    }


    [Authorize]
    [HttpPost("change-password")]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = CurrentUserId is null ? null : await users.FindByIdAsync(CurrentUserId);
        if (user is null) return Error(401, "Помилка автентифікації", "Користувача не знайдено.");

        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return IdentityErrors(result);

        await tokens.RevokeAllAsync(user.Id, ClientIp, ct);
        var pair = await tokens.IssueAsync(user, ClientIp, ct);
        SetRefreshCookie(pair);
        return Ok(ToResponse(pair));
    }


    private static AuthResponse ToResponse(TokenPair pair) => new(
        pair.Access.Token, "Bearer", pair.Access.ExpiresAtUtc,
        new UserInfo(pair.User.Id, pair.User.UserName!, pair.User.Email, pair.Roles));

    private static CookieOptions CookieOptions(DateTime? expiresUtc) => new()
    {
        HttpOnly = true,                      
        Secure = true,                        
        SameSite = SameSiteMode.Strict,       
        Path = CookiePath,
        Expires = expiresUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(expiresUtc.Value, DateTimeKind.Utc)),
        IsEssential = true
    };

    private void SetRefreshCookie(TokenPair pair) =>
        Response.Cookies.Append(RefreshCookie, pair.RefreshToken, CookieOptions(pair.RefreshExpiresAtUtc));

    private void DeleteRefreshCookie() =>
        Response.Cookies.Delete(RefreshCookie, CookieOptions(null));
}
