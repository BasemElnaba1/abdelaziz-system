using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HossamFullAuth.Migrations
{
    /// <inheritdoc />
    public partial class FixLegacyChequeConcurrencyAndAddBankReceiptAttachment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BankReceiptAttachment",
                table: "ChequeBankBatch",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            // The original concurrency-token backfill used lower(hex(randomblob(16))).
            // EF's SQLite Guid converter compares canonical GUID text, so legacy
            // 32-character values could be read but never matched by an UPDATE.
            migrationBuilder.Sql(
                "UPDATE Cheque SET Version = upper(" +
                "substr(Version, 1, 8) || '-' || " +
                "substr(Version, 9, 4) || '-' || " +
                "substr(Version, 13, 4) || '-' || " +
                "substr(Version, 17, 4) || '-' || " +
                "substr(Version, 21, 12)) " +
                "WHERE length(Version) = 32 AND instr(Version, '-') = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BankReceiptAttachment",
                table: "ChequeBankBatch");
        }
    }
}
