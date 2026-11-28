using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FailingMailCounter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "failing_mail_external_id",
                table: "source_account",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "failing_mail_passes",
                table: "source_account",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "failing_mail_external_id",
                table: "source_account");

            migrationBuilder.DropColumn(
                name: "failing_mail_passes",
                table: "source_account");
        }
    }
}
