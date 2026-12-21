using System.Net.Mime;
using Api.Configuration;
using Api.Modules.Sales.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Modules.Sales.Features.Orders;

public sealed record OrderLineRequest(int ProductId, int Quantity);

public sealed record OrderLinesRequest(OrderLineRequest?[]? OrderLines)
{
    internal OrderLineInput?[]? ToInputs() => OrderLines?.Select(line => line is null
        ? null
        : new OrderLineInput(ProductId: line.ProductId, Quantity: line.Quantity)).ToArray();
}

internal static class OrderLinesHttp
{
    internal static RouteHandlerBuilder ProducesOrderLineErrors(this RouteHandlerBuilder route) => route
        .Produces<MissingOrderLines>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)
        .Produces<MissingOrderLine>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)
        .Produces<InvalidProductId>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)
        .Produces<InvalidQuantity>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)
        .Produces<QuantityOverflow>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson);

    internal static ProblemHttpResult Problem(OrderLinesError error) => error switch
    {
        MissingOrderLines missing => ApiProblemDetails.FromError(StatusCodes.Status400BadRequest, missing),
        MissingOrderLine missing => ApiProblemDetails.FromError(StatusCodes.Status400BadRequest, missing),
        InvalidProductId invalid => ApiProblemDetails.FromError(StatusCodes.Status422UnprocessableEntity, invalid),
        InvalidQuantity invalid => ApiProblemDetails.FromError(StatusCodes.Status422UnprocessableEntity, invalid),
        QuantityOverflow overflow => ApiProblemDetails.FromError(StatusCodes.Status422UnprocessableEntity, overflow)
    };
}
