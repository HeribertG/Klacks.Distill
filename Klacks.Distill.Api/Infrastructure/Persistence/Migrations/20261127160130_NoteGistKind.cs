using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NoteGistKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "gist_kind",
                table: "message_note",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                "UPDATE message_note SET gist_kind = CASE WHEN gist IN ('preview.photo', 'preview.file', 'preview.voice', 'preview.video', " +
                "'preview.sticker', 'preview.poll', 'preview.location', 'preview.other') THEN 3 ELSE 2 END WHERE without_ai = true");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_note_gist_kind_matches_ai",
                table: "message_note",
                sql: "(without_ai = false AND gist_kind = 0) OR (without_ai = true AND gist_kind <> 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_note_gist_kind_matches_ai",
                table: "message_note");

            migrationBuilder.DropColumn(
                name: "gist_kind",
                table: "message_note");
        }
    }
}
