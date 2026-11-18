using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    public partial class AddRequestCompletedDate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedDate",
                table: "Requests",
                type: "TEXT",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletedDate",
                table: "Requests");
        }
    }
}
