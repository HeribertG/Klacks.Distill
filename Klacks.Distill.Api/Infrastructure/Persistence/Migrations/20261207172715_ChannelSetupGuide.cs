using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChannelSetupGuide : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "channel_setup_choice",
                columns: table => new
                {
                    kind = table.Column<int>(type: "integer", nullable: false),
                    skipped = table.Column<bool>(type: "boolean", nullable: false),
                    chosen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_channel_setup_choice", x => x.kind);
                    table.CheckConstraint("ck_channel_setup_choice_kind", "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8)");
                });

            migrationBuilder.CreateTable(
                name: "channel_setup_guide",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<int>(type: "integer", nullable: false),
                    auto_opened_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_channel_setup_guide", x => x.id);
                    table.CheckConstraint("ck_channel_setup_guide_single_row", "id = 1");
                    table.CheckConstraint("ck_channel_setup_guide_state", "state IN (0, 1, 2, 3, 4)");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "channel_setup_choice");

            migrationBuilder.DropTable(
                name: "channel_setup_guide");
        }
    }
}
