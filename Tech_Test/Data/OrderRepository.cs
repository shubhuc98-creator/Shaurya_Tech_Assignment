using System.Data;
using Microsoft.Data.SqlClient;
using OrderManagement.Models;

namespace OrderManagement.Data;

public sealed class OrderRepository(string connectionString)
{
    public async Task<IReadOnlyList<ProductDto>> GetProductsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, ProductName, Rate
            FROM dbo.MstProductMaster
            ORDER BY Id;
            """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var products = new List<ProductDto>();
        while (await reader.ReadAsync(cancellationToken))
        {
            products.Add(new ProductDto(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetDecimal(2)));
        }

        return products;
    }

    public async Task<IReadOnlyList<DiscountDto>> GetDiscountsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, DiscountType, Value
            FROM dbo.MstDiscountMaster
            ORDER BY Id;
            """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var discounts = new List<DiscountDto>();
        while (await reader.ReadAsync(cancellationToken))
        {
            discounts.Add(new DiscountDto(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetDecimal(2)));
        }

        return discounts;
    }

    public async Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var orderCode = request.OrderCode.Trim();
        if (string.IsNullOrWhiteSpace(orderCode))
        {
            throw new InvalidOrderException("Order code is required.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);

        var orderDate = request.OrderDate?.ToUniversalTime() ?? DateTime.UtcNow;
        var lines = new List<OrderLineResponse>(request.Items.Count);
        foreach (var item in request.Items)
        {
            var product = await GetProductAsync(connection, transaction, item.ProductId, cancellationToken)
                ?? throw new InvalidOrderException($"Product {item.ProductId} was not found.");

            DiscountDto? discount = null;
            if (item.DiscountId.HasValue)
            {
                discount = await GetDiscountAsync(connection, transaction, item.DiscountId.Value, cancellationToken)
                    ?? throw new InvalidOrderException($"Discount {item.DiscountId.Value} was not found.");
            }

            var amount = decimal.Round(product.Rate * item.Quantity, 2, MidpointRounding.AwayFromZero);
            var discountAmount = CalculateDiscount(amount, item.Quantity, discount);
            lines.Add(new OrderLineResponse(
                product.Id,
                product.ProductName,
                item.Quantity,
                product.Rate,
                amount,
                discount?.Id,
                discount?.DiscountType,
                discountAmount,
                amount - discountAmount));
        }

        var subTotal = lines.Sum(line => line.Amount);
        var totalDiscount = lines.Sum(line => line.DiscountAmount);
        var grandTotal = subTotal - totalDiscount;

        const string insertOrderSql = """
            INSERT INTO dbo.TrnOrder
                (OrderCode, OrderDate, SubTotal, TotalDiscount, GrandTotal, Remark, BillingAddress, ShippingAddress)
            OUTPUT INSERTED.Id, INSERTED.OrderCode
            VALUES
                (@OrderCode, @OrderDate, @SubTotal, @TotalDiscount, @GrandTotal, @Remark, @BillingAddress, @ShippingAddress);
            """;

        int orderId;
        string savedOrderCode;
        try
        {
            await using (var command = new SqlCommand(insertOrderSql, connection, transaction))
            {
                command.Parameters.Add("@OrderCode", SqlDbType.NVarChar, 20).Value = orderCode;
                command.Parameters.Add("@OrderDate", SqlDbType.DateTime2).Value = orderDate;
                AddDecimalParameter(command, "@SubTotal", subTotal);
                AddDecimalParameter(command, "@TotalDiscount", totalDiscount);
                AddDecimalParameter(command, "@GrandTotal", grandTotal);
                command.Parameters.Add("@Remark", SqlDbType.NVarChar, 500).Value =
                    (object?)request.Remark ?? DBNull.Value;
                command.Parameters.Add("@BillingAddress", SqlDbType.NVarChar, 500).Value = request.BillingAddress.Trim();
                command.Parameters.Add("@ShippingAddress", SqlDbType.NVarChar, 500).Value = request.ShippingAddress.Trim();
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException("The database did not return the saved order.");
                }

                orderId = reader.GetInt32(0);
                savedOrderCode = reader.GetString(1);
            }
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOrderException($"Order code '{orderCode}' already exists.");
        }

        const string insertLineSql = """
            INSERT INTO dbo.TrnOrderDetails
                (OrderId, ProductId, Quantity, Rate, Amount, DiscountId, DiscountAmount, NetAmount)
            VALUES
                (@OrderId, @ProductId, @Quantity, @Rate, @Amount, @DiscountId, @DiscountAmount, @NetAmount);
            """;

        foreach (var line in lines)
        {
            await using var command = new SqlCommand(insertLineSql, connection, transaction);
            command.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
            command.Parameters.Add("@ProductId", SqlDbType.Int).Value = line.ProductId;
            command.Parameters.Add("@Quantity", SqlDbType.Int).Value = line.Quantity;
            AddDecimalParameter(command, "@Rate", line.Rate);
            AddDecimalParameter(command, "@Amount", line.Amount);
            command.Parameters.Add("@DiscountId", SqlDbType.Int).Value =
                (object?)line.DiscountId ?? DBNull.Value;
            AddDecimalParameter(command, "@DiscountAmount", line.DiscountAmount);
            AddDecimalParameter(command, "@NetAmount", line.NetAmount);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new OrderResponse(
            savedOrderCode,
            orderDate,
            subTotal,
            totalDiscount,
            grandTotal,
            request.Remark,
            request.BillingAddress.Trim(),
            request.ShippingAddress.Trim(),
            lines);
    }

    public async Task<OrderResponse?> GetOrderByCodeAsync(
        string orderCode,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.OrderCode, o.OrderDate, o.SubTotal, o.TotalDiscount, o.GrandTotal,
                o.Remark, o.BillingAddress, o.ShippingAddress,
                d.ProductId, p.ProductName, d.Quantity, d.Rate, d.Amount,
                d.DiscountId, dm.DiscountType, d.DiscountAmount, d.NetAmount
            FROM dbo.TrnOrder AS o
            INNER JOIN dbo.TrnOrderDetails AS d ON d.OrderId = o.Id
            INNER JOIN dbo.MstProductMaster AS p ON p.Id = d.ProductId
            LEFT JOIN dbo.MstDiscountMaster AS dm ON dm.Id = d.DiscountId
            WHERE o.OrderCode = @OrderCode
            ORDER BY d.Id;
            """;

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@OrderCode", SqlDbType.NVarChar, 20).Value = orderCode;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        OrderResponse? order = null;
        var lines = new List<OrderLineResponse>();
        while (await reader.ReadAsync(cancellationToken))
        {
            order ??= new OrderResponse(
                reader.GetString(0),
                reader.GetDateTime(1),
                reader.GetDecimal(2),
                reader.GetDecimal(3),
                reader.GetDecimal(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                lines);

            lines.Add(new OrderLineResponse(
                reader.GetInt32(8),
                reader.GetString(9),
                reader.GetInt32(10),
                reader.GetDecimal(11),
                reader.GetDecimal(12),
                reader.IsDBNull(13) ? null : reader.GetInt32(13),
                reader.IsDBNull(14) ? null : reader.GetString(14),
                reader.GetDecimal(15),
                reader.GetDecimal(16)));
        }

        return order;
    }

    private static async Task<ProductDto?> GetProductAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int productId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, ProductName, Rate
            FROM dbo.MstProductMaster
            WHERE Id = @Id;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = productId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ProductDto(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2));
    }

    private static async Task<DiscountDto?> GetDiscountAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int discountId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, DiscountType, Value
            FROM dbo.MstDiscountMaster
            WHERE Id = @Id;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@Id", SqlDbType.Int).Value = discountId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new DiscountDto(reader.GetInt32(0), reader.GetString(1), reader.GetDecimal(2));
    }

    private static decimal CalculateDiscount(decimal amount, int quantity, DiscountDto? discount)
    {
        if (discount is null)
        {
            return 0m;
        }

        if (string.Equals(discount.DiscountType, "Percentage", StringComparison.OrdinalIgnoreCase))
        {
            return decimal.Round(amount * discount.Value / 100m, 2, MidpointRounding.AwayFromZero);
        }

        if (string.Equals(discount.DiscountType, "Fixed", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Min(amount, decimal.Round(discount.Value * quantity, 2, MidpointRounding.AwayFromZero));
        }

        throw new InvalidOperationException(
            $"Discount type '{discount.DiscountType}' is not supported. Use Percentage or Fixed.");
    }

    private static void AddDecimalParameter(SqlCommand command, string name, decimal value)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = 18;
        parameter.Scale = 2;
        parameter.Value = value;
    }
}

public sealed class InvalidOrderException(string message) : Exception(message);
