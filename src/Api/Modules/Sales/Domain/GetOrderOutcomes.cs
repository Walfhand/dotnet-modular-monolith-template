using Engine.Outcomes;

namespace Api.Modules.Sales.Domain;

public sealed record OrderNotFound(Guid OrderId) : DomainError("orders.order_not_found");
