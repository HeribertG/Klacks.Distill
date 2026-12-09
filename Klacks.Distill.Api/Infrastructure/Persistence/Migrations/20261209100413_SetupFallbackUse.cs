using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SetupFallbackUse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "setup_fallback_use",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    playbook_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    error = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    reason = table.Column<int>(type: "integer", nullable: false),
                    uses = table.Column<int>(type: "integer", nullable: false),
                    last_used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_setup_fallback_use", x => x.id);
                    table.CheckConstraint("ck_setup_fallback_use_kind", "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8)");
                    table.CheckConstraint("ck_setup_fallback_use_reason", "reason IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_setup_fallback_use_uses", "uses > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_setup_fallback_use_key",
                table: "setup_fallback_use",
                columns: new[] { "kind", "playbook_key", "error", "reason" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "setup_fallback_use");
        }
    }
}
