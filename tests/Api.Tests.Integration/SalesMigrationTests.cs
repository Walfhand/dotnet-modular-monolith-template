using Api.Infrastructure.Persistence;
using Api.Tests.Integration.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Api.Tests.Integration;

public sealed class SalesMigrationTests(IntegrationTestFixture fixture) : BaseIntegrationTest(fixture)
{
    [Fact]
    public async Task SalesMigration_ShouldPreserveOrdersAndLineIds_WhenUpgradingAndRollingBack()
    {
        var connection = new NpgsqlConnectionStringBuilder(Fixture.ConnectionString) { Database = "migration_test" };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection.ConnectionString)
            .UseSnakeCaseNamingConvention().Options;
        await using var db = new AppDbContext(options);
        var migrations = db.GetService<IMigrator>();
        const string initial = "20260204170657_Init";
        await migrations.MigrateAsync(initial);
        var id = Fake.Random.Guid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO dbo."order" (id, is_deleted, version) VALUES ({id}, false, 3);
            INSERT INTO dbo.order_line (order_id, product_id, quantity) VALUES ({id}, 7, 2);
            """);
        await migrations.MigrateAsync("SalesModule");
        var version = await db.Database.SqlQuery<long>($"SELECT version AS \"Value\" FROM sales.orders WHERE id = {id}").SingleAsync();
        version.Should().Be(3);
        await db.Database.ExecuteSqlAsync($"INSERT INTO sales.order_lines (order_id, product_id, quantity) VALUES ({id}, 9, 4)");
        await migrations.MigrateAsync(initial);
        var ids = await db.Database.SqlQuery<int>($"SELECT id AS \"Value\" FROM dbo.order_line WHERE order_id = {id} ORDER BY id").ToArrayAsync();
        ids.Should().Equal(1, 2);
    }
}
