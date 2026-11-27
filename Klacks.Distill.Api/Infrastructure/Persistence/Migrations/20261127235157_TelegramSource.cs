using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TelegramSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.AlterColumn<string>(
                name: "protected_secret",
                table: "source_account",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(16000)",
                oldMaxLength: 16000);

            migrationBuilder.AddColumn<int>(
                name: "telegram_api_id",
                table: "source_account",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_source_account_telegram_user",
                table: "source_account",
                columns: new[] { "kind", "external_user_id" },
                unique: true,
                filter: "\"kind\" = 2");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_telegram_ids",
                table: "source_account",
                sql: "kind <> 2 OR (telegram_api_id IS NOT NULL AND telegram_api_id > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_telegram_mode",
                table: "source_account",
                sql: "kind <> 2 OR processing_mode = 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_telegram_excluded",
                table: "message_ref",
                sql: "platform <> 4 OR excluded_from_ai = true");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM message_note WHERE message_ref_id IN (SELECT r.id FROM message_ref r JOIN source_account a ON a.id = r.source_account_id WHERE a.kind = 2);");
            migrationBuilder.Sql("DELETE FROM message_ref WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 2);");
            migrationBuilder.Sql("DELETE FROM chat_cursor WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 2);");
            migrationBuilder.Sql("DELETE FROM source_account WHERE kind = 2;");

            migrationBuilder.DropIndex(
                name: "ix_source_account_telegram_user",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_telegram_ids",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_telegram_mode",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_telegram_excluded",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "telegram_api_id",
                table: "source_account");

            migrationBuilder.AlterColumn<string>(
                name: "protected_secret",
                table: "source_account",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2)");
        }
    }
}
