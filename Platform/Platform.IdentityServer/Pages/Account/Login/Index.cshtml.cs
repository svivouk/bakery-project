using System.ComponentModel.DataAnnotations;
using Duende.IdentityServer.Models;
using Duende.IdentityServer.Services;
using IdentityServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityServer.Pages.Account.Login;

public class InputModel
{
    [Required(ErrorMessage = "Вкажіть логін або email")]
    public string? Username { get; set; }

    [Required(ErrorMessage = "Вкажіть пароль")]
    public string? Password { get; set; }

    public bool RememberLogin { get; set; }
    public string? ReturnUrl { get; set; }
    public string? Button { get; set; }
}

[AllowAnonymous]
public class IndexModel(
    IIdentityServerInteractionService interaction,
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();

    public string? ClientName { get; private set; }
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGet(string? returnUrl)
    {
        Input.ReturnUrl = returnUrl;
        await LoadClientAsync(returnUrl);
        return Page();
    }

    public async Task<IActionResult> OnPost()
    {
        // returnUrl має сенс лише як частина запиту авторизації, який почав клієнт.
        var context = await interaction.GetAuthorizationContextAsync(Input.ReturnUrl, HttpContext.RequestAborted);

        if (Input.Button != "login")
        {
            // Користувач натиснув "Скасувати": повідомляємо клієнту про відмову.
            if (context is null) return Redirect("~/");

            await interaction.DenyAuthorizationAsync(context, InteractionError.AccessDenied, HttpContext.RequestAborted);
            return Redirect(Input.ReturnUrl!);
        }

        if (ModelState.IsValid)
        {
            var user = await userManager.FindByNameAsync(Input.Username!)
                       ?? await userManager.FindByEmailAsync(Input.Username!);

            if (user is not null)
            {
                var result = await signInManager.PasswordSignInAsync(user, Input.Password!, Input.RememberLogin, lockoutOnFailure: true);
                if (result.Succeeded)
                {
                    // context != null: returnUrl безпечний (його видав IdentityServer), далі він продовжить авторизацію.
                    if (context is not null) return Redirect(Input.ReturnUrl!);
                    if (string.IsNullOrEmpty(Input.ReturnUrl)) return Redirect("~/");
                    if (Url.IsLocalUrl(Input.ReturnUrl)) return Redirect(Input.ReturnUrl);

                    throw new InvalidOperationException("Недійсний returnUrl."); // захист від open redirect
                }

                if (result.IsLockedOut) Error = "Обліковий запис тимчасово заблоковано через забагато невдалих спроб.";
            }

            Error ??= "Невірний логін або пароль.";    // однакове повідомлення, щоб не розкривати існування користувачів
        }

        await LoadClientAsync(Input.ReturnUrl);
        return Page();
    }

    private async Task LoadClientAsync(string? returnUrl)
    {
        var context = await interaction.GetAuthorizationContextAsync(returnUrl, HttpContext.RequestAborted);
        ClientName = context?.Client?.ClientName ?? context?.Client?.ClientId;
    }
}
