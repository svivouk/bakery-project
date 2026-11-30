using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityServer.Pages.Home.Error;

[AllowAnonymous]
public class IndexModel(IIdentityServerInteractionService interaction, IWebHostEnvironment environment) : PageModel
{
    public string? Error { get; private set; }
    public string? Description { get; private set; }

    public async Task OnGet(string? errorId)
    {
        var message = await interaction.GetErrorContextAsync(errorId, HttpContext.RequestAborted);
        Error = message?.Error ?? "Помилка";

        // Технічні подробиці показуємо лише в Development.
        if (environment.IsDevelopment()) Description = message?.ErrorDescription;
    }
}
