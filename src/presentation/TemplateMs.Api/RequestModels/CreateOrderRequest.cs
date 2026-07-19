namespace TemplateMs.Api.RequestModels;

/// <summary>HTTP request body for creating a new order via <c>POST /api/orders</c>.</summary>
/// <param name="CustomerName">The full name of the customer placing the order.</param>
/// <param name="OrderDate">The date the order was placed.</param>
/// <param name="Items">Optional line items (each may include attributes) to create with the order.</param>
public sealed record CreateOrderRequest(
    string CustomerName,
    DateTime OrderDate,
    IReadOnlyList<CreateOrderItemRequest>? Items);
