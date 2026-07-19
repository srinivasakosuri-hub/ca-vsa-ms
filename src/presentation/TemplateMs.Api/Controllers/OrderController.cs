using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using TemplateMs.Api.RequestModels;
using TemplateMs.Api.ResponseModels;
using TemplateMs.Application.Common;
using TemplateMs.Application.Features.Order.Commands;
using TemplateMs.Application.Features.Order.Dtos;
using TemplateMs.Application.Features.Order.Queries;
using Wolverine;

namespace TemplateMs.Api.Controllers;

/// <summary>REST controller exposing Order feature endpoints.</summary>
[ApiController]
[Route("api/orders")]
public sealed class OrderController : ControllerBase
{
    private readonly IMessageBus _bus;

    /// <summary>Initializes a new <see cref="OrderController"/>.</summary>
    public OrderController(IMessageBus bus) => _bus = bus;

    /// <summary>Creates a new order, optionally with line items and their attributes in one call.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var items = request.Items?.Select(i =>
            new CreateOrderItemData(
                i.ProductName,
                i.Quantity,
                i.UnitPrice,
                i.Attributes?.Select(a => new CreateOrderItemAttributeData(a.AttributeName, a.AttributeValue))
                              .ToList()
                              .AsReadOnly()))
            .ToList()
            .AsReadOnly();

        var command = new CreateOrderCommand(request.CustomerName, request.OrderDate, items);
        var dto = await _bus.InvokeAsync<OrderDto>(command, cancellationToken);
        var response = OrderResponse.FromDto(dto!);
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    /// <summary>Retrieves an order with all its items and attributes by domain identity.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var query = new GetOrderQuery(id);
        var dto = await _bus.InvokeAsync<OrderDto>(query, cancellationToken);
        return Ok(OrderResponse.FromDto(dto!));
    }

    /// <summary>Adds a line item to an existing order.</summary>
    [HttpPost("{orderId:int}/items")]
    [ProducesResponseType(typeof(OrderItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddItem(
        int orderId,
        [FromBody] AddOrderItemRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddOrderItemCommand(orderId, request.ProductName, request.Quantity, request.UnitPrice);
        var dto = await _bus.InvokeAsync<OrderItemDto>(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, OrderItemResponse.FromDto(dto!));
    }

    /// <summary>Soft-deletes a line item from an existing order.</summary>
    [HttpDelete("{orderId:int}/items/{itemId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveItem(
        int orderId,
        int itemId,
        CancellationToken cancellationToken)
    {
        var command = new RemoveOrderItemCommand(orderId, itemId);
        await _bus.InvokeAsync(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Adds an attribute to an existing order item.</summary>
    [HttpPost("{orderId:int}/items/{itemId:int}/attributes")]
    [ProducesResponseType(typeof(OrderItemAttributeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddAttribute(
        int orderId,
        int itemId,
        [FromBody] AddOrderItemAttributeRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddOrderItemAttributeCommand(orderId, itemId, request.AttributeName, request.AttributeValue);
        var dto = await _bus.InvokeAsync<OrderItemAttributeDto>(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, OrderItemAttributeResponse.FromDto(dto!));
    }

    /// <summary>Soft-deletes an attribute from an order item.</summary>
    [HttpDelete("{orderId:int}/items/{itemId:int}/attributes/{attributeId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAttribute(
        int orderId,
        int itemId,
        int attributeId,
        CancellationToken cancellationToken)
    {
        var command = new RemoveOrderItemAttributeCommand(orderId, itemId, attributeId);
        await _bus.InvokeAsync(command, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Returns a paged, sortable, searchable list of order-summary rows for a UI grid.
    /// Each row contains Order, Customer, Product, Quantity, Unit Price and Total Amount.
    /// </summary>
    /// <remarks>
    /// Uses the .NET 10 <c>[HttpQuery]</c> attribute, which accepts a JSON request body
    /// on an HTTP GET request (RFC 9110). This keeps query parameters structured and
    /// avoids long query strings for complex filter/sort/page combinations.
    ///
    /// Example request body:
    /// <code>
    /// {
    ///   "page": 1,
    ///   "pageSize": 25,
    ///   "sortColumn": "customerName",
    ///   "sortDirection": "asc",
    ///   "searchTerm": "acme"
    /// }
    /// </code>
    /// </remarks>
    [AcceptVerbs("QUERY")]
    [Route("summary")]
    [ProducesResponseType(typeof(OrderSummaryPagedResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetSummaryPaged(
        [FromBody] GetOrderSummaryRequest request,
        CancellationToken cancellationToken)
    {
        var query = new GetOrdersPagedQuery(
            request.Page,
            request.PageSize,
            request.SortColumn,
            request.SortDirection,
            request.SearchTerm);

        var result = await _bus.InvokeAsync<PagedResult<OrderSummaryDto>>(query, cancellationToken);
        return Ok(OrderSummaryPagedResponse.FromPagedResult(result!));
    }

    /// <summary>
    /// Exports the order-summary list as a CSV file, applying the same sort and
    /// free-text search as the grid endpoint. Page and page-size are not required —
    /// every matching row is included in the download.
    /// </summary>
    /// <remarks>
    /// The response is streamed directly to the client with
    /// <c>Content-Type: text/csv</c> and a <c>Content-Disposition: attachment</c> header.
    /// Column headers in the CSV match the <c>OrderSummaryItemResponse</c> property names.
    /// </remarks>
    [HttpPost("summary/export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportSummaryCsv(
        [FromBody] ExportOrderSummaryRequest request,
        CancellationToken cancellationToken)
    {
        var query = new ExportOrderSummaryQuery(
            request.SortColumn,
            request.SortDirection,
            request.SearchTerm);

        var rows = await _bus.InvokeAsync<IReadOnlyList<OrderSummaryDto>>(query, cancellationToken);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
        };

        var stream = new MemoryStream();
        await using (var writer = new StreamWriter(stream, leaveOpen: true))
        await using (var csv = new CsvWriter(writer, config))
        {
            csv.WriteHeader<OrderSummaryItemResponse>();
            await csv.NextRecordAsync();

            foreach (var dto in rows!)
            {
                csv.WriteRecord(OrderSummaryItemResponse.FromDto(dto));
                await csv.NextRecordAsync();
            }
        }

        stream.Position = 0;
        var fileName = $"order-summary-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
        return File(stream, "text/csv", fileName);
    }
}
