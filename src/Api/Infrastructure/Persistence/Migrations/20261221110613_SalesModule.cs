using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Api.Infrastructure.Persistence.Migrations;

public partial class _20261221110613_SalesModule : Migration
{
    // EF cannot infer the rename across the change in CLR type and schema.
    // Move the existing tables in place, including the line identity sequence.
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        Move(migrationBuilder, "dbo", "order", "order_line", "sales", "orders", "order_lines");
        migrationBuilder.CreateIndex(
            name: "ix_order_lines_order_id_product_id",
            schema: "sales",
            table: "order_lines",
            columns: new[] { "order_id", "product_id" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("ix_order_lines_order_id_product_id", "order_lines", "sales");
        Move(migrationBuilder, "sales", "orders", "order_lines", "dbo", "order", "order_line");
    }

    private static void Move(MigrationBuilder migration, string from, string orders, string lines,
        string to, string newOrders, string newLines)
    {
        migration.EnsureSchema(to);
        migration.DropForeignKey($"fk_{lines}_{orders}_order_id", lines, from);
        migration.DropPrimaryKey($"pk_{lines}", lines, from);
        migration.DropPrimaryKey($"pk_{orders}", orders, from);
        migration.RenameTable(name: orders, schema: from, newName: newOrders, newSchema: to);
        migration.RenameTable(name: lines, schema: from, newName: newLines, newSchema: to);
        migration.AddPrimaryKey($"pk_{newOrders}", newOrders, "id", to);
        migration.AddPrimaryKey($"pk_{newLines}", newLines, new[] { "order_id", "id" }, to);
        migration.AddForeignKey(name: $"fk_{newLines}_{newOrders}_order_id",
            schema: to, table: newLines, column: "order_id",
            principalSchema: to, principalTable: newOrders, principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
