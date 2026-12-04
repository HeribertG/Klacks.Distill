using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OwnerSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "security_stamp",
                table: "owner_account");

            migrationBuilder.CreateTable(
                name: "owner_session",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    auth_method = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    authenticated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    idle_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    absolute_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    created_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_session", x => x.id);
                    table.CheckConstraint("ck_owner_session_auth_method", "auth_method IN (0)");
                    table.CheckConstraint("ck_owner_session_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_owner_session_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_owner_session_expiry", "idle_expires_utc > created_utc AND absolute_expires_utc > created_utc");
                    table.CheckConstraint("ck_owner_session_token_hash", "token_hash ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_owner_session_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_owner_id",
                table: "owner_session",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_token_hash",
                table: "owner_session",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_session");

            migrationBuilder.AddColumn<string>(
                name: "security_stamp",
                table: "owner_account",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");
        }
    }
}
