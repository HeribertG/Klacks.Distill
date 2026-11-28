using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NoteState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "step_back_when_read",
                table: "source_account",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "done_utc",
                table: "message_note",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "kept_open_utc",
                table: "message_note",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "source_checked_utc",
                table: "message_note",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "source_read_state",
                table: "message_note",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<DateTime>(
                name: "source_read_utc",
                table: "message_note",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_message_note_not_done",
                table: "message_note",
                column: "message_ref_id",
                filter: "\"done_utc\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note",
                sql: "(source_read_state IN (2, 3)) = (source_read_utc IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_message_note_not_done",
                table: "message_note");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "step_back_when_read",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "done_utc",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "kept_open_utc",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "source_checked_utc",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "source_read_state",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "source_read_utc",
                table: "message_note");
        }
    }
}
