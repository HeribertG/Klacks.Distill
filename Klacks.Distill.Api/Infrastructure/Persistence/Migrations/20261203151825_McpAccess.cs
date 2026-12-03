using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class McpAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "mcp_access_token",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    display_suffix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    access_mode = table.Column<short>(type: "smallint", nullable: false),
                    masking = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    oauth_grant_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_access_token", x => x.id);
                    table.CheckConstraint("ck_mcp_access_token_access_mode", "access_mode IN (0, 1)");
                    table.CheckConstraint("ck_mcp_access_token_expiry", "expires_utc > created_utc");
                    table.CheckConstraint("ck_mcp_access_token_kind", "kind IN (0, 1)");
                    table.CheckConstraint("ck_mcp_access_token_label", "char_length(label) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_mcp_access_token_masking", "masking IN (0, 1)");
                    table.ForeignKey(
                        name: "fk_mcp_access_token_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mcp_setting",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_setting", x => x.id);
                    table.CheckConstraint("ck_mcp_setting_single_row", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "mcp_call_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    token_id = table.Column<Guid>(type: "uuid", nullable: true),
                    method = table.Column<short>(type: "smallint", nullable: false),
                    tool = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    result_chars = table.Column<int>(type: "integer", nullable: false),
                    masked = table.Column<bool>(type: "boolean", nullable: false),
                    protocol_era = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_call_log", x => x.id);
                    table.CheckConstraint("ck_mcp_call_log_method", "method IN (0, 1, 2, 3, 4, 5)");
                    table.CheckConstraint("ck_mcp_call_log_outcome", "outcome IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10)");
                    table.CheckConstraint("ck_mcp_call_log_protocol_era", "protocol_era IN (0, 1)");
                    table.CheckConstraint("ck_mcp_call_log_sizes", "duration_ms >= 0 AND result_chars >= 0");
                    table.ForeignKey(
                        name: "fk_mcp_call_log_mcp_access_token_token_id",
                        column: x => x.token_id,
                        principalTable: "mcp_access_token",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_mcp_access_token_owner_id",
                table: "mcp_access_token",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_access_token_token_hash",
                table: "mcp_access_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mcp_call_log_occurred_utc",
                table: "mcp_call_log",
                column: "occurred_utc");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_call_log_token_id_occurred_utc",
                table: "mcp_call_log",
                columns: new[] { "token_id", "occurred_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcp_call_log");

            migrationBuilder.DropTable(
                name: "mcp_setting");

            migrationBuilder.DropTable(
                name: "mcp_access_token");
        }
    }
}
