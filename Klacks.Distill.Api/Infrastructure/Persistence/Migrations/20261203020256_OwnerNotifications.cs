using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OwnerNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "owner_notification_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    subject_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    condition_since_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    due_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reported_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolved_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_notification_event", x => x.id);
                    table.CheckConstraint("ck_owner_notification_event_kind", "kind IN (0, 1, 2, 3)");
                    table.CheckConstraint("ck_owner_notification_event_subject_key", "subject_key ~ '^[a-z0-9:-]{1,64}$'");
                });

            migrationBuilder.CreateTable(
                name: "owner_notification_setting",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    telegram_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    protected_bot_token = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    bot_user_name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    chat_id = table.Column<long>(type: "bigint", nullable: true),
                    paired_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, defaultValue: "de"),
                    link_base_url = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    channel_state = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    last_sent_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    next_attempt_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_notification_setting", x => x.id);
                    table.CheckConstraint("ck_owner_notification_setting_channel_state", "channel_state IN (0, 1, 2, 3)");
                    table.CheckConstraint("ck_owner_notification_setting_language", "language IN ('de', 'en', 'fr', 'it')");
                    table.CheckConstraint("ck_owner_notification_setting_pairing", "(chat_id IS NULL) = (paired_utc IS NULL)");
                    table.CheckConstraint("ck_owner_notification_setting_single_row", "id = 1");
                });

            migrationBuilder.CreateIndex(
                name: "ix_owner_notification_event_open",
                table: "owner_notification_event",
                columns: new[] { "kind", "subject_key" },
                unique: true,
                filter: "\"resolved_utc\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_notification_event");

            migrationBuilder.DropTable(
                name: "owner_notification_setting");
        }
    }
}
