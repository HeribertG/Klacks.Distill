using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SignInCancelNotice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sign_in_cancel_notice",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    requested_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    effective_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sign_in_cancel_notice", x => x.id);
                    table.CheckConstraint("ck_sign_in_cancel_notice_kind", "kind IN (0, 2, 11, 12, 13, 17, 18)");
                    table.ForeignKey(
                        name: "fk_sign_in_cancel_notice_owner_session_session_id",
                        column: x => x.session_id,
                        principalTable: "owner_session",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sign_in_cancel_notice_session_id",
                table: "sign_in_cancel_notice",
                column: "session_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sign_in_cancel_notice");
        }
    }
}
