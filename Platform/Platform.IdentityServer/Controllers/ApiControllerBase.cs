using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Platform.IdentityServer.Extensions;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase {
    protected string? CurrentUserId => User.GetUserId();

    protected bool IsAdmin => User.IsInRole(AppRoles.Admin);

    protected bool IsOwnerOrAdmin(string id) =>
        IsAdmin || string.Equals(CurrentUserId, id, StringComparison.Ordinal);

    protected string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    protected ActionResult IdentityErrors(IdentityResult result) =>
        ValidationProblem(new ValidationProblemDetails(
            result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())));

    protected ObjectResult Error(int status, string title, string detail) =>
        Problem(detail: detail, title: title, statusCode: status);
}
