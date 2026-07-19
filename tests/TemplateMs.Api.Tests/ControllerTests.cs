using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TemplateMs.Api.Middleware;
using Xunit;

namespace TemplateMs.Api.Tests;

/// <summary>Unit tests for <see cref="OrderController"/> and API middleware.</summary>
public sealed class ControllerTests
{
    private static readonly DateTime FixedNow = new(2025, 3, 10, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FixedOrderDate = new(2025, 3, 10, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Guid SampleUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private static Application.Features.Order.Dtos.OrderDto BuildOrderDto(
        int id = 99,
        string customerName = "Test Customer",
        bool isActive = true,
        DateTime? updatedAt = null) =>
        new(
            id,
            customerName,
            FixedOrderDate,
            isActive,
            [],
            FixedNow,
            updatedAt ?? FixedNow,
            SampleUserId,
            SampleUserId);

    [Fact]
    public void OrderResponseFromDtoMapsCustomerName()
    {
        var dto = BuildOrderDto(customerName: "Jane Doe");

        var response = ResponseModels.OrderResponse.FromDto(dto);

        response.CustomerName.Should().Be("Jane Doe");
        response.IsActive.Should().BeTrue();
    }

    [Fact]
    public void OrderResponseFromDtoMapsAllFields()
    {
        var dto = BuildOrderDto(id: 42);

        var response = ResponseModels.OrderResponse.FromDto(dto);

        response.Id.Should().Be(42);
        response.CustomerName.Should().Be("Test Customer");
        response.OrderDate.Should().Be(FixedOrderDate);
        response.IsActive.Should().BeTrue();
        response.CreatedAt.Should().Be(FixedNow);
        response.Items.Should().BeEmpty();
    }

    [Fact]
    public void OrderResponseUpdatedAtIsPreservedWhenSet()
    {
        var updatedAt = FixedNow.AddHours(1);
        var dto = BuildOrderDto(updatedAt: updatedAt);

        var response = ResponseModels.OrderResponse.FromDto(dto);

        response.UpdatedAt.Should().Be(updatedAt);
    }

    [Fact]
    public void CreateOrderRequestPropertiesAreReadable()
    {
        var request = new RequestModels.CreateOrderRequest("Alice", FixedOrderDate, null);

        request.CustomerName.Should().Be("Alice");
        request.OrderDate.Should().Be(FixedOrderDate);
        request.Items.Should().BeNull();
    }

    [Fact]
    public void CreateOrderRequestWithItemsPropertiesAreReadable()
    {
        var attributes = new[] { new RequestModels.CreateOrderItemAttributeRequest("Color", "Red") };
        var items = new[] { new RequestModels.CreateOrderItemRequest("Widget", 2, 9.99m, attributes) };
        var request = new RequestModels.CreateOrderRequest("Bob", FixedOrderDate, items);

        request.Items.Should().HaveCount(1);
        request.Items![0].ProductName.Should().Be("Widget");
        request.Items[0].Quantity.Should().Be(2);
        request.Items[0].UnitPrice.Should().Be(9.99m);
        request.Items[0].Attributes.Should().HaveCount(1);
        request.Items[0].Attributes[0].AttributeName.Should().Be("Color");
        request.Items[0].Attributes[0].AttributeValue.Should().Be("Red");
    }

    [Fact]
    public async Task CorrelationIdMiddlewareWhenHeaderProvidedUsesExistingCorrelationId()
    {
        var correlationId = "test-correlation-id-123";
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-Id"] = correlationId;
        var nextCalled = false;
        RequestDelegate next = ctx => { nextCalled = true; return Task.CompletedTask; };
        var middleware = new CorrelationIdMiddleware(next);

        await middleware.InvokeAsync(context);

        nextCalled.Should().BeTrue();
        context.Items["CorrelationId"]!.ToString().Should().Be(correlationId);
        context.Response.Headers["X-Correlation-Id"].ToString().Should().Be(correlationId);
    }

    [Fact]
    public async Task CorrelationIdMiddlewareWhenNoHeaderGeneratesNewCorrelationId()
    {
        var context = new DefaultHttpContext();
        RequestDelegate next = ctx => Task.CompletedTask;
        var middleware = new CorrelationIdMiddleware(next);

        await middleware.InvokeAsync(context);

        var correlationId = context.Items["CorrelationId"]?.ToString();
        correlationId.Should().NotBeNullOrEmpty();
        Guid.TryParse(correlationId, out _).Should().BeTrue();
    }

    [Fact]
    public async Task CorrelationIdMiddlewareSetsResponseHeader()
    {
        var context = new DefaultHttpContext();
        RequestDelegate next = ctx => Task.CompletedTask;
        var middleware = new CorrelationIdMiddleware(next);

        await middleware.InvokeAsync(context);

        context.Response.Headers.ContainsKey("X-Correlation-Id").Should().BeTrue();
    }

    [Fact]
    public void GlobalExceptionFilterCanBeInstantiated()
    {
        var logger = Substitute.For<ILogger<Filters.GlobalExceptionFilter>>();

        var filter = new Filters.GlobalExceptionFilter(logger);

        filter.Should().NotBeNull();
    }
}
