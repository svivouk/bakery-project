using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Payments.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Produces("application/json")]
[Authorize]
public sealed class PaymentsController : ControllerBase
{
    private static readonly ConcurrentDictionary<Guid, Payment> Store = new();

    [HttpGet]
    [RequirePermission(PlatformPermissions.Payments.Read)]
    public ActionResult<IEnumerable<Payment>> List() => Ok(Store.Values.OrderByDescending(p => p.CreatedAt));

    [HttpPost("process")]
    [RequirePermission(PlatformPermissions.Payments.Process)]
    public ActionResult<Payment> Process(ProcessPaymentRequest request)
    {
        if (request.Amount <= 0)
            return Problem(statusCode: 400, title: "Некоректна сума", detail: "Сума платежу має бути більшою за нуль.");

        var payment = new Payment(Guid.NewGuid(), request.OrderId, request.Amount, "Processed", DateTimeOffset.UtcNow);
        Store[payment.Id] = payment;
        return Ok(payment);
    }

    [HttpPost("refund")]
    [RequirePermission(PlatformPermissions.Payments.Refund)]
    public ActionResult<Payment> Refund(RefundPaymentRequest request)
    {
        if (!Store.TryGetValue(request.PaymentId, out var payment))
            return Problem(statusCode: 404, title: "Платіж не знайдено", detail: $"Платежу {request.PaymentId} немає.");

        var refunded = payment with { Status = "Refunded" };
        Store[payment.Id] = refunded;
        return Ok(refunded);
    }
}

public sealed record Payment(Guid Id, Guid OrderId, decimal Amount, string Status, DateTimeOffset CreatedAt);

public sealed record ProcessPaymentRequest(Guid OrderId, decimal Amount);

public sealed record RefundPaymentRequest(Guid PaymentId);
