using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LlmModelSyncLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "llm_model_sync_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    synced_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    new_models_count = table.Column<int>(type: "integer", nullable: false),
                    failed_models_count = table.Column<int>(type: "integer", nullable: false),
                    deactivated_models_count = table.Column<int>(type: "integer", nullable: false),
                    new_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    failed_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    deactivated_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    model_test_results = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_sync_log", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_sync_log_synced_utc",
                table: "llm_model_sync_log",
                column: "synced_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "llm_model_sync_log");
        }
    }
}
