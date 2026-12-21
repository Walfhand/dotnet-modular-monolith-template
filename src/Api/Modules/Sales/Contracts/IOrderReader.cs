namespace Api.Modules.Sales.Contracts;

public interface IOrderReader
{
    Task<OrderSnapshot?> Find(Guid orderId, CancellationToken cancellationToken);
}

public sealed record OrderSnapshot(Guid OrderId, OrderLineView[] OrderLines, long Version);
public sealed record OrderLineView(int ProductId, int Quantity);
