using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddMaintenanceAutoRouting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CoverageType",
                table: "SupplierContracts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "ContractId",
                table: "Requests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CostApprovedAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CostApprovedBy",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CoverageType",
                table: "Requests",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InternalNotes",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhotoKeys",
                table: "Requests",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<decimal>(
                name: "QuotationAmount",
                table: "Requests",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationDescription",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Requests_ContractId",
                table: "Requests",
                column: "ContractId");

            migrationBuilder.AddForeignKey(
                name: "FK_Requests_Contract_ContractId",
                table: "Requests",
                column: "ContractId",
                principalTable: "Contract",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Requests_Contract_ContractId",
                table: "Requests");

            migrationBuilder.DropIndex(
                name: "IX_Requests_ContractId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "CoverageType",
                table: "SupplierContracts");

            migrationBuilder.DropColumn(
                name: "ContractId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "CostApprovedAt",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "CostApprovedBy",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "CoverageType",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "InternalNotes",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "PhotoKeys",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "QuotationAmount",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "QuotationDescription",
                table: "Requests");
        }
    }
}
