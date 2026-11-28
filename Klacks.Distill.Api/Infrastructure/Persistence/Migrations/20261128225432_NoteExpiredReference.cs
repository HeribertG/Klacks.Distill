using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NoteExpiredReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref",
                sql: "state <> 4 OR (sender_name = '' AND sender_address = '' AND subject = '' AND chat_thread_ts IS NULL AND internet_message_id IS NULL AND chat_context IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_message_ref_expired_holds_no_text",
                table: "message_ref");
        }
    }
}
