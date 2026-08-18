using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerPortalAndProjectOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApplicationUserId",
                table: "Owner",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PortalAccessEnabled",
                table: "Owner",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ProjectOwners",
                columns: table => new
                {
                    ProjectId = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerId = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnershipPercentage = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectOwners", x => new { x.ProjectId, x.OwnerId });
                    table.CheckConstraint("CK_ProjectOwner_OwnershipPercentage", "OwnershipPercentage > 0 AND OwnershipPercentage <= 100");
                    table.ForeignKey(
                        name: "FK_ProjectOwners_Owner_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Owner",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectOwners_Project_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Project",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve the meaning of the legacy single-owner relationship. Existing
            // projects had only one possible owner, so those links represented full
            // ownership until percentages are explicitly adjusted by an administrator.
            migrationBuilder.Sql(
                """
                INSERT INTO ProjectOwners (ProjectId, OwnerId, OwnershipPercentage)
                SELECT Id, OwnerId, 100
                FROM Project
                WHERE OwnerId IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Owner_ApplicationUserId",
                table: "Owner",
                column: "ApplicationUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectOwners_OwnerId",
                table: "ProjectOwners",
                column: "OwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Owner_AspNetUsers_ApplicationUserId",
                table: "Owner",
                column: "ApplicationUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Owner_AspNetUsers_ApplicationUserId",
                table: "Owner");

            migrationBuilder.DropTable(
                name: "ProjectOwners");

            migrationBuilder.DropIndex(
                name: "IX_Owner_ApplicationUserId",
                table: "Owner");

            migrationBuilder.DropColumn(
                name: "ApplicationUserId",
                table: "Owner");

            migrationBuilder.DropColumn(
                name: "PortalAccessEnabled",
                table: "Owner");
        }
    }
}
