using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecoveryReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pending_security_change_kind",
                table: "pending_security_change");

            migrationBuilder.AddColumn<DateTime>(
                name: "effective_utc",
                table: "sign_in_event",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "reminders_sent",
                table: "pending_security_change",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event",
                sql: "outcome IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pending_security_change_kind",
                table: "pending_security_change",
                sql: "kind IN (2, 11, 12, 13, 17, 18)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE outcome = 3;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pending_security_change_kind",
                table: "pending_security_change");

            migrationBuilder.DropColumn(
                name: "effective_utc",
                table: "sign_in_event");

            migrationBuilder.DropColumn(
                name: "reminders_sent",
                table: "pending_security_change");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event",
                sql: "outcome IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pending_security_change_kind",
                table: "pending_security_change",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)");
        }
    }
}
