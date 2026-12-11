using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApprovedPrivateDestinations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.CreateTable(
                name: "approved_private_destination",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    network = table.Column<string>(type: "character varying(49)", maxLength: 49, nullable: false),
                    port = table.Column<int>(type: "integer", nullable: true),
                    note = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_approved_private_destination", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM sign_in_event WHERE kind = 24;");

            migrationBuilder.DropTable(
                name: "approved_private_destination");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sign_in_event_kind",
                table: "sign_in_event",
                sql: "kind IN (0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)");
        }
    }
}
