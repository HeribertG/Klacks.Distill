using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TotpAndRecoveryCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.AddColumn<string>(
                name: "protected_totp_secret",
                table: "owner_account",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "totp_enrolled_utc",
                table: "owner_account",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "totp_last_step",
                table: "owner_account",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "owner_recovery_code",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_recovery_code", x => x.id);
                    table.ForeignKey(
                        name: "fk_owner_recovery_code_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_account_totp",
                table: "owner_account",
                sql: "(protected_totp_secret IS NULL AND totp_enrolled_utc IS NULL AND totp_last_step IS NULL) OR (protected_totp_secret IS NOT NULL AND totp_enrolled_utc IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_owner_recovery_code_owner_id",
                table: "owner_recovery_code",
                column: "owner_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_recovery_code");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_account_totp",
                table: "owner_account");

            migrationBuilder.DropColumn(
                name: "protected_totp_secret",
                table: "owner_account");

            migrationBuilder.DropColumn(
                name: "totp_enrolled_utc",
                table: "owner_account");

            migrationBuilder.DropColumn(
                name: "totp_last_step",
                table: "owner_account");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0)");
        }
    }
}
