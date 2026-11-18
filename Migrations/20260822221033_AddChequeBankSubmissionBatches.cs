using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddChequeBankSubmissionBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ChequeBankBatchId",
                table: "Cheque",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChequeBankBatch",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    BatchNumber = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    SubmissionDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    BankReceiptReference = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    BankReceiptDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    BankAccountsId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChequeBankBatch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChequeBankBatch_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeBankBatch_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeBankBatch_BankAccount_BankAccountsId",
                        column: x => x.BankAccountsId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cheque_ChequeBankBatchId",
                table: "Cheque",
                column: "ChequeBankBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeBankBatch_BankAccountsId",
                table: "ChequeBankBatch",
                column: "BankAccountsId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeBankBatch_BatchNumber",
                table: "ChequeBankBatch",
                column: "BatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChequeBankBatch_CreatedByUser",
                table: "ChequeBankBatch",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeBankBatch_UpdatedByUser",
                table: "ChequeBankBatch",
                column: "UpdatedByUser");

            migrationBuilder.AddForeignKey(
                name: "FK_Cheque_ChequeBankBatch_ChequeBankBatchId",
                table: "Cheque",
                column: "ChequeBankBatchId",
                principalTable: "ChequeBankBatch",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Cheque_ChequeBankBatch_ChequeBankBatchId",
                table: "Cheque");

            migrationBuilder.DropTable(
                name: "ChequeBankBatch");

            migrationBuilder.DropIndex(
                name: "IX_Cheque_ChequeBankBatchId",
                table: "Cheque");

            migrationBuilder.DropColumn(
                name: "ChequeBankBatchId",
                table: "Cheque");
        }
    }
}
