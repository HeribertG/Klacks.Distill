using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TelegramHandsOutText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE source_account SET processing_mode = 1 WHERE kind = 2 AND processing_mode <> 1;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_telegram_excluded",
                table: "message_ref");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE message_ref SET excluded_from_ai = true WHERE platform = 4 AND NOT excluded_from_ai;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_telegram_excluded",
                table: "message_ref",
                sql: "platform <> 4 OR excluded_from_ai = true");
        }
    }
}
