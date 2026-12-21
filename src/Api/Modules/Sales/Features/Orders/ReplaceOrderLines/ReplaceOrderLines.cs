using System.Net.Mime;
using Api.Configuration;
using Api.Infrastructure.Persistence;
using Api.Modules.Sales.Domain;
using Engine.Outcomes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using QuickApi.Abstractions.Cqrs;
using QuickApi.Engine.Web.Endpoints.Impl;

namespace Api.Modules.Sales.Features.Orders.ReplaceOrderLines;

public sealed record ReplaceOrderLinesCommand(Guid Id, OrderLinesRequest Lines);

public static class ReplaceOrderLinesHandler
{
    public static async Task<Outcome<Versioned<OrderLinesReplaced>, ReplaceOrderLinesError>> Handle(
        ReplaceOrderLinesCommand command, AppDbContext db, CancellationToken cancellationToken)
    {
        var id = new OrderId(command.Id);
        var order = await db.Set<Order>().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (order is null) return (ReplaceOrderLinesError)new OrderNotFound(command.Id);

        return order.ReplaceLines(command.Lines.ToInputs()) switch
        {
            OrderLinesReplaced replaced => new Versioned<OrderLinesReplaced>(replaced, order.Version),
            OrderLinesError invalid => (ReplaceOrderLinesError)invalid
        };
    }
}

/// <summary>Replaces all order lines. An empty array removes every line.</summary>
public sealed class ReplaceOrderLinesEndpoint() : PatchMinimalEndpoint<OrderLinesRequest>("orders/{id:guid}/lines")
{
    protected override Delegate Handler => Patch;

    protected override RouteHandlerBuilder Configure(IEndpointRouteBuilder builder) =>
        base.Configure(builder)
            .ProducesOrderLineErrors()
            .Produces<OrderNotFound>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed);

    private static async Task<Results<NoContent, ProblemHttpResult>> Patch(
        Guid id, OrderLinesRequest body, HttpContext context, IMessage message, CancellationToken cancellationToken)
    {
        var result = await message.InvokeAsync<Outcome<Versioned<OrderLinesReplaced>, ReplaceOrderLinesError>>(
            new ReplaceOrderLinesCommand(id, body), cancellationToken);

        return result switch
        {
            Versioned<OrderLinesReplaced> success => ApiETag.NoContentEnsureETag(context, success.Version),
            ReplaceOrderLinesError error => error switch
            {
                OrderNotFound missing => ApiProblemDetails.FromError(StatusCodes.Status404NotFound, missing),
                OrderLinesError invalid => OrderLinesHttp.Problem(invalid)
            }
        };
    }
}
