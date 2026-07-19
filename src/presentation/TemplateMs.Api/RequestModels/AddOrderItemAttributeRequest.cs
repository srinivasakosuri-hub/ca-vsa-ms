namespace TemplateMs.Api.RequestModels;

/// <summary>HTTP request body for adding an attribute via <c>POST /api/orders/{orderId}/items/{itemId}/attributes</c>.</summary>
/// <param name="AttributeName">The attribute name (e.g., Color).</param>
/// <param name="AttributeValue">The attribute value (e.g., Blue).</param>
public sealed record AddOrderItemAttributeRequest(string AttributeName, string AttributeValue);
