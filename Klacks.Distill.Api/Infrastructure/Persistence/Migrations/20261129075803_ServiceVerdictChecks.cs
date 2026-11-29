using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceVerdictChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_failed_keeps_no_message_id",
                table: "message_ref",
                sql: "service_authenticity <> 2 OR internet_message_id IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_service_authenticity_known",
                table: "message_ref",
                sql: "service_authenticity BETWEEN 0 AND 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_failed_keeps_no_message_id",
                table: "message_ref");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_service_authenticity_known",
                table: "message_ref");
        }
    }
}
