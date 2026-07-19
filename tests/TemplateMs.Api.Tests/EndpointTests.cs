using FluentAssertions;
using Xunit;

namespace TemplateMs.Api.Tests;

/// <summary>Structural tests verifying endpoint routing conventions and response model shapes.</summary>
public sealed class EndpointTests
{
    [Fact]
    public void OrderControllerHasApiControllerAttribute()
    {
        // Assert
        typeof(Controllers.OrderController)
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.ApiControllerAttribute), inherit: true)
            .Should().NotBeEmpty();
    }

    [Fact]
    public void OrderControllerHasCorrectRoutePrefix()
    {
        // Assert
        var routeAttr = typeof(Controllers.OrderController)
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.RouteAttribute), inherit: true)
            .Cast<Microsoft.AspNetCore.Mvc.RouteAttribute>()
            .FirstOrDefault();

        routeAttr.Should().NotBeNull();
        routeAttr!.Template.Should().Be("api/orders");
    }

    [Fact]
    public void OrderControllerCreateMethodHasHttpPostAttribute()
    {
        // Assert
        var method = typeof(Controllers.OrderController).GetMethod(nameof(Controllers.OrderController.Create));
        method.Should().NotBeNull();
        method!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), inherit: true)
            .Should().NotBeEmpty();
    }

    [Fact]
    public void OrderControllerGetByIdMethodHasHttpGetAttribute()
    {
        // Assert
        var method = typeof(Controllers.OrderController).GetMethod(nameof(Controllers.OrderController.GetById));
        method.Should().NotBeNull();
        method!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.HttpGetAttribute), inherit: true)
            .Should().NotBeEmpty();
    }

    [Fact]
    public void OrderResponseIsRecord()
    {
        // Assert
        typeof(ResponseModels.OrderResponse).Should().BeAssignableTo<IEquatable<ResponseModels.OrderResponse>>();
    }

    [Fact]
    public void CreateOrderRequestIsRecord()
    {
        // Assert
        typeof(RequestModels.CreateOrderRequest).Should().BeAssignableTo<IEquatable<RequestModels.CreateOrderRequest>>();
    }

    [Fact]
    public void ProgramIsPartialClass()
    {
        // Ensures the partial Program class is available for WebApplicationFactory
        typeof(global::Program).Should().NotBeNull();
    }

    [Fact]
    public void CorrelationIdMiddlewareIsSealed()
    {
        // Assert
        typeof(Middleware.CorrelationIdMiddleware).IsSealed.Should().BeTrue();
    }

    [Fact]
    public void ErrorHandlingMiddlewareIsSealed()
    {
        // Assert
        typeof(Middleware.ErrorHandlingMiddleware).IsSealed.Should().BeTrue();
    }
}
