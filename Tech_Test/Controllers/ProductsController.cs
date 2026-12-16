using Microsoft.AspNetCore.Mvc;
using OrderManagement.Data;
using OrderManagement.Models;

namespace OrderManagement.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProductsController(OrderRepository repository) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductDto>>> Get(CancellationToken cancellationToken)
    {
        return Ok(await repository.GetProductsAsync(cancellationToken));
    }
}
