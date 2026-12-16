using System.ComponentModel.DataAnnotations;

namespace OrderManagement.Models;

public sealed class CreateOrderRequest
{
    [Required]
    [StringLength(20, MinimumLength = 1)]
    public string OrderCode { get; init; } = string.Empty;

    public DateTime? OrderDate { get; init; }

    [StringLength(500)]
    public string? Remark { get; init; }

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string BillingAddress { get; init; } = string.Empty;

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string ShippingAddress { get; init; } = string.Empty;

    [Required]
    [MinLength(1)]
    public List<CreateOrderLineRequest> Items { get; init; } = [];
}

public sealed class CreateOrderLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }

    [Range(1, int.MaxValue)]
    public int? DiscountId { get; init; }
}

public sealed record OrderLineResponse(
    int ProductId,
    string ProductName,
    int Quantity,
    decimal Rate,
    decimal Amount,
    int? DiscountId,
    string? DiscountType,
    decimal DiscountAmount,
    decimal NetAmount);

public sealed record OrderResponse(
    string OrderCode,
    DateTime OrderDate,
    decimal SubTotal,
    decimal TotalDiscount,
    decimal GrandTotal,
    string? Remark,
    string BillingAddress,
    string ShippingAddress,
    IReadOnlyList<OrderLineResponse> Items);
