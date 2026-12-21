using System.Net.Mime;
using Api.Configuration;
using Api.Modules.Sales.Contracts;
using Api.Modules.Sales.Domain;
using Engine.Outcomes;
using Microsoft.AspNetCore.Http.HttpResults;
using QuickApi.Abstractions.Cqrs;
using QuickApi.Engine.Web.Endpoints.Impl;

namespace Api.Modules.Sales.Features.Orders.GetOrder;

public sealed record GetOrderQuery(Guid Id);
public sealed record GetOrderResponse(Guid OrderId, OrderLineView[] OrderLines);

public static class GetOrderHandler
{
    public static async Task<Outcome<Versioned<GetOrderResponse>, OrderNotFound>> Handle(
        GetOrderQuery query, IOrderReader reader, CancellationToken cancellationToken)
    {
        var order = await reader.Find(query.Id, cancellationToken);
        if (order is null) return new OrderNotFound(query.Id);

        var body = new GetOrderResponse(order.OrderId, order.OrderLines);
        return new Versioned<GetOrderResponse>(body, order.Version);
    }
}

public sealed class GetOrderEndpoint() : GetMinimalEndpoint<GetOrderQuery, GetOrderResponse>("orders/{id:guid}")
{
    protected override Delegate Handler => Get;

    protected override RouteHandlerBuilder Configure(IEndpointRouteBuilder builder) =>
        base.Configure(builder)
            .Produces<OrderNotFound>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson);

    private static async Task<Results<Ok<GetOrderResponse>, ProblemHttpResult>> Get(
        Guid id, HttpContext context, IMessage message, CancellationToken cancellationToken)
    {
        var result = await message.InvokeAsync<Outcome<Versioned<GetOrderResponse>, OrderNotFound>>(
            new GetOrderQuery(id), cancellationToken);

        return result switch
        {
            Versioned<GetOrderResponse> found => ApiETag.Ok(context, found),
            OrderNotFound missing => ApiProblemDetails.FromError(StatusCodes.Status404NotFound, missing)
        };
    }
}
