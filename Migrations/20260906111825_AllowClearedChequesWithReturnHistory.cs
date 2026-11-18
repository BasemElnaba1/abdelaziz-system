using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AllowClearedChequesWithReturnHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NULL) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND (ReturnedDate IS NULL OR (ReturnedDate <= DateOfCollect AND ReturnReason <> ''))) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Cheque_Workflow",
                table: "Cheque",
                sql: "(Status = 0 AND ReturnedDate IS NULL) OR (Status = 1 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NULL) OR (Status = 2 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NOT NULL AND ReturnedDate IS NULL) OR (Status = 3 AND DateInsideAccount IS NOT NULL AND DateOfCollect IS NULL AND ReturnedDate IS NOT NULL AND ReturnReason <> '')");
        }
    }
}
