using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierRequestVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVerificationSubmission",
                table: "SupplierJobEntries",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "PendingVerificationAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByEmployeeId",
                table: "Requests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "Requests",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Match EF SQLite's canonical GUID representation for existing rows.
            migrationBuilder.Sql("UPDATE Requests SET Version = lower(hex(randomblob(16))); ");
            migrationBuilder.Sql("UPDATE Requests SET Version = upper(substr(Version,1,8) || '-' || substr(Version,9,4) || '-' || substr(Version,13,4) || '-' || substr(Version,17,4) || '-' || substr(Version,21,12));");

            migrationBuilder.CreateTable(
                name: "RequestVerificationDecisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RequestId = table.Column<int>(type: "INTEGER", nullable: false),
                    SubmissionId = table.Column<int>(type: "INTEGER", nullable: false),
                    EmployeeId = table.Column<string>(type: "TEXT", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Decision = table.Column<int>(type: "INTEGER", nullable: false),
                    ReturnReason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestVerificationDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequestVerificationDecisions_AspNetUsers_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestVerificationDecisions_Requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "Requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RequestVerificationDecisions_SupplierJobEntries_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "SupplierJobEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Requests_VerifiedByEmployeeId",
                table: "Requests",
                column: "VerifiedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestVerificationDecisions_EmployeeId",
                table: "RequestVerificationDecisions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestVerificationDecisions_RequestId",
                table: "RequestVerificationDecisions",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestVerificationDecisions_SubmissionId",
                table: "RequestVerificationDecisions",
                column: "SubmissionId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Requests_AspNetUsers_VerifiedByEmployeeId",
                table: "Requests",
                column: "VerifiedByEmployeeId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Requests_AspNetUsers_VerifiedByEmployeeId",
                table: "Requests");

            migrationBuilder.DropTable(
                name: "RequestVerificationDecisions");

            migrationBuilder.DropIndex(
                name: "IX_Requests_VerifiedByEmployeeId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "IsVerificationSubmission",
                table: "SupplierJobEntries");

            migrationBuilder.DropColumn(
                name: "PendingVerificationAt",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "VerifiedByEmployeeId",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Requests");
        }
    }
}
