using System;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RecoveryRestriction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event");

            migrationBuilder.AddColumn<bool>(
                name: "recovery_restricted",
                table: "owner_session",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                $"UPDATE owner_session SET recovery_restricted = true WHERE auth_method = {(short)OwnerAuthMethod.PasswordRecoveryCode}");

            migrationBuilder.AddColumn<DateTime>(
                name: "untrusted_until_utc",
                table: "owner_passkey",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "pending_security_change",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    effective_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pending_security_change", x => x.id);
                    table.CheckConstraint("ck_pending_security_change_kind", "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)");
                    table.CheckConstraint("ck_pending_security_change_times", "effective_utc > requested_utc");
                    table.ForeignKey(
                        name: "fk_pending_security_change_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event",
                sql: "outcome IN (0, 1, 2)");

            migrationBuilder.CreateIndex(
                name: "ix_pending_security_change_kind_target_id",
                table: "pending_security_change",
                columns: new[] { "kind", "target_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pending_security_change_owner_id",
                table: "pending_security_change",
                column: "owner_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE kind = 23 OR outcome = 2;");

            migrationBuilder.DropTable(
                name: "pending_security_change");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event");

            migrationBuilder.DropColumn(
                name: "recovery_restricted",
                table: "owner_session");

            migrationBuilder.DropColumn(
                name: "untrusted_until_utc",
                table: "owner_passkey");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_outcome",
                table: "sign_in_event",
                sql: "outcome IN (0, 1)");
        }
    }
}
