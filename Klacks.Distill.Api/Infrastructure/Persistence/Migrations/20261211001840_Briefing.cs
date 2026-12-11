using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Briefing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "briefing",
                table: "message_note",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "briefing_pause_hours",
                table: "distill_setting",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "briefing_sentence",
                table: "distill_setting",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "briefing_mark",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_briefing_mark", x => x.id);
                    table.CheckConstraint("ck_briefing_mark_single_row", "id = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "briefing_mark");

            migrationBuilder.DropColumn(
                name: "briefing",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "briefing_pause_hours",
                table: "distill_setting");

            migrationBuilder.DropColumn(
                name: "briefing_sentence",
                table: "distill_setting");
        }
    }
}
