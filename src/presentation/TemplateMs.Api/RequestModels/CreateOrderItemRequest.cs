namespace TemplateMs.Api.RequestModels;

/// <summary>Represents a line item to create as part of a <c>POST /api/orders</c> request.</summary>
/// <param name="ProductName">The name of the product.</param>
/// <param name="Quantity">The number of units. Must be positive.</param>
/// <param name="UnitPrice">The price per unit. Must be non-negative.</param>
/// <param name="Attributes">Optional key/value attributes for this line item.</param>
public sealed record CreateOrderItemRequest(
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    IReadOnlyList<CreateOrderItemAttributeRequest> Attributes);

/// <summary>Represents an attribute to attach to a line item during order creation.</summary>
/// <param name="AttributeName">The attribute name (e.g., Color).</param>
/// <param name="AttributeValue">The attribute value (e.g., Blue).</param>
public sealed record CreateOrderItemAttributeRequest(string AttributeName, string AttributeValue);
