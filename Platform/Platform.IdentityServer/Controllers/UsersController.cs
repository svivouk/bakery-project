using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Contracts;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;
using Platform.IdentityServer.Services;


namespace Platform.IdentityServer.Controllers;


[Route("users")]
[Authorize]
public sealed class UsersController(
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    ApplicationDbContext db,
    IRefreshTokenService tokens) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<PagedResult<UserDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.UserName!.Contains(term) || u.Email!.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.UserName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var ids = items.Select(u => u.Id).ToList();
        var roleRows = await (from ur in db.UserRoles
                              join r in db.Roles on ur.RoleId equals r.Id
                              where ids.Contains(ur.UserId)
                              select new { ur.UserId, Role = r.Name! }).ToListAsync(ct);
        var rolesByUser = roleRows
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Role).OrderBy(x => x).ToList());

        var dtos = items
            .Select(u => ToDto(u, rolesByUser.TryGetValue(u.Id, out var r) ? r : []))
            .ToList();

        return Ok(new PagedResult<UserDto>(dtos, total, page, pageSize));
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> Get(string id)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();

        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        return Ok(ToDto(user, (await users.GetRolesAsync(user)).ToList()));
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> Update(string id, UpdateProfileRequest request)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();

        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.PhoneNumber = request.PhoneNumber;

        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return IdentityErrors(result);

        return Ok(ToDto(user, (await users.GetRolesAsync(user)).ToList()));
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (id == CurrentUserId)
            return Error(400, "Операція неможлива", "Не можна видалити власний обліковий запис.");
        if (await IsLastAdminAsync(user))
            return Error(400, "Операція неможлива", "Не можна видалити останнього адміністратора.");

        var result = await users.DeleteAsync(user);      
        return result.Succeeded ? NoContent() : IdentityErrors(result);
    }

    [HttpGet("{id}/refresh-tokens")]
    public async Task<ActionResult<IReadOnlyList<RefreshTokenInfo>>> RefreshTokens(string id, CancellationToken ct)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();
        if (await users.FindByIdAsync(id) is null) return NotFound();

        return Ok(await tokens.GetHistoryAsync(id, ct: ct));
    }

    [HttpGet("{id}/roles")]
    public async Task<ActionResult<IReadOnlyList<string>>> GetRoles(string id)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        return Ok((await users.GetRolesAsync(user)).ToList());
    }

    [HttpPost("{id}/roles")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<IReadOnlyList<string>>> AssignRole(string id, AssignRoleRequest request)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        var role = await roles.FindByNameAsync(request.Role);
        if (role is null)
            return Error(400, "Невідома роль", $"Роль '{request.Role}' не існує. Доступні: {string.Join(", ", AppRoles.All)}.");

        var result = await users.AddToRoleAsync(user, role.Name!);
        if (!result.Succeeded) return IdentityErrors(result);

        return Ok((await users.GetRolesAsync(user)).ToList());
    }

    [HttpDelete("{id}/roles/{role}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> RemoveRole(string id, string role)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (string.Equals(role, AppRoles.Admin, StringComparison.OrdinalIgnoreCase)
            && (id == CurrentUserId || await IsLastAdminAsync(user)))
            return Error(400, "Операція неможлива", "Не можна зняти роль Admin із себе або з останнього адміністратора.");

        var result = await users.RemoveFromRoleAsync(user, role);
        return result.Succeeded ? NoContent() : IdentityErrors(result);
    }

    private async Task<bool> IsLastAdminAsync(ApplicationUser user) =>
        await users.IsInRoleAsync(user, AppRoles.Admin)
        && (await users.GetUsersInRoleAsync(AppRoles.Admin)).Count <= 1;

    private static UserDto ToDto(ApplicationUser u, IReadOnlyList<string> roles) => new(
        u.Id, u.UserName!, u.Email, u.EmailConfirmed, u.FirstName, u.LastName, u.PhoneNumber,
        u.CreatedAt, u.LockoutEnd > DateTimeOffset.UtcNow, roles);
}
