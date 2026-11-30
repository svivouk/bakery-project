using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityServer.Pages.Account.Logout;

[AllowAnonymous]
public class LoggedOutModel(IIdentityServerInteractionService interaction) : PageModel
{
    public string? PostLogoutRedirectUri { get; private set; }
    public string? ClientName { get; private set; }
    public string? SignOutIframeUrl { get; private set; }

    public async Task OnGet(string? logoutId)
    {
        var logout = await interaction.GetLogoutContextAsync(logoutId, HttpContext.RequestAborted);
        PostLogoutRedirectUri = logout?.PostLogoutRedirectUri;
        ClientName = string.IsNullOrEmpty(logout?.ClientName) ? logout?.ClientId : logout?.ClientName;
        SignOutIframeUrl = logout?.SignOutIFrameUrl;     // front-channel вихід в інших застосунках
    }
}
