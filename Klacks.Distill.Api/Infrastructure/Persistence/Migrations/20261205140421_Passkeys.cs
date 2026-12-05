using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Passkeys : Migration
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

            migrationBuilder.AddColumn<DateTime>(
                name: "passkey_verified_utc",
                table: "owner_session",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "owner_passkey",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    credential_id = table.Column<byte[]>(type: "bytea", maxLength: 1023, nullable: false),
                    public_key = table.Column<byte[]>(type: "bytea", maxLength: 2048, nullable: false),
                    sign_count = table.Column<long>(type: "bigint", nullable: false),
                    aaguid = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    transports = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_passkey", x => x.id);
                    table.CheckConstraint("ck_owner_passkey_values", "octet_length(credential_id) BETWEEN 1 AND 1023 AND sign_count >= 0 AND char_length(label) > 0 AND transports >= 0 AND transports <= 63");
                    table.ForeignKey(
                        name: "fk_owner_passkey_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event",
                sql: "method IS NULL OR method IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session",
                sql: "auth_method IN (0, 1, 2, 3)");

            migrationBuilder.CreateIndex(
                name: "ix_owner_passkey_credential_id",
                table: "owner_passkey",
                column: "credential_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_owner_passkey_owner_id",
                table: "owner_passkey",
                column: "owner_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_passkey");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_method",
                table: "sign_in_event");

            migrationBuilder.DropCheckConstraint(
                name: "ck_owner_session_auth_method",
                table: "owner_session");

            migrationBuilder.DropColumn(
                name: "passkey_verified_utc",
                table: "owner_session");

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
        }
    }
}
