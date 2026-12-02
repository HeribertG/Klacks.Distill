using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAssistantPseudonymizeSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "assistant_pseudonymize",
                table: "distill_setting");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "assistant_pseudonymize",
                table: "distill_setting",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }
    }
}
