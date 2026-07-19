namespace TemplateMs.Api.RequestModels;

/// <summary>
/// Request body for <c>GET /api/orders/summary</c> using the .NET 10 <c>[HttpQuery]</c> attribute,
/// which allows a structured JSON body to be sent with an HTTP GET request (RFC 9110).
/// </summary>
/// <param name="Page">1-based page number. Defaults to 1.</param>
/// <param name="PageSize">Number of rows per page (e.g. 10, 25, 50). Defaults to 10.</param>
/// <param name="SortColumn">
/// Column to sort by: <c>orderId</c>, <c>customerName</c>, <c>orderDate</c>,
/// <c>productName</c>, <c>quantity</c>, <c>unitPrice</c>, <c>totalAmount</c>.
/// Omit to default to <c>orderDate</c>.
/// </param>
/// <param name="SortDirection"><c>asc</c> or <c>desc</c>. Omit to default to <c>desc</c>.</param>
/// <param name="SearchTerm">
/// Optional free-text search applied across <c>CustomerName</c>, <c>ProductName</c>,
/// and <c>OrderDate</c> (formatted as yyyy-MM-dd). Omit or pass <c>null</c> to return all records.
/// </param>
public sealed record GetOrderSummaryRequest(
    int      Page          = 1,
    int      PageSize      = 10,
    string?  SortColumn    = null,
    string?  SortDirection = null,
    string?  SearchTerm    = null);
