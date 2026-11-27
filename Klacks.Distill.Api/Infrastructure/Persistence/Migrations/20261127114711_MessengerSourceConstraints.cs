using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Klacks.Distill.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MessengerSourceConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account",
                sql: "(kind = 0 AND auth_kind = 0) OR (kind = 0 AND auth_kind = 1) OR (kind = 1 AND auth_kind = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_source_account_slack_ids",
                table: "source_account",
                sql: "kind <> 1 OR (length(btrim(coalesce(external_team_id, ''))) > 0 AND length(btrim(coalesce(external_user_id, ''))) > 0)");

            migrationBuilder.Sql(
                """
                CREATE FUNCTION message_ref_keep_excluded_from_ai() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD.excluded_from_ai AND NOT NEW.excluded_from_ai THEN
                        RAISE EXCEPTION 'excluded_from_ai cannot be cleared on message_ref %', OLD.id;
                    END IF;
                    RETURN NEW;
                END
                $$;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_message_ref_keep_excluded_from_ai
                    BEFORE UPDATE OF excluded_from_ai ON message_ref
                    FOR EACH ROW EXECUTE FUNCTION message_ref_keep_excluded_from_ai();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_message_ref_keep_excluded_from_ai ON message_ref;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS message_ref_keep_excluded_from_ai();");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_kind_auth_kind",
                table: "source_account");

            migrationBuilder.DropCheckConstraint(
                name: "ck_source_account_slack_ids",
                table: "source_account");
        }
    }
}
