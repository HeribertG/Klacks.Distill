using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SignInThrottleAndLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auth_throttle",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    window_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    locked_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    lock_level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_throttle", x => x.key);
                    table.CheckConstraint("ck_auth_throttle_counts", "failures >= 0 AND lock_level >= 0");
                });

            migrationBuilder.CreateTable(
                name: "sign_in_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    method = table.Column<short>(type: "smallint", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sign_in_event", x => x.id);
                    table.CheckConstraint("ck_sign_in_event_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_sign_in_event_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_sign_in_event_kind", "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)");
                    table.CheckConstraint("ck_sign_in_event_method", "method IS NULL OR method IN (0)");
                    table.CheckConstraint("ck_sign_in_event_outcome", "outcome IN (0, 1)");
                });

            migrationBuilder.CreateIndex(
                name: "ix_sign_in_event_occurred_utc",
                table: "sign_in_event",
                column: "occurred_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auth_throttle");

            migrationBuilder.DropTable(
                name: "sign_in_event");
        }
    }
}
