using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChannelVault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "channel_vault",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    vault_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_version = table.Column<int>(type: "integer", nullable: false),
                    kdf_iterations = table.Column<int>(type: "integer", nullable: true),
                    kdf_salt = table.Column<byte[]>(type: "bytea", nullable: true),
                    wrap_iv = table.Column<byte[]>(type: "bytea", nullable: true),
                    wrapped_key = table.Column<byte[]>(type: "bytea", nullable: true),
                    pairing_code_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: true),
                    pairing_code_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    pairing_code_failures = table.Column<int>(type: "integer", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_channel_vault", x => x.id);
                    table.CheckConstraint("ck_channel_vault_key_material", "(key_version = 0 AND kdf_iterations IS NULL AND kdf_salt IS NULL AND wrap_iv IS NULL AND wrapped_key IS NULL) OR (key_version > 0 AND kdf_iterations IS NOT NULL AND kdf_iterations BETWEEN 600000 AND 10000000 AND kdf_salt IS NOT NULL AND octet_length(kdf_salt) = 16 AND wrap_iv IS NOT NULL AND octet_length(wrap_iv) = 12 AND wrapped_key IS NOT NULL AND octet_length(wrapped_key) = 48)");
                    table.CheckConstraint("ck_channel_vault_pairing_code", "(pairing_code_hash IS NULL) = (pairing_code_expires_utc IS NULL) AND pairing_code_failures BETWEEN 0 AND 5");
                    table.CheckConstraint("ck_channel_vault_single_row", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "vault_device",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    origin = table.Column<string>(type: "character varying(51)", maxLength: 51, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vault_device", x => x.id);
                    table.CheckConstraint("ck_vault_device_name", "char_length(name) BETWEEN 1 AND 60");
                    table.CheckConstraint("ck_vault_device_origin", "origin ~ '^chrome-extension://[a-p]{32}$'");
                });

            migrationBuilder.CreateTable(
                name: "vault_entry",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    iv = table.Column<byte[]>(type: "bytea", nullable: true),
                    ciphertext = table.Column<byte[]>(type: "bytea", nullable: true),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vault_entry", x => x.id);
                    table.CheckConstraint("ck_vault_entry_ciphertext", "(version = 0 AND iv IS NULL AND ciphertext IS NULL) OR (version > 0 AND iv IS NOT NULL AND octet_length(iv) = 12 AND ciphertext IS NOT NULL AND octet_length(ciphertext) BETWEEN 17 AND 4096)");
                    table.CheckConstraint("ck_vault_entry_service_key", "service_key IN ('github', 'facebook', 'instagram', 'linkedin', 'reddit', 'discord', 'tiktok', 'snapchat', 'quora', 'pinterest', 'tumblr', 'teams', 'slack', 'mastodon', 'misskey', 'hackernews', 'discourse')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_vault_device_token_hash",
                table: "vault_device",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vault_entry_service_key",
                table: "vault_entry",
                column: "service_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "channel_vault");

            migrationBuilder.DropTable(
                name: "vault_device");

            migrationBuilder.DropTable(
                name: "vault_entry");
        }
    }
}
