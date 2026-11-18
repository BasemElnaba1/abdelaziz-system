using HossamFullAuth.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20260820144630_AddPaymentObligationPeriods")]
public sealed class AddPaymentObligationPeriods : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "ObligationPeriodEnd",
            table: "Payment",
            type: "TEXT",
            nullable: true);
        migrationBuilder.AddColumn<DateTime>(
            name: "ObligationPeriodStart",
            table: "Payment",
            type: "TEXT",
            nullable: true);

        // Settled legacy rows may contain a collection date in Payment.Date. Only
        // pending rows retain a due date that is safe to backfill without guessing.
        migrationBuilder.Sql(
            "UPDATE Payment SET ObligationPeriodStart = date(Date), ObligationPeriodEnd = date(Date) " +
            "WHERE State = 1;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ObligationPeriodEnd", table: "Payment");
        migrationBuilder.DropColumn(name: "ObligationPeriodStart", table: "Payment");
    }
}
