using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TelegramModeChoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_telegram_mode",
                table: "source_account");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE source_account SET processing_mode = 1 WHERE kind = 2 AND processing_mode <> 1;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_telegram_mode",
                table: "source_account",
                sql: "kind <> 2 OR processing_mode = 1");
        }
    }
}
