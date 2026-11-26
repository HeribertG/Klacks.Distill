using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LlmSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "llm_model_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    api_model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_setting", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "llm_provider_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    protected_api_key = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    api_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requires_api_key = table.Column<bool>(type: "boolean", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_provider_setting", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_is_default",
                table: "llm_model_setting",
                column: "is_default",
                unique: true,
                filter: "\"is_default\" = true");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_model_id",
                table: "llm_model_setting",
                column: "model_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_llm_provider_setting_provider_id",
                table: "llm_provider_setting",
                column: "provider_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "llm_model_setting");

            migrationBuilder.DropTable(
                name: "llm_provider_setting");
        }
    }
}
