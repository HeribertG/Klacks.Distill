using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChatBacklogBoundary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "chat_backlog_boundary_utc",
                table: "source_account",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "chat_backlog_closed_utc",
                table: "source_account",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "chat_backlog_taken",
                table: "source_account",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                "UPDATE source_account AS account SET chat_backlog_boundary_utc = date_trunc('second', account.created_utc) - interval '120 seconds', " +
                "chat_backlog_closed_utc = now(), " +
                "chat_backlog_taken = (SELECT count(*) FROM message_ref AS message " +
                "WHERE message.source_account_id = account.id AND message.received_utc <= date_trunc('second', account.created_utc) - interval '120 seconds') " +
                "WHERE account.kind = 1 AND (EXISTS (SELECT 1 FROM chat_cursor AS stored_cursor WHERE stored_cursor.source_account_id = account.id) " +
                "OR EXISTS (SELECT 1 FROM message_ref AS message WHERE message.source_account_id = account.id))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "chat_backlog_boundary_utc",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "chat_backlog_closed_utc",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "chat_backlog_taken",
                table: "source_account");
        }
    }
}
