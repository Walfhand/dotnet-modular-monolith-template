using Api.Infrastructure.Persistence;
using Api.Modules.Sales.Domain;
using Engine.Outcomes;
using Microsoft.AspNetCore.Http.HttpResults;
using QuickApi.Abstractions.Cqrs;
using QuickApi.Engine.Web.Endpoints.Impl;

namespace Api.Modules.Sales.Features.Orders.CreateOrder;

public sealed record CreateOrderCommand(OrderLinesRequest Lines);

public static class CreateOrderHandler
{
    public static Outcome<OrderCreated, OrderLinesError> Handle(CreateOrderCommand command, AppDbContext db)
    {
        var result = Order.Create(command.Lines.ToInputs());
        if (result is OrderLinesError error) return error;

        var order = (Order)result.Value;
        db.Add(order);
        return new OrderCreated(order.Id.Value);
    }
}

public sealed class CreateOrderEndpoint() : PostMinimalEndpoint<OrderLinesRequest, OrderCreated>("orders")
{
    protected override Delegate Handler => Post;

    protected override RouteHandlerBuilder Configure(IEndpointRouteBuilder builder) =>
        base.Configure(builder).ProducesOrderLineErrors();

    private static async Task<Results<Created<OrderCreated>, ProblemHttpResult>> Post(
        OrderLinesRequest body, HttpContext context, IMessage message, CancellationToken cancellationToken)
    {
        var result = await message.InvokeAsync<Outcome<OrderCreated, OrderLinesError>>(
            new CreateOrderCommand(body), cancellationToken);

        return result switch
        {
            OrderCreated created => TypedResults.Created(
                context.Request.PathBase.Add(context.Request.Path).Add($"/{created.OrderId}").ToUriComponent(), created),
            OrderLinesError error => OrderLinesHttp.Problem(error)
        };
    }
}
