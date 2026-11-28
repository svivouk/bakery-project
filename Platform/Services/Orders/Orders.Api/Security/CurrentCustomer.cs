using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Orders.Dal;
using Orders.Domain.Customers;

namespace Orders.Api.Security;

public interface ICurrentCustomer
{
    Task<Guid?> GetIdAsync(ClaimsPrincipal user, CancellationToken ct = default);
}

public sealed class CurrentCustomer(OrdersDbContext db) : ICurrentCustomer
{
    public async Task<Guid?> GetIdAsync(ClaimsPrincipal user, CancellationToken ct = default)
    {
        var email = user.FindFirst("email")?.Value;
        if (string.IsNullOrWhiteSpace(email)) return null;

        return await db.Set<Customer>()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.Email == email)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);
    }
}
