using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceVerdict : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref");

            migrationBuilder.AddColumn<int>(
                name: "service_authenticity",
                table: "message_ref",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "service_key",
                table: "message_ref",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "service_reason",
                table: "message_ref",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref",
                sql: "state <> 4 OR (sender_name = '' AND sender_address = '' AND subject = '' AND chat_thread_ts IS NULL AND internet_message_id IS NULL AND chat_context IS NULL AND service_key IS NULL AND service_authenticity = 0 AND service_reason IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_service_key_matches_authenticity",
                table: "message_ref",
                sql: "(service_key IS NULL) = (service_authenticity = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_service_reason_only_verified",
                table: "message_ref",
                sql: "service_reason IS NULL OR service_authenticity = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_service_key_matches_authenticity",
                table: "message_ref");

            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_service_reason_only_verified",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "service_authenticity",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "service_key",
                table: "message_ref");

            migrationBuilder.DropColumn(
                name: "service_reason",
                table: "message_ref");

            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref",
                sql: "state <> 4 OR (sender_name = '' AND sender_address = '' AND subject = '' AND chat_thread_ts IS NULL AND internet_message_id IS NULL AND chat_context IS NULL)");
        }
    }
}
