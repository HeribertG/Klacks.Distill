using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkedDeviceSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.AddColumn<int>(
                name: "notice",
                table: "message_note",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "linked_device_key",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    protected_key = table.Column<string>(type: "text", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_linked_device_key", x => x.id);
                    table.CheckConstraint("ck_linked_device_key_single_row", "id = 1");
                });

            migrationBuilder.CreateIndex(
                name: "ix_source_account_linked_device_user",
                table: "source_account",
                columns: new[] { "kind", "external_user_id" },
                unique: true,
                filter: "\"kind\" IN (3, 4)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3) OR (kind = 3 AND auth_kind = 4) OR (kind = 4 AND auth_kind = 4)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_linked_device_ids",
                table: "source_account",
                sql: "kind NOT IN (3, 4) OR coalesce(external_user_id, '') ~ '^[A-Z2-7]{26}$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_linked_device_mode",
                table: "source_account",
                sql: "kind NOT IN (3, 4) OR processing_mode = 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_linked_device_no_backlog",
                table: "source_account",
                sql: "kind NOT IN (3, 4) OR (chat_backlog_boundary_utc IS NULL AND chat_backlog_taken = 0 AND chat_backlog_closed_utc IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_linked_device_excluded",
                table: "message_ref",
                sql: "platform NOT IN (5, 6) OR excluded_from_ai = true");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM message_note WHERE message_ref_id IN (SELECT r.id FROM message_ref r JOIN source_account a ON a.id = r.source_account_id WHERE a.kind IN (3, 4));");
            migrationBuilder.Sql("DELETE FROM message_ref WHERE source_account_id IN (SELECT id FROM source_account WHERE kind IN (3, 4));");
            migrationBuilder.Sql("DELETE FROM chat_cursor WHERE source_account_id IN (SELECT id FROM source_account WHERE kind IN (3, 4));");
            migrationBuilder.Sql("DELETE FROM source_account WHERE kind IN (3, 4);");

            migrationBuilder.DropTable(
                name: "linked_device_key");

            migrationBuilder.DropIndex(
                name: "ix_source_account_linked_device_user",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_linked_device_ids",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_linked_device_mode",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_linked_device_no_backlog",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_linked_device_excluded",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "notice",
                table: "message_note");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2) OR (kind = 2 AND auth_kind = 3)");
        }
    }
}
