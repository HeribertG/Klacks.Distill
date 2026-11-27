using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MessengerSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "external_team_id",
                table: "source_account",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "external_user_id",
                table: "source_account",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "notify_preview_enabled",
                table: "source_account",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "processing_mode",
                table: "source_account",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "slack_workspace_url",
                table: "source_account",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "chat_context",
                table: "message_ref",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "chat_thread_ts",
                table: "message_ref",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "excluded_from_ai",
                table: "message_ref",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "without_ai",
                table: "message_note",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "chat_cursor",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cursor_kind = table.Column<int>(type: "integer", nullable: false),
                    conversation_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    thread_ts = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    conversation_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    last_ts = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    last_activity_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_polled_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    follow_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_chat_cursor", x => x.id);
                    table.ForeignKey(
                        name: "fk_chat_cursor_source_account_source_account_id",
                        column: x => x.source_account_id,
                        principalTable: "source_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_source_account_kind_external_team_id_external_user_id",
                table: "source_account",
                columns: new[] { "kind", "external_team_id", "external_user_id" },
                unique: true,
                filter: "\"kind\" = 1");

            migrationBuilder.CreateIndex(
                name: "ix_chat_cursor_source_account_id_cursor_kind_conversation_id_t",
                table: "chat_cursor",
                columns: new[] { "source_account_id", "cursor_kind", "conversation_id", "thread_ts" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM message_note WHERE message_ref_id IN (SELECT r.id FROM message_ref r JOIN source_account a ON a.id = r.source_account_id WHERE a.kind <> 0 OR a.auth_kind NOT IN (0, 1));");
            migrationBuilder.Sql("DELETE FROM message_ref WHERE source_account_id IN (SELECT id FROM source_account WHERE kind <> 0 OR auth_kind NOT IN (0, 1));");
            migrationBuilder.Sql("DELETE FROM chat_cursor WHERE source_account_id IN (SELECT id FROM source_account WHERE kind <> 0 OR auth_kind NOT IN (0, 1));");
            migrationBuilder.Sql("DELETE FROM source_account WHERE kind <> 0 OR auth_kind NOT IN (0, 1);");

            migrationBuilder.DropTable(
                name: "chat_cursor");

            migrationBuilder.DropIndex(
                name: "ix_source_account_kind_external_team_id_external_user_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "external_team_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "external_user_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "notify_preview_enabled",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "processing_mode",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "slack_workspace_url",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "chat_context",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "chat_thread_ts",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "excluded_from_ai",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "without_ai",
                table: "message_note");
        }
    }
}
