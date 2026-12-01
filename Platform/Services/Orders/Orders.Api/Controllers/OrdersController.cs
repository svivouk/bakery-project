using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Orders.Api.Security;
using Orders.Bll.Dtos;
using Orders.Bll.Services;
using Orders.Domain.Orders;

namespace Orders.Api.Controllers
{
    [ApiController]
    [Route("api/orders")]
    [Produces("application/json")]
    [Authorize]
    public sealed class OrdersController(IOrderService service, ICurrentCustomer currentCustomer) : ControllerBase
    {
        [HttpPost]
        [RequirePermission(PlatformPermissions.Orders.Create)]
        [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<OrderDto>> Place(PlaceOrderRequest request, CancellationToken cancellationToken)
        {
            if (!User.IsStaff())
            {
                var customerId = await currentCustomer.GetIdAsync(User, cancellationToken);
                if (customerId is null) return NoCustomerProfile();
                if (customerId != request.CustomerId)
                    return Problem(statusCode: 403, title: "Доступ заборонено",
                        detail: "Можна оформлювати замовлення лише від власного імені.");
            }

            var dto = await service.PlaceAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
        }

        [HttpGet]
        [RequirePermission(PlatformPermissions.Orders.Read)]
        [ProducesResponseType(typeof(PagedResult<OrderSummaryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<PagedResult<OrderSummaryDto>>> List(
            [FromQuery] OrderListQuery query, CancellationToken cancellationToken)
        {
            if (!User.IsStaff())
            {
                var customerId = await currentCustomer.GetIdAsync(User, cancellationToken);
                if (customerId is null) return NoCustomerProfile();
                query.CustomerId = customerId;
            }

            return Ok(await service.ListAsync(query, cancellationToken));
        }

        [HttpGet("{id:guid}")]
        [RequirePermission(PlatformPermissions.Orders.Read)]
        [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<OrderDto>> GetById(Guid id, CancellationToken cancellationToken)
        {
            var order = await service.GetAsync(id, cancellationToken);

            if (!User.IsStaff() && await currentCustomer.GetIdAsync(User, cancellationToken) != order.CustomerId)
                return Problem(statusCode: 403, title: "Доступ заборонено", detail: "Це замовлення належить іншому користувачу.");

            return Ok(order);
        }

        [HttpPut("{id:guid}/status")]
        [RequirePermission(PlatformPermissions.Orders.Update)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ChangeStatus(Guid id, ChangeOrderStatusRequest request, CancellationToken cancellationToken)
        {
            if (request.Status is OrderStatus.Confirmed or OrderStatus.Cancelled)
                return Problem(statusCode: 400, title: "Неприпустимий статус",
                    detail: "Підтвердження виконується через POST /orders/{id}/approve, скасування через DELETE /orders/{id}.");

            await service.ChangeStatusAsync(id, request, cancellationToken);
            return NoContent();
        }

        [HttpPost("{id:guid}/approve")]
        [RequirePermission(PlatformPermissions.Orders.Approve)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
        {
            await service.ChangeStatusAsync(id, new ChangeOrderStatusRequest { Status = OrderStatus.Confirmed }, cancellationToken);
            return NoContent();
        }

        [HttpDelete("{id:guid}")]
        [RequirePermission(PlatformPermissions.Orders.Delete)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        {
            await service.ChangeStatusAsync(id, new ChangeOrderStatusRequest { Status = OrderStatus.Cancelled }, cancellationToken);
            return NoContent();
        }

        private ObjectResult NoCustomerProfile() => Problem(statusCode: 403, title: "Немає профілю клієнта",
            detail: "Для email вашого облікового запису немає клієнта в системі замовлень.");
    }
}
