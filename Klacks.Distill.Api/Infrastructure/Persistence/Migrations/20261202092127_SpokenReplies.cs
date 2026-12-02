using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpokenReplies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "reply_voice",
                table: "speech_setting",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "supertonic:F1");

            migrationBuilder.AddColumn<bool>(
                name: "spoken_replies",
                table: "speech_setting",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_speech_setting_reply_voice",
                table: "speech_setting",
                sql: "reply_voice IN ('supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5', 'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_speech_setting_reply_voice",
                table: "speech_setting");

            migrationBuilder.DropColumn(
                name: "reply_voice",
                table: "speech_setting");

            migrationBuilder.DropColumn(
                name: "spoken_replies",
                table: "speech_setting");
        }
    }
}
