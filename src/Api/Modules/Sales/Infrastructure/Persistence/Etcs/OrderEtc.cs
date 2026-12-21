using Api.Modules.Sales.Domain;
using Engine.EFCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Api.Modules.Sales.Infrastructure.Persistence.Etcs;

internal sealed class OrderEtc : BaseEtc<Order, OrderId>
{
    protected override OrderId KeyCreator(Guid id) => new(id);

    public override void Configure(EntityTypeBuilder<Order> builder)
    {
        base.Configure(builder);
        builder.ToTable("orders", "sales");
        builder.OwnsMany(order => order.OrderLines, lines =>
        {
            lines.ToTable("order_lines", "sales");
            lines.WithOwner().HasForeignKey("OrderId");
            lines.Property(line => line.ProductId)
                .HasConversion(id => id.Value, value => ProductId.FromTrusted(value));
            lines.Property(line => line.Quantity)
                .HasConversion(quantity => quantity.Value, value => OrderQuantity.FromTrusted(value));
            lines.Property<int>("Id").ValueGeneratedOnAdd();
            lines.HasKey("OrderId", "Id");
            lines.HasIndex("OrderId", nameof(OrderLine.ProductId)).IsUnique();
        });
    }
}
