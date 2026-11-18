using HossamFullAuth.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260820144629_AddFinancialConcurrencyTokens")]
public sealed class AddFinancialConcurrencyTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "Payment", "Expenses", "Deposit", "Contract", "Cheque", "BankAccount" })
        {
            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: table,
                type: "TEXT",
                nullable: false,
                defaultValue: Guid.Empty);
            migrationBuilder.Sql($"UPDATE {table} SET Version = lower(hex(randomblob(16)));");
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var table in new[] { "Payment", "Expenses", "Deposit", "Contract", "Cheque", "BankAccount" })
            migrationBuilder.DropColumn(name: "Version", table: table);
    }
}
