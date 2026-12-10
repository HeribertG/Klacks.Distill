using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SpeechGlossaryAndAiCorrection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ai_correction",
                table: "speech_setting",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "speech_glossary_entry",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    term = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    mishearings = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_speech_glossary_entry", x => x.id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "speech_glossary_entry");

            migrationBuilder.DropColumn(
                name: "ai_correction",
                table: "speech_setting");
        }
    }
}
