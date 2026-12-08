using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SourceReadStateDeleted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note",
                sql: "(source_read_state IN (2, 3, 4)) = (source_read_utc IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note");

            migrationBuilder.Sql("UPDATE message_note SET source_read_state = 3 WHERE source_read_state = 4;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_note_source_read_utc_matches_state",
                table: "message_note",
                sql: "(source_read_state IN (2, 3)) = (source_read_utc IS NOT NULL)");
        }
    }
}
