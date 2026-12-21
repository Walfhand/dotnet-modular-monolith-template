using DomainEssentials.Core.Keys;
using Engine.Outcomes;

namespace Api.Modules.Sales.Domain;

public sealed record OrderId : IdBase
{
    public OrderId() { }
    public OrderId(Guid value) : base(value) { }
}

public sealed record ProductId
{
    private ProductId(int value) => Value = value;
    public int Value { get; }

    public static Outcome<ProductId, InvalidProductId> Create(int value) =>
        value < 1 ? new InvalidProductId(value) : new ProductId(value);

    internal static ProductId FromTrusted(int value) => new(value);
}

public sealed record OrderQuantity
{
    private OrderQuantity(int value) => Value = value;
    public int Value { get; }

    public static Outcome<OrderQuantity, InvalidQuantity> Create(OrderLineInput line) =>
        line.Quantity < 1 ? new InvalidQuantity(line.ProductId, line.Quantity) : new OrderQuantity(line.Quantity);

    public Outcome<OrderQuantity, QuantityOverflow> Add(ProductId productId, OrderQuantity extra) =>
        Value > int.MaxValue - extra.Value
            ? new QuantityOverflow(productId.Value, Value, extra.Value)
            : new OrderQuantity(Value + extra.Value);

    internal static OrderQuantity FromTrusted(int value) => new(value);
}
