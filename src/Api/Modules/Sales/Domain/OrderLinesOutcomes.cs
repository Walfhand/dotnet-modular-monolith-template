using Engine.Outcomes;

namespace Api.Modules.Sales.Domain;

public sealed record MissingOrderLines() : DomainError("orders.missing_order_lines");
public sealed record MissingOrderLine(int Index) : DomainError("orders.missing_order_line");
public sealed record InvalidProductId(int ProductId) : DomainError("orders.invalid_product_id");
public sealed record InvalidQuantity(int ProductId, int Quantity) : DomainError("orders.invalid_quantity");
public sealed record QuantityOverflow(int ProductId, int CurrentQuantity, int AdditionalQuantity)
    : DomainError("orders.quantity_overflow");

public union OrderLinesError(MissingOrderLines, MissingOrderLine, InvalidProductId, InvalidQuantity, QuantityOverflow);

public sealed record OrderLinesReplaced;
