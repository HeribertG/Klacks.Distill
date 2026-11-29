using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LlmModelProviderForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DELETE FROM llm_model_setting AS model WHERE NOT EXISTS " +
                "(SELECT 1 FROM llm_provider_setting AS provider WHERE provider.provider_id = model.provider_id);");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_llm_provider_setting_provider_id",
                table: "llm_provider_setting",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_provider_id",
                table: "llm_model_setting",
                column: "provider_id");

            migrationBuilder.AddForeignKey(
                name: "fk_llm_model_setting_llm_provider_setting_provider_id",
                table: "llm_model_setting",
                column: "provider_id",
                principalTable: "llm_provider_setting",
                principalColumn: "provider_id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_llm_model_setting_llm_provider_setting_provider_id",
                table: "llm_model_setting");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_llm_provider_setting_provider_id",
                table: "llm_provider_setting");

            migrationBuilder.DropIndex(
                name: "ix_llm_model_setting_provider_id",
                table: "llm_model_setting");
        }
    }
}
