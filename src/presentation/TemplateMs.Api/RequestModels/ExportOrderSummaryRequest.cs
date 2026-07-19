namespace TemplateMs.Api.RequestModels;

/// <summary>
/// Request body for <c>POST /api/orders/summary/export</c>.
/// Page and page-size are intentionally absent — the export always returns all matching rows.
/// </summary>
/// <param name="SortColumn">
/// Column to sort by: <c>orderId</c>, <c>customerName</c>, <c>orderDate</c>,
/// <c>productName</c>, <c>quantity</c>, <c>unitPrice</c>, <c>totalAmount</c>.
/// Omit to default to <c>orderDate</c>.
/// </param>
/// <param name="SortDirection"><c>asc</c> or <c>desc</c>. Omit to default to <c>desc</c>.</param>
/// <param name="SearchTerm">
/// Optional free-text search applied across <c>CustomerName</c>, <c>ProductName</c>,
/// and <c>OrderDate</c> (formatted as yyyy-MM-dd). Omit or pass <c>null</c> to export all records.
/// </param>
public sealed record ExportOrderSummaryRequest(
    string? SortColumn    = null,
    string? SortDirection = null,
    string? SearchTerm    = null);
