using Microsoft.AspNetCore.Mvc;
using OrderManagement.Data;
using OrderManagement.Models;

namespace OrderManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class DiscountsController(OrderRepository repository) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DiscountDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DiscountDto>>> Get(CancellationToken cancellationToken)
    {
        return Ok(await repository.GetDiscountsAsync(cancellationToken));
    }
}
