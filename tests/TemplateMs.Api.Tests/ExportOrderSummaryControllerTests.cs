using CsvHelper;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using System.Globalization;
using System.Text;
using TemplateMs.Api.Controllers;
using TemplateMs.Api.RequestModels;
using TemplateMs.Api.ResponseModels;
using TemplateMs.Application.Features.Order.Dtos;
using TemplateMs.Application.Features.Order.Queries;
using Wolverine;
using Xunit;

namespace TemplateMs.Api.Tests;

/// <summary>
/// Unit tests for <see cref="OrderController.ExportSummaryCsv"/> and the
/// supporting <see cref="ExportOrderSummaryRequest"/> / <see cref="OrderSummaryItemResponse"/> types.
/// The <see cref="IMessageBus"/> is substituted with NSubstitute.
/// A deterministic in-memory dataset of up to 500 rows is used for content assertions.
/// </summary>
public sealed class ExportOrderSummaryControllerTests
{
    // ── Fixed values ───────────────────────────────────────────────────────
    private static readonly DateTime BaseDate = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // ── Wiring ─────────────────────────────────────────────────────────────
    private readonly IMessageBus    _bus = Substitute.For<IMessageBus>();
    private readonly OrderController _sut;

    public ExportOrderSummaryControllerTests()
    {
        _sut = new OrderController(_bus);
        // Provide a minimal HttpContext so File() helper works
        _sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext(),
        };
    }

    // ── Dataset factory ────────────────────────────────────────────────────

    private static IReadOnlyList<OrderSummaryDto> BuildDataset(int count = 500)
    {
        static string CustomerFor(int i) => i switch
        {
            <= 100 => "Acme Corp",
            <= 200 => "Beta Ltd",
            <= 300 => "Acme Corp",
            <= 400 => "Gamma Inc",
            _      => "Delta Systems",
        };

        static string ProductFor(int i) => i switch
        {
            <= 100 => $"Widget {(char)('A' + ((i - 1)   % 4))}",
            <= 200 => $"Gadget {(char)('A' + ((i - 101) % 4))}",
            <= 300 => $"Widget {(char)('E' + ((i - 201) % 4))}",
            <= 400 => $"Device {(char)('A' + ((i - 301) % 4))}",
            _      => $"Module {(char)('A' + ((i - 401) % 4))}",
        };

        return Enumerable.Range(1, count)
            .Select(i => new OrderSummaryDto(
                OrderId:      i,
                CustomerName: CustomerFor(i),
                OrderDate:    BaseDate.AddDays(i - 1),
                OrderItemId:  i * 10,
                ProductName:  ProductFor(i),
                Quantity:     (i % 20) + 1,
                UnitPrice:    Math.Round(1.00m + (i % 50) * 0.99m, 2),
                TotalAmount:  Math.Round(((i % 20) + 1) * (1.00m + (i % 50) * 0.99m), 2)))
            .ToList()
            .AsReadOnly();
    }

    // ── Helpers ────────────────────────────────────────────────────────────

    private void SetupBus(IReadOnlyList<OrderSummaryDto> rows,
        string? sortColumn = null, string? sortDirection = null, string? searchTerm = null)
    {
        _bus.InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
                Arg.Is<ExportOrderSummaryQuery>(q =>
                    q.SortColumn    == sortColumn    &&
                    q.SortDirection == sortDirection &&
                    q.SearchTerm    == searchTerm),
                Arg.Any<CancellationToken>())
            .Returns(rows);
    }

    private static async Task<string> ReadCsvContentAsync(FileStreamResult fileResult)
    {
        fileResult.FileStream.Position = 0;
        using var reader = new StreamReader(fileResult.FileStream, Encoding.UTF8, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private static List<dynamic> ParseCsv(string csvContent)
    {
        using var reader = new StringReader(csvContent);
        using var csv    = new CsvReader(reader, CultureInfo.InvariantCulture);
        return csv.GetRecords<dynamic>().ToList();
    }

    // ══════════════════════════════════════════════════════════════════════
    // HTTP response shape
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportSummaryCsvReturnsFileStreamResult()
    {
        SetupBus(BuildDataset(1));

        var result = await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);

        result.Should().BeOfType<FileStreamResult>();
    }

    [Fact]
    public async Task ExportSummaryCsvContentTypeIsTextCsv()
    {
        SetupBus(BuildDataset(1));

        var result = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);

        result.ContentType.Should().Be("text/csv");
    }

    [Fact]
    public async Task ExportSummaryCsvFileNameContainsOrderSummaryPrefix()
    {
        SetupBus(BuildDataset(1));

        var result = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);

        result.FileDownloadName.Should().StartWith("order-summary-");
        result.FileDownloadName.Should().EndWith(".csv");
    }

    [Fact]
    public async Task ExportSummaryCsvFileNameIncludesTimestampSegment()
    {
        SetupBus(BuildDataset(1));

        var result = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);

        // Format: order-summary-yyyyMMdd-HHmmss.csv  — 8 digits dash 6 digits
        var namePart = result.FileDownloadName!
            .Replace("order-summary-", string.Empty)
            .Replace(".csv", string.Empty);

        namePart.Should().MatchRegex(@"^\d{8}-\d{6}$");
    }

    [Fact]
    public async Task ExportSummaryCsvStreamIsReadable()
    {
        SetupBus(BuildDataset(1));

        var result = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);

        result.FileStream.CanRead.Should().BeTrue();
        result.FileStream.Length.Should().BeGreaterThan(0);
    }

    // ══════════════════════════════════════════════════════════════════════
    // CSV header row
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportSummaryCsvFirstLineIsHeaderRow()
    {
        SetupBus(BuildDataset(1));

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var header  = content.Split('\n')[0].Trim();

        header.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ExportSummaryCsvHeaderContainsAllExpectedColumns()
    {
        SetupBus(BuildDataset(1));

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var header  = content.Split('\n')[0];

        header.Should().Contain("OrderId");
        header.Should().Contain("CustomerName");
        header.Should().Contain("OrderDate");
        header.Should().Contain("OrderItemId");
        header.Should().Contain("ProductName");
        header.Should().Contain("Quantity");
        header.Should().Contain("UnitPrice");
        header.Should().Contain("TotalAmount");
    }

    // ══════════════════════════════════════════════════════════════════════
    // CSV data rows — empty result
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportSummaryCsvWithEmptyDatasetContainsOnlyHeaderRow()
    {
        SetupBus(Array.Empty<OrderSummaryDto>().ToList().AsReadOnly());

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var lines   = content.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        lines.Should().HaveCount(1, because: "only the header row should be present when there are no rows");
    }

    // ══════════════════════════════════════════════════════════════════════
    // CSV data rows — single row
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportSummaryCsvWithSingleRowContainsHeaderPlusOneDataRow()
    {
        SetupBus(BuildDataset(1));

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var records = ParseCsv(content);

        records.Should().HaveCount(1);
    }

    [Fact]
    public async Task ExportSummaryCsvSingleRowValuesMatchSourceDto()
    {
        var dto = new OrderSummaryDto(
            OrderId:      7,
            CustomerName: "Exact Match Corp",
            OrderDate:    new DateTime(2025, 3, 15, 0, 0, 0, DateTimeKind.Utc),
            OrderItemId:  70,
            ProductName:  "Precision Part",
            Quantity:     3,
            UnitPrice:    12.50m,
            TotalAmount:  37.50m);

        var stub = new List<OrderSummaryDto> { dto }.AsReadOnly();
        SetupBus(stub);

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var records = ParseCsv(content);
        var row     = (IDictionary<string, object>)records.Single();

        row["OrderId"].ToString().Should().Be("7");
        row["CustomerName"].ToString().Should().Be("Exact Match Corp");
        row["OrderItemId"].ToString().Should().Be("70");
        row["ProductName"].ToString().Should().Be("Precision Part");
        row["Quantity"].ToString().Should().Be("3");
        row["UnitPrice"].ToString().Should().Be("12.50");
        row["TotalAmount"].ToString().Should().Be("37.50");
    }

    // ══════════════════════════════════════════════════════════════════════
    // CSV data rows — 500-record dataset
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task ExportSummaryCsvWith500RowsProducesCorrectDataRowCount()
    {
        SetupBus(BuildDataset(500));

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var records = ParseCsv(content);

        records.Should().HaveCount(500);
    }

    [Fact]
    public async Task ExportSummaryCsvWith500RowsFirstRowMatchesFirstDto()
    {
        var dataset = BuildDataset(500);
        SetupBus(dataset);

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var records = ParseCsv(content);
        var first   = (IDictionary<string, object>)records.First();

        first["OrderId"].ToString().Should().Be(dataset[0].OrderId.ToString());
        first["CustomerName"].ToString().Should().Be(dataset[0].CustomerName);
    }

    [Fact]
    public async Task ExportSummaryCsvWith500RowsLastRowMatchesLastDto()
    {
        var dataset = BuildDataset(500);
        SetupBus(dataset);

        var result  = (FileStreamResult)await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(), CancellationToken.None);
        var content = await ReadCsvContentAsync(result);
        var records = ParseCsv(content);
        var last    = (IDictionary<string, object>)records.Last();

        last["OrderId"].ToString().Should().Be(dataset[499].OrderId.ToString());
        last["CustomerName"].ToString().Should().Be(dataset[499].CustomerName);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Bus delegation — sort + search parameters
    // ══════════════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("orderId",      "asc",  null)]
    [InlineData("customerName", "desc", null)]
    [InlineData("orderDate",    "asc",  "Acme")]
    [InlineData("productName",  "desc", "Widget")]
    [InlineData("quantity",     "asc",  null)]
    [InlineData("unitPrice",    "desc", "Beta")]
    [InlineData("totalAmount",  "asc",  null)]
    public async Task ExportSummaryCsvDelegatesAllParametersToBusCorrectly(
        string sortColumn, string sortDirection, string? searchTerm)
    {
        SetupBus(BuildDataset(1), sortColumn, sortDirection, searchTerm);

        await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(sortColumn, sortDirection, searchTerm),
            CancellationToken.None);

        await _bus.Received(1).InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
            Arg.Is<ExportOrderSummaryQuery>(q =>
                q.SortColumn    == sortColumn    &&
                q.SortDirection == sortDirection &&
                q.SearchTerm    == searchTerm),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExportSummaryCsvWithNullParametersDelegatesNullsToBus()
    {
        SetupBus(BuildDataset(1), null, null, null);

        await _sut.ExportSummaryCsv(
            new ExportOrderSummaryRequest(null, null, null), CancellationToken.None);

        await _bus.Received(1).InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
            Arg.Is<ExportOrderSummaryQuery>(q =>
                q.SortColumn    == null &&
                q.SortDirection == null &&
                q.SearchTerm    == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExportSummaryCsvCallsBusExactlyOnce()
    {
        SetupBus(BuildDataset(1));

        await _sut.ExportSummaryCsv(new ExportOrderSummaryRequest(), CancellationToken.None);

        await _bus.Received(1).InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
            Arg.Any<ExportOrderSummaryQuery>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExportSummaryCsvPassesCancellationTokenToBus()
    {
        using var cts   = new CancellationTokenSource();
        var       token = cts.Token;

        _bus.InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
                Arg.Any<ExportOrderSummaryQuery>(), token)
            .Returns(BuildDataset(1));

        await _sut.ExportSummaryCsv(new ExportOrderSummaryRequest(), token);

        await _bus.Received(1).InvokeAsync<IReadOnlyList<OrderSummaryDto>>(
            Arg.Any<ExportOrderSummaryQuery>(), token);
    }

    // ══════════════════════════════════════════════════════════════════════
    // ExportOrderSummaryRequest model
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void ExportOrderSummaryRequestDefaultValuesAreAllNull()
    {
        var request = new ExportOrderSummaryRequest();

        request.SortColumn.Should().BeNull();
        request.SortDirection.Should().BeNull();
        request.SearchTerm.Should().BeNull();
    }

    [Fact]
    public void ExportOrderSummaryRequestPropertiesAreReadable()
    {
        var request = new ExportOrderSummaryRequest("orderDate", "desc", "Acme");

        request.SortColumn.Should().Be("orderDate");
        request.SortDirection.Should().Be("desc");
        request.SearchTerm.Should().Be("Acme");
    }

    [Fact]
    public void ExportOrderSummaryRequestIsRecord()
    {
        typeof(ExportOrderSummaryRequest)
            .Should().BeAssignableTo<IEquatable<ExportOrderSummaryRequest>>();
    }

    [Fact]
    public void ExportOrderSummaryRequestIsSealed()
    {
        typeof(ExportOrderSummaryRequest).IsSealed.Should().BeTrue();
    }

    // ══════════════════════════════════════════════════════════════════════
    // OrderSummaryItemResponse.FromDto mapping
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void OrderSummaryItemResponseFromDtoMapsAllFields()
    {
        var dto = new OrderSummaryDto(
            OrderId:      5,
            CustomerName: "Map Test Ltd",
            OrderDate:    new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc),
            OrderItemId:  50,
            ProductName:  "Part X",
            Quantity:     10,
            UnitPrice:    3.75m,
            TotalAmount:  37.50m);

        var response = OrderSummaryItemResponse.FromDto(dto);

        response.OrderId.Should().Be(5);
        response.CustomerName.Should().Be("Map Test Ltd");
        response.OrderDate.Should().Be(new DateTime(2025, 4, 1, 0, 0, 0, DateTimeKind.Utc));
        response.OrderItemId.Should().Be(50);
        response.ProductName.Should().Be("Part X");
        response.Quantity.Should().Be(10);
        response.UnitPrice.Should().Be(3.75m);
        response.TotalAmount.Should().Be(37.50m);
    }

    [Fact]
    public void OrderSummaryItemResponseFromDtoProducesRecordEqualToManualConstruction()
    {
        var dto      = BuildDataset(1)[0];
        var fromDto  = OrderSummaryItemResponse.FromDto(dto);
        var manual   = new OrderSummaryItemResponse(
            dto.OrderId, dto.CustomerName, dto.OrderDate,
            dto.OrderItemId, dto.ProductName, dto.Quantity,
            dto.UnitPrice, dto.TotalAmount);

        fromDto.Should().Be(manual);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Endpoint routing / attributes
    // ══════════════════════════════════════════════════════════════════════

    [Fact]
    public void ExportSummaryCsvMethodHasHttpPostAttribute()
    {
        var method = typeof(OrderController)
            .GetMethod(nameof(OrderController.ExportSummaryCsv));

        method.Should().NotBeNull();
        method!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), inherit: true)
            .Should().NotBeEmpty();
    }

    [Fact]
    public void ExportSummaryCsvHttpPostAttributeRouteIsSummaryExport()
    {
        var method = typeof(OrderController)
            .GetMethod(nameof(OrderController.ExportSummaryCsv));

        var attr = method!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), inherit: true)
            .Cast<Microsoft.AspNetCore.Mvc.HttpPostAttribute>()
            .Single();

        attr.Template.Should().Be("summary/export");
    }

    [Fact]
    public void ExportSummaryCsvMethodIsAsync()
    {
        var method = typeof(OrderController)
            .GetMethod(nameof(OrderController.ExportSummaryCsv));

        method!.ReturnType.Should().Be(typeof(Task<IActionResult>));
    }
}
