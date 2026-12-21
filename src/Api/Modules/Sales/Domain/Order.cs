using DomainEssentials.Core.Implementations;
using Engine.Outcomes;

namespace Api.Modules.Sales.Domain;

public sealed record OrderLineInput(int ProductId, int Quantity);

public sealed class OrderLine(ProductId productId, OrderQuantity quantity)
{
    public ProductId ProductId { get; } = productId;
    public OrderQuantity Quantity { get; private set; } = quantity;

    internal void ChangeQuantity(OrderQuantity value) => Quantity = value;
}

public sealed class Order : AggregateRoot<OrderId>
{
    private readonly List<OrderLine> _orderLines = [];

    private Order() { }

    public IReadOnlyCollection<OrderLine> OrderLines => _orderLines.AsReadOnly();

    public static Outcome<Order, OrderLinesError> Create(IReadOnlyList<OrderLineInput?>? lines)
    {
        var order = new Order();
        return order.ReplaceLines(lines) switch
        {
            OrderLinesReplaced => order,
            OrderLinesError error => error
        };
    }

    public Outcome<OrderLinesReplaced, OrderLinesError> ReplaceLines(IReadOnlyList<OrderLineInput?>? lines)
    {
        if (lines is null) return (OrderLinesError)new MissingOrderLines();

        // Build the full replacement before changing a tracked aggregate. A
        // typed rejection must not leave a partially updated order to commit.
        var replacement = new Dictionary<ProductId, OrderQuantity>();
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index] is not { } input) return (OrderLinesError)new MissingOrderLine(index);
            var quantity = OrderQuantity.Create(input);
            if (quantity is InvalidQuantity invalidQuantity) return (OrderLinesError)invalidQuantity;
            var total = (OrderQuantity)quantity.Value;

            var product = ProductId.Create(input.ProductId);
            if (product is InvalidProductId invalidId) return (OrderLinesError)invalidId;
            var id = (ProductId)product.Value;

            if (replacement.TryGetValue(id, out var previous))
            {
                var sum = previous.Add(id, total);
                if (sum is QuantityOverflow overflow) return (OrderLinesError)overflow;
                total = (OrderQuantity)sum.Value;
            }
            replacement[id] = total;
        }

        // Keep the same line for a retained product, including on a no-op.
        _orderLines.RemoveAll(line => !replacement.ContainsKey(line.ProductId));
        foreach (var line in _orderLines)
        {
            line.ChangeQuantity(replacement[line.ProductId]);
            replacement.Remove(line.ProductId);
        }
        foreach (var (id, quantity) in replacement)
            _orderLines.Add(new OrderLine(id, quantity));

        return new OrderLinesReplaced();
    }
}
