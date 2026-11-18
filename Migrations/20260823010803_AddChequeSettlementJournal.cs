using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddChequeSettlementJournal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChequeSettlementJournal",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Version = table.Column<Guid>(type: "TEXT", nullable: false),
                    ChequeId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaymentId = table.Column<int>(type: "INTEGER", nullable: false),
                    BankAccountId = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SettlementType = table.Column<int>(type: "INTEGER", nullable: false),
                    SettlementDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreateDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedByUser = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedByUser = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChequeSettlementJournal", x => x.Id);
                    table.CheckConstraint("CK_ChequeSettlementJournal_Amount", "Amount > 0");
                    table.CheckConstraint("CK_ChequeSettlementJournal_Type", "SettlementType = 0");
                    table.ForeignKey(
                        name: "FK_ChequeSettlementJournal_AspNetUsers_CreatedByUser",
                        column: x => x.CreatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlementJournal_AspNetUsers_UpdatedByUser",
                        column: x => x.UpdatedByUser,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlementJournal_BankAccount_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlementJournal_Cheque_ChequeId",
                        column: x => x.ChequeId,
                        principalTable: "Cheque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChequeSettlementJournal_Payment_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payment",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlementJournal_BankAccountId",
                table: "ChequeSettlementJournal",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlementJournal_ChequeId",
                table: "ChequeSettlementJournal",
                column: "ChequeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlementJournal_CreatedByUser",
                table: "ChequeSettlementJournal",
                column: "CreatedByUser");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlementJournal_PaymentId",
                table: "ChequeSettlementJournal",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_ChequeSettlementJournal_UpdatedByUser",
                table: "ChequeSettlementJournal",
                column: "UpdatedByUser");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChequeSettlementJournal");
        }
    }
}
