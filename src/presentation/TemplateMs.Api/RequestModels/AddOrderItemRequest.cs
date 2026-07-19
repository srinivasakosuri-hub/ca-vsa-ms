namespace TemplateMs.Api.RequestModels;

/// <summary>HTTP request body for adding a line item via <c>POST /api/orders/{orderId}/items</c>.</summary>
/// <param name="ProductName">The name of the product.</param>
/// <param name="Quantity">The number of units. Must be positive.</param>
/// <param name="UnitPrice">The price per unit. Must be non-negative.</param>
public sealed record AddOrderItemRequest(string ProductName, int Quantity, decimal UnitPrice);
