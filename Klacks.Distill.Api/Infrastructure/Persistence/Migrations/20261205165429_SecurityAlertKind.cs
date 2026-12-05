using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SecurityAlertKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event",
                sql: "kind IN (0, 1, 2, 3, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_notification_event_kind",
                table: "owner_notification_event",
                sql: "kind IN (0, 1, 2, 3)");
        }
    }
}
