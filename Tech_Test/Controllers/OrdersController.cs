using Microsoft.AspNetCore.Mvc;
using OrderManagement.Data;
using OrderManagement.Models;

namespace OrderManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class OrdersController(OrderRepository repository) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderResponse>> Create(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var order = await repository.CreateOrderAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetByCode), new { orderCode = order.OrderCode }, order);
        }
        catch (InvalidOrderException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid order",
                Detail = exception.Message,
                Status = StatusCodes.Status400BadRequest
            });
        }
    }

    [HttpGet("{orderCode}")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> GetByCode(
        string orderCode,
        CancellationToken cancellationToken)
    {
        var order = await repository.GetOrderByCodeAsync(orderCode, cancellationToken);
        return order is null ? NotFound() : Ok(order);
    }
}
