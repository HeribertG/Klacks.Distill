using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DistillSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "distill_setting",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    note_language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    daily_token_budget = table.Column<int>(type: "integer", nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_distill_setting", x => x.id);
                    table.CheckConstraint("ck_distill_setting_single_row", "id = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "distill_setting");
        }
    }
}
