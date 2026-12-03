using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropSpeechAddressAndKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "local_stt_url",
                table: "speech_setting");

            migrationBuilder.DropColumn(
                name: "protected_api_key",
                table: "speech_setting");

            migrationBuilder.AlterColumn<bool>(
                name: "spoken_replies",
                table: "speech_setting",
                type: "boolean",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldDefaultValue: true);

            migrationBuilder.AlterColumn<string>(
                name: "reply_voice",
                table: "speech_setting",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16,
                oldDefaultValue: "supertonic:F1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "spoken_replies",
                table: "speech_setting",
                type: "boolean",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "reply_voice",
                table: "speech_setting",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "supertonic:F1",
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "local_stt_url",
                table: "speech_setting",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "protected_api_key",
                table: "speech_setting",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);
        }
    }
}
