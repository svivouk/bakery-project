using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Platform.IdentityServer.Models;
using Platform.IdentityServer.Options;

namespace Platform.IdentityServer.Services;

public sealed class AccountEmails(
    IEmailService email,
    UserManager<ApplicationUser> users,
    IOptions<FrontendOptions> frontend)
{
    private string BaseUrl => frontend.Value.BaseUrl.TrimEnd('/');

    public async Task SendEmailConfirmationAsync(ApplicationUser user, CancellationToken ct = default)
    {
        var token = EncodeToken(await users.GenerateEmailConfirmationTokenAsync(user));
        var link = $"{BaseUrl}/verify-email?userId={Uri.EscapeDataString(user.Id)}&token={token}";

        await email.SendAsync(user.Email!, "Підтвердіть email",
            $"<p>Вітаємо, {user.UserName}!</p><p>Щоб підтвердити email, перейдіть за посиланням: <a href=\"{link}\">{link}</a></p>" +
            $"<p>userId: {user.Id}<br/>token: {token}</p>", ct);
    }

    public async Task SendPasswordResetAsync(ApplicationUser user, CancellationToken ct = default)
    {
        var token = EncodeToken(await users.GeneratePasswordResetTokenAsync(user));
        var link = $"{BaseUrl}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={token}";

        await email.SendAsync(user.Email!, "Скидання пароля",
            $"<p>Щоб задати новий пароль, перейдіть за посиланням: <a href=\"{link}\">{link}</a></p>" +
            $"<p>Якщо ви не робили цього запиту, проігноруйте лист.</p><p>email: {user.Email}<br/>token: {token}</p>", ct);
    }

    public static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static bool TryDecodeToken(string? encoded, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrWhiteSpace(encoded)) return false;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
            return token.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
