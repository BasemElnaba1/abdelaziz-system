using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyMaintenanceWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SupplierReviewedAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WorkStartedAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);
            // Preserve completed history, and move outstanding work into the single approval/start path.
            // Existing estimates are retained; no historical approval or work dates are invented.
            migrationBuilder.Sql("""
                UPDATE Requests SET CompletedAt = CompletedDate, State = 4, PendingVerificationAt = NULL
                WHERE State IN (3, 4);
                UPDATE Requests SET SupplierReviewedAt =
                    (SELECT MIN(OccurredAt) FROM RequestEvents WHERE RequestId = Requests.Id
                     AND Action IN ('Quotation submitted', 'Cost submitted'))
                WHERE QuotationAmount IS NOT NULL;
                UPDATE Requests SET State = CASE WHEN CostApprovedAt IS NOT NULL THEN 7 ELSE 13 END,
                    PendingVerificationAt = NULL
                WHERE State NOT IN (3, 4, 8) AND SupplierId IS NOT NULL AND QuotationAmount IS NOT NULL;
                UPDATE Requests SET State = 9, PendingVerificationAt = NULL
                WHERE State NOT IN (3, 4, 8) AND SupplierId IS NOT NULL AND QuotationAmount IS NULL;
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "SupplierReviewedAt",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "WorkStartedAt",
                table: "Requests");
        }
    }
}
