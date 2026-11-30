using Duende.IdentityServer.Services;
using IdentityServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityServer.Pages.Account.Logout;

[AllowAnonymous]
public class IndexModel(
    IIdentityServerInteractionService interaction,
    SignInManager<ApplicationUser> signInManager) : PageModel
{
    [BindProperty] public string? LogoutId { get; set; }

    public async Task<IActionResult> OnGet(string? logoutId)
    {
        LogoutId = logoutId;

        // Не автентифікований користувач: виходити нема з чого.
        if (User.Identity?.IsAuthenticated != true) return await OnPost();

        // Клієнт може вимагати вийти без підтвердження.
        var context = await interaction.GetLogoutContextAsync(logoutId, HttpContext.RequestAborted);
        if (context is { ShowSignoutPrompt: false }) return await OnPost();

        return Page();
    }

    public async Task<IActionResult> OnPost()
    {
        // logoutId потрібен, щоб після виходу знати, куди повернути користувача (post_logout_redirect_uri).
        LogoutId ??= await interaction.CreateLogoutContextAsync(HttpContext.RequestAborted);

        if (User.Identity?.IsAuthenticated == true)
            await signInManager.SignOutAsync();

        return RedirectToPage("/Account/Logout/LoggedOut", new { logoutId = LogoutId });
    }
}
