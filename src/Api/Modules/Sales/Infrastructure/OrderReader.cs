using Api.Infrastructure.Persistence;
using Api.Modules.Sales.Contracts;
using Api.Modules.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Api.Modules.Sales.Infrastructure;

public sealed class OrderReader(AppDbContext db) : IOrderReader
{
    public async Task<OrderSnapshot?> Find(Guid orderId, CancellationToken cancellationToken)
    {
        var id = new OrderId(orderId);
        var order = await db.Set<Order>().AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (order is null) return null;

        var lines = order.OrderLines.OrderBy(line => line.ProductId.Value)
            .Select(line => new OrderLineView(line.ProductId.Value, line.Quantity.Value))
            .ToArray();
        return new OrderSnapshot(order.Id.Value, lines, order.Version);
    }
}
