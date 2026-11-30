using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityServer.Pages.Consent;

public class ConsentInput
{
    public string? Button { get; set; }
    public List<string> ScopesConsented { get; set; } = [];
    public bool RememberConsent { get; set; } = true;
    public string? ReturnUrl { get; set; }
}

public record ScopeViewModel(string Value, string DisplayName, string? Description, bool Emphasize, bool Required, bool Checked);

/// <summary>Сторінка згоди: користувач вирішує, які дані й API дозволити застосунку (Authorization Code Flow).</summary>
[Authorize]
public class IndexModel(IIdentityServerInteractionService interaction) : PageModel
{
    [BindProperty] public ConsentInput Input { get; set; } = new();

    public string? ClientName { get; private set; }
    public string? ClientUrl { get; private set; }
    public bool AllowRememberConsent { get; private set; }
    public List<ScopeViewModel> IdentityScopes { get; private set; } = [];
    public List<ScopeViewModel> ApiScopes { get; private set; } = [];

    public async Task<IActionResult> OnGet(string? returnUrl)
    {
        var request = await interaction.GetAuthorizationContextAsync(returnUrl, HttpContext.RequestAborted);
        if (request is null) return RedirectToPage("/Home/Error/Index");

        Input.ReturnUrl = returnUrl;
        Build(request, Input.ScopesConsented);
        return Page();
    }

    public async Task<IActionResult> OnPost()
    {
        var request = await interaction.GetAuthorizationContextAsync(Input.ReturnUrl, HttpContext.RequestAborted);
        if (request is null) return RedirectToPage("/Home/Error/Index");

        ConsentResponse? response = null;

        if (Input.Button == "no")
        {
            response = new ConsentResponse { Error = InteractionError.AccessDenied };
        }
        else if (Input.Button == "yes")
        {
            // Обов'язкові scopes додаємо завжди: їх неможливо зняти у формі.
            var required = RequiredScopes(request);
            var granted = Input.ScopesConsented.Union(required).Distinct().ToArray();

            if (granted.Length == 0)
            {
                ModelState.AddModelError(string.Empty, "Виберіть хоча б одну область доступу.");
            }
            else
            {
                response = new ConsentResponse
                {
                    RememberConsent = request.Client.AllowRememberConsent && Input.RememberConsent,
                    ScopesValuesConsented = granted
                };
            }
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Невідома дія.");
        }

        if (response is not null)
        {
            await interaction.GrantConsentAsync(request, response, HttpContext.RequestAborted);
            return Redirect(Input.ReturnUrl!);         // IdentityServer продовжує авторизацію і повертає код клієнту
        }

        Build(request, Input.ScopesConsented);
        return Page();
    }

    private static IEnumerable<string> RequiredScopes(AuthorizationRequest request) =>
        request.ValidatedResources.Resources.IdentityResources.Where(r => r.Required).Select(r => r.Name)
            .Concat(request.ValidatedResources.Resources.ApiScopes.Where(s => s.Required).Select(s => s.Name));

    private void Build(AuthorizationRequest request, ICollection<string> selected)
    {
        ClientName = request.Client.ClientName ?? request.Client.ClientId;
        ClientUrl = request.Client.ClientUri;
        AllowRememberConsent = request.Client.AllowRememberConsent;

        var resources = request.ValidatedResources.Resources;
        bool IsChecked(string name, bool required) => required || selected.Count == 0 || selected.Contains(name);

        IdentityScopes = resources.IdentityResources
            .Select(r => new ScopeViewModel(r.Name, r.DisplayName ?? r.Name, r.Description, r.Emphasize, r.Required, IsChecked(r.Name, r.Required)))
            .ToList();

        ApiScopes = resources.ApiScopes
            .Select(s => new ScopeViewModel(s.Name, s.DisplayName ?? s.Name, s.Description, s.Emphasize, s.Required, IsChecked(s.Name, s.Required)))
            .ToList();
    }
}
