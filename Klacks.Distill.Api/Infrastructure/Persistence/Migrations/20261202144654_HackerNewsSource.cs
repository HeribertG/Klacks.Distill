using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HackerNewsSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.CreateIndex(
                name: "ix_source_account_hacker_news_user",
                table: "source_account",
                columns: new[] { "kind", "external_user_id" },
                unique: true,
                filter: "\"kind\" = 7");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_hacker_news_ids",
                table: "source_account",
                sql: "kind <> 7 OR (protected_secret = '' AND host = '' AND coalesce(external_user_id, '') ~ '^[A-Za-z0-9_-]{1,32}$' AND user_name = external_user_id)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3) OR (kind = 3 AND auth_kind = 4) OR (kind = 4 AND auth_kind = 4) OR (kind = 5 AND auth_kind = 5) OR (kind = 7 AND auth_kind = 8)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM message_note WHERE message_ref_id IN (SELECT r.id FROM message_ref r JOIN source_account a ON a.id = r.source_account_id WHERE a.kind = 7);");
            migrationBuilder.Sql("DELETE FROM message_ref WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 7);");
            migrationBuilder.Sql("DELETE FROM chat_cursor WHERE source_account_id IN (SELECT id FROM source_account WHERE kind = 7);");
            migrationBuilder.Sql("DELETE FROM source_account WHERE kind = 7;");

            migrationBuilder.DropIndex(
                name: "ix_source_account_hacker_news_user",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_hacker_news_ids",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3) OR (kind = 3 AND auth_kind = 4) OR (kind = 4 AND auth_kind = 4) OR (kind = 5 AND auth_kind = 5)");
        }
    }
}
