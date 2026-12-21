using Api.Modules.Sales.Domain;

namespace Api.Tests.Unit;

public sealed class OrderTests : BaseUnitTest
{
    [Fact]
    public void Create_ShouldGroupQuantitiesByProduct_WhenAnOrderContainsDuplicateProducts()
    {
        var product = Fake.Random.Int(1, 1000);
        var other = Fake.Random.Int(1001, 2000);
        var result = Order.Create([new(product, 1), new(other, 5), new(product, 3)]);

        var order = result.Value.Should().BeOfType<Order>().Which;
        order.OrderLines.Should().HaveCount(2);
        order.OrderLines.Single(l => l.ProductId.Value == product).Quantity.Value.Should().Be(4);
        order.OrderLines.Single(l => l.ProductId.Value == other).Quantity.Value.Should().Be(5);
    }

    [Fact]
    public void Create_ShouldAcceptAnEmptyCollection_WhenLinesAreExplicitlyProvided()
    {
        var order = Order.Create([]).Value.Should().BeOfType<Order>().Which;

        order.OrderLines.Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldRequireLines_WhenTheCollectionIsMissing()
    {
        var result = Order.Create(null);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<MissingOrderLines>();
    }

    [Fact]
    public void Create_ShouldIdentifyMissingLine_WhenACollectionContainsNull()
    {
        var result = Order.Create([new(Fake.Random.Int(1), 1), null]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<MissingOrderLine>().Which.Index.Should().Be(1);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Create_ShouldRejectProduct_WhenProductIdIsNotPositive(int id)
    {
        var result = Order.Create([new(id, 1)]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<InvalidProductId>().Which.ProductId.Should().Be(id);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Create_ShouldRejectQuantity_WhenQuantityIsNotPositive(int quantity)
    {
        var id = Fake.Random.Int(1);
        var result = Order.Create([new(id, quantity)]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<InvalidQuantity>().Which.Should().Be(new InvalidQuantity(id, quantity));
    }

    [Fact]
    public void Create_ShouldReportInvalidQuantityFirst_WhenBothValuesAreMissing()
    {
        var result = Order.Create([new(0, 0)]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<InvalidQuantity>().Which.Should().Be(new InvalidQuantity(0, 0));
    }

    [Fact]
    public void Create_ShouldAcceptMinimumProductAndQuantity_WhenBothAreOne()
    {
        var order = Order.Create([new(1, 1)]).Value.Should().BeOfType<Order>().Which;

        var line = order.OrderLines.Should().ContainSingle().Which;
        line.ProductId.Value.Should().Be(1);
        line.Quantity.Value.Should().Be(1);
    }

    [Fact]
    public void Create_ShouldAcceptMaximumQuantity_WhenMergedQuantityFits()
    {
        var id = Fake.Random.Int(1);
        var result = Order.Create([new(id, int.MaxValue - 1), new(id, 1)]);

        var order = result.Value.Should().BeOfType<Order>().Which;
        order.OrderLines.Should().ContainSingle().Which.Quantity.Value.Should().Be(int.MaxValue);
    }

    [Fact]
    public void ReplaceLines_ShouldKeepOriginalLines_WhenCombinedQuantityOverflows()
    {
        var id = Fake.Random.Int(1);
        var order = Order.Create([new(id, 2)]).Value.Should().BeOfType<Order>().Which;

        var result = order.ReplaceLines([new(id, int.MaxValue), new(id, 1)]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<QuantityOverflow>().Which.Should().Be(new QuantityOverflow(id, int.MaxValue, 1));
        order.OrderLines.Should().ContainSingle().Which.Quantity.Value.Should().Be(2);
    }

    [Fact]
    public void ReplaceLines_ShouldRejectInvalidDuplicate_WhenNegativeValueWouldReduceTheTotal()
    {
        var id = Fake.Random.Int(1);
        var order = Order.Create([]).Value.Should().BeOfType<Order>().Which;

        var result = order.ReplaceLines([new(id, 5), new(id, -1)]);

        result.Value.Should().BeOfType<OrderLinesError>()
            .Which.Value.Should().BeOfType<InvalidQuantity>().Which.Should().Be(new InvalidQuantity(id, -1));
        order.OrderLines.Should().BeEmpty();
    }

    [Fact]
    public void ReplaceLines_ShouldKeepTheExistingLine_WhenOnlyItsQuantityChanges()
    {
        var id = Fake.Random.Int(1);
        var order = Order.Create([new(id, 2)]).Value.Should().BeOfType<Order>().Which;
        var existing = order.OrderLines.Single();

        order.ReplaceLines([new(id, 5)]).Value.Should().BeOfType<OrderLinesReplaced>();

        order.OrderLines.Should().ContainSingle().Which.Should().BeSameAs(existing);
        existing.Quantity.Value.Should().Be(5);
    }

    [Fact]
    public void ReplaceLines_ShouldRemoveOmittedProducts_WhenReplacingTheLinesSection()
    {
        var kept = Fake.Random.Int(1, 1000);
        var removed = Fake.Random.Int(1001, 2000);
        var order = Order.Create([new(kept, 5), new(removed, 1)]).Value.Should().BeOfType<Order>().Which;

        order.ReplaceLines([new(kept, 2), new(kept, 1)]).Value.Should().BeOfType<OrderLinesReplaced>();

        var line = order.OrderLines.Should().ContainSingle().Which;
        line.ProductId.Value.Should().Be(kept);
        line.Quantity.Value.Should().Be(3);
    }
}
