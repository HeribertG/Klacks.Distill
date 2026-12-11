// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Rows that exist before a migration get the documented default for the column the migration adds. The test database is
/// migrated back to the state before the migration, filled with raw SQL, and migrated forward again.
/// </summary>
[TestFixture]
public class MigrationDefaultsTests
{
    private const string MigrationBeforeNoteKind = "20261126093007_LlmSettings";
    private const string MigrationBeforeBulkPreChecked = "20261126131358_AddNoteKind";
    private const string MigrationBeforeBulkCheckTries = "20261126165352_MicrosoftSignIn";
    private const string MigrationBeforeBulkPromoted = "20261126180524_BulkCheckTries";
    private const string MigrationBeforeMessengerSources = "20261126231319_DistillSetting";
    private const string AccountId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string MessageId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
    private const string MigrationBeforeConstraints = "20261127095203_MessengerSources";
    private const string MigrationBeforeModeConstraint = "20261127114711_MessengerSourceConstraints";
    private const string MicrosoftAccountId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";
    private const string SlackAccountId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
    private const string SlackMessageId = "dddddddd-dddd-dddd-dddd-dddddddddddd";
    private const string SecondSlackMessageId = "ffffffff-ffff-ffff-ffff-ffffffffffff";
    private const string MigrationBeforeGistKind = "20261127142055_MessengerSourceModeConstraint";
    private const string MigrationBeforeChatBacklog = "20261127160130_NoteGistKind";
    private const string MigrationBeforeChatBotMessages = "20261127175608_ChatBacklogBoundary";
    private const string MigrationBeforeMessageSenderIsBot = "20261127205836_ChatBotMessages";
    private const string MigrationBeforeAccountIcon = "20261127215430_MessageSenderIsBot";
    private const string MigrationBeforeTelegramSource = "20261127222522_SourceAccountIcon";
    private const string TelegramSourceMigration = "20261127235157_TelegramSource";
    private const string FailingMailCounterMigration = "20261128120000_FailingMailCounter";
    private const string MigrationBeforeNoteState = "20261128120140_MessageFailureReason";
    private const string MigrationBeforeMailOpenLinks = "20261128143939_NoteState";
    private const string MigrationBeforeDropNotDoneIndex = "20261128154143_MailOpenLinks";
    private const string MigrationBeforeProviderPriority = "20261128225432_NoteExpiredReference";
    private const string MigrationBeforeModelProviderForeignKey = "20261129001128_LlmModelSyncLog";
    private const string MigrationBeforeWebSearches = "20261129211717_SpeechSetting";
    private const string MigrationBeforeSwitchRemoval = "20261201192010_TelegramHandsOutText";
    private const string MigrationBeforePollingSchedule = "20261202144654_HackerNewsSource";
    private const string MigrationBeforeDropSpeechAddressAndKey = "20261203000836_PollingSchedule";
    private const string MigrationBeforeSpokenReplies = "20261202090504_RemoveAssistantPseudonymizeSetting";
    private const string MigrationBeforeTelegramText = "20261201162512_TelegramModeChoice";
    private const string MigrationBeforeOwnerNotifications = "20261203005346_AssistantActions";
    private const string OwnerNotificationTablesQuery =
        "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name IN ('owner_notification_setting', 'owner_notification_event')";
    private const string TelegramTextReferenceId = "99999999-9999-9999-9999-999999999999";
    private const string TelegramTextAccountId = "88888888-8888-8888-8888-888888888888";
    private const string TelegramSwitchedBeforeConsentAccountId = "99999999-9999-9999-9999-999999999999";
    private const int StoredInputTokens = 120;
    private const int StoredOutputTokens = 30;
    private const string NotDoneIndexDefinition =
        "CREATE INDEX ix_message_note_not_done ON public.message_note USING btree (message_ref_id) WHERE (done_utc IS NULL)";
    private const string TelegramAccountId = "babababa-baba-baba-baba-babababababa";
    private const string TelegramRefId = "bcbcbcbc-bcbc-bcbc-bcbc-bcbcbcbcbcbc";
    private const int LongSessionLength = 20000;
    private const string CheckViolation = "23514";
    private const string AccountRowsQuery =
        "SELECT (to_jsonb(t) - 'telegram_api_id')::text AS \"Value\" FROM source_account t ORDER BY id";
    private const string ReferenceRowsQuery = "SELECT to_jsonb(t)::text AS \"Value\" FROM message_ref t ORDER BY id";
    private const string NoteRowsQuery = "SELECT (to_jsonb(t) - 'notice' - 'source_answered' - 'briefing')::text AS \"Value\" FROM message_note t ORDER BY id";
    private const string CursorRowsQuery = "SELECT to_jsonb(t)::text AS \"Value\" FROM chat_cursor t ORDER BY id";

    private DistillDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.GetService<IMigrator>().MigrateAsync();
        await _context.DisposeAsync();
        await TestDatabase.ResetAsync();
    }

    [Test]
    public async Task A_speech_row_stored_before_the_spoken_replies_columns_gets_them_on_with_voice_f1_and_going_back_drops_them()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeSpokenReplies);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO speech_setting (id, engine, local_stt_url, updated_utc) VALUES (1, 1, 'http://127.0.0.1:5095/', now())");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT spoken_replies AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<string>("SELECT reply_voice AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBe("supertonic:F1");
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_speech_setting_reply_voice'").SingleAsync())
            .ShouldBe(1);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeSpokenReplies);

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'speech_setting' AND column_name IN ('spoken_replies', 'reply_voice')")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_speech_setting_reply_voice'").SingleAsync())
            .ShouldBe(0);
    }

    [Test]
    public async Task A_settings_row_stored_before_the_polling_columns_is_on_with_no_interval_and_going_back_drops_the_columns()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforePollingSchedule);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO distill_setting (id, note_language, daily_token_budget, updated_utc) VALUES (1, 'de', 1000, now())");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT auto_polling_enabled AS \"Value\" FROM distill_setting").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM distill_setting WHERE poll_interval_minutes IS NULL")
            .SingleAsync()).ShouldBe(1);
        (await context.Database.SqlQueryRaw<string>("SELECT note_language AS \"Value\" FROM distill_setting").SingleAsync()).ShouldBe("de");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforePollingSchedule);

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'distill_setting' AND column_name IN ('auto_polling_enabled', 'poll_interval_minutes')")
            .SingleAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Dropping_the_speech_address_and_key_keeps_the_choices_and_going_back_restores_the_columns_and_fills_unset_values_with_the_defaults()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeDropSpeechAddressAndKey);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO speech_setting (id, engine, local_stt_url, protected_api_key, spoken_replies, reply_voice, updated_utc) " +
            "VALUES (1, 1, 'https://stt.example.org/', 'protected-key', false, 'supertonic:M3', now())");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'speech_setting' AND column_name IN ('local_stt_url', 'protected_api_key')")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<bool>("SELECT spoken_replies AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBeFalse();
        (await context.Database.SqlQueryRaw<string>("SELECT reply_voice AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBe("supertonic:M3");

        await context.Database.ExecuteSqlRawAsync("UPDATE speech_setting SET spoken_replies = NULL, reply_voice = NULL");
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeDropSpeechAddressAndKey);

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'speech_setting' AND column_name IN ('local_stt_url', 'protected_api_key')")
            .SingleAsync()).ShouldBe(2);
        (await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM speech_setting WHERE local_stt_url IS NULL AND protected_api_key IS NULL")
            .SingleAsync()).ShouldBe(1);
        (await context.Database.SqlQueryRaw<bool>("SELECT spoken_replies AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<string>("SELECT reply_voice AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBe("supertonic:F1");
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'speech_setting' AND column_name IN ('spoken_replies', 'reply_voice') AND is_nullable = 'NO'")
            .SingleAsync()).ShouldBe(2);
    }

    [Test]
    public async Task The_owner_notification_tables_come_with_the_migration_with_their_defaults_and_going_back_drops_both()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeOwnerNotifications);

        (await context.Database.SqlQueryRaw<int>(OwnerNotificationTablesQuery).SingleAsync()).ShouldBe(0);

        await context.GetService<IMigrator>().MigrateAsync();
        await context.Database.ExecuteSqlRawAsync("INSERT INTO owner_notification_setting (id, updated_utc) VALUES (1, now())");

        (await context.Database.SqlQueryRaw<int>(OwnerNotificationTablesQuery).SingleAsync()).ShouldBe(2);
        (await context.Database.SqlQueryRaw<bool>("SELECT telegram_enabled AS \"Value\" FROM owner_notification_setting").SingleAsync()).ShouldBeFalse();
        (await context.Database.SqlQueryRaw<string>("SELECT language AS \"Value\" FROM owner_notification_setting").SingleAsync()).ShouldBe("de");
        (await context.Database.SqlQueryRaw<int>("SELECT channel_state::int AS \"Value\" FROM owner_notification_setting").SingleAsync()).ShouldBe(0);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeOwnerNotifications);

        (await context.Database.SqlQueryRaw<int>(OwnerNotificationTablesQuery).SingleAsync()).ShouldBe(0);
    }

    [TestCase("http://localhost:5095/", true)]
    [TestCase("https://localhost/", true)]
    [TestCase("http://127.0.0.1:5095/", true)]
    [TestCase("http://127.1.2.3/", true)]
    [TestCase("http://[::1]:5095/", true)]
    [TestCase("https://stt.example.org/", false)]
    [TestCase("http://192.168.1.10:5095/", false)]
    [TestCase("https://localhost.example.org/", false)]
    [TestCase("https://127.0.0.1.example.org/", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public async Task A_speech_row_stored_before_the_spoken_replies_columns_gets_them_on_only_for_an_address_on_this_machine(
        string? address, bool expectedOn)
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeSpokenReplies);
        await context.Database.ExecuteSqlAsync(
            $"INSERT INTO speech_setting (id, engine, local_stt_url, updated_utc) VALUES (1, 1, {address}, now())");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT spoken_replies AS \"Value\" FROM speech_setting").SingleAsync()).ShouldBe(expectedOn);
    }

    [Test]
    public async Task A_provider_stored_before_the_priority_column_existed_gets_the_middle_priority()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeProviderPriority);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO llm_provider_setting (id, provider_id, provider_name, requires_api_key, is_enabled) " +
            "VALUES (gen_random_uuid(), 'openai', 'OpenAI', true, false)");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>("SELECT priority AS \"Value\" FROM llm_provider_setting").SingleAsync())
            .ShouldBe(LlmProviderRules.DefaultPriority);
    }

    [Test]
    public async Task A_usage_day_stored_before_the_web_search_column_existed_keeps_its_tokens_and_counts_no_web_search()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeWebSearches);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO llm_usage_day (day, input_tokens, output_tokens) VALUES ('2026-11-29', {StoredInputTokens}, {StoredOutputTokens})");

        await context.GetService<IMigrator>().MigrateAsync();

        var row = await context.Database.SqlQueryRaw<string>(
            "SELECT input_tokens || '/' || output_tokens || '/' || web_searches AS \"Value\" FROM llm_usage_day").SingleAsync();
        row.ShouldBe($"{StoredInputTokens}/{StoredOutputTokens}/0");
    }

    [Test]
    public async Task Going_back_before_the_telegram_text_migration_flags_every_telegram_reference_and_restores_the_constraint()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync();
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, telegram_api_id, processing_mode) " +
            $"VALUES ('{TelegramTextAccountId}', {(int)SourceKind.Telegram}, {(int)SourceAuthKind.TelegramSession}, 'T', '', 0, true, 'u', 'x', '', true, now(), '333333', 12345, {(int)SourceProcessingMode.Distill})");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{TelegramTextReferenceId}', '{TelegramTextAccountId}', 'u5:1', {(int)MessagePlatform.Telegram}, 'Anna', 'u5', 'Anna', now(), 1, 0, now(), 0, false)");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTelegramText);

        (await context.Database.SqlQueryRaw<bool>($"SELECT excluded_from_ai AS \"Value\" FROM message_ref WHERE id = '{TelegramTextReferenceId}'").SingleAsync())
            .ShouldBeTrue();
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_message_ref_telegram_excluded'").SingleAsync())
            .ShouldBe(1);
    }

    [Test]
    public async Task The_telegram_text_migration_puts_a_telegram_account_switched_on_before_the_consent_step_back_to_notify_only()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTelegramText);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, telegram_api_id, processing_mode) " +
            $"VALUES ('{TelegramSwitchedBeforeConsentAccountId}', {(int)SourceKind.Telegram}, {(int)SourceAuthKind.TelegramSession}, 'T', '', 0, true, 'u', 'x', '', true, now(), '444444', 12345, {(int)SourceProcessingMode.Distill})");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>(
                $"SELECT processing_mode AS \"Value\" FROM source_account WHERE id = '{TelegramSwitchedBeforeConsentAccountId}'").SingleAsync())
            .ShouldBe((int)SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task The_removal_of_the_assistant_switch_drops_its_column_and_going_back_restores_it_with_the_old_default_on()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeSwitchRemoval);
        await context.Database.ExecuteSqlRawAsync("INSERT INTO distill_setting (id, updated_utc, assistant_pseudonymize) VALUES (1, now(), false)");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'distill_setting' AND column_name = 'assistant_pseudonymize'")
            .SingleAsync()).ShouldBe(0);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeSwitchRemoval);

        (await context.Database.SqlQueryRaw<bool>("SELECT assistant_pseudonymize AS \"Value\" FROM distill_setting").SingleAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task Models_without_a_provider_row_are_removed_when_the_provider_foreign_key_is_added()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeModelProviderForeignKey);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO llm_provider_setting (id, provider_id, provider_name, requires_api_key, is_enabled, priority) " +
            "VALUES (gen_random_uuid(), 'groq', 'Groq', true, true, 1)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO llm_model_setting (id, model_id, model_name, api_model_id, provider_id, is_enabled, is_default) VALUES " +
            "(gen_random_uuid(), 'groq-kept', 'kept', 'kept', 'groq', true, false), " +
            "(gen_random_uuid(), 'gone-orphan', 'orphan', 'orphan', 'gone', true, false)");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<string>("SELECT model_id AS \"Value\" FROM llm_model_setting").ToListAsync())
            .ShouldBe(["groq-kept"]);
    }

    [Test]
    public async Task A_note_stored_before_the_kind_column_existed_becomes_a_notification()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeNoteKind);
        await InsertOldRowsAsync(context);

        await context.GetService<IMigrator>().MigrateAsync();

        var kind = await context.Database.SqlQueryRaw<int>("SELECT kind AS \"Value\" FROM message_note").SingleAsync();
        kind.ShouldBe((int)NoteKind.Notification);
    }

    [Test]
    public async Task A_reference_stored_before_the_pre_check_column_existed_counts_as_not_pre_checked()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeBulkPreChecked);
        await InsertOldRowsAsync(context, withNote: false);

        await context.GetService<IMigrator>().MigrateAsync();

        var preChecked = await context.Database.SqlQueryRaw<bool>("SELECT bulk_pre_checked AS \"Value\" FROM message_ref").SingleAsync();
        preChecked.ShouldBeFalse();
    }

    [Test]
    public async Task A_reference_stored_before_the_check_tries_column_existed_has_used_no_check_try()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeBulkCheckTries);
        await InsertOldRowsAsync(context, withNote: false);

        await context.GetService<IMigrator>().MigrateAsync();

        var tries = await context.Database.SqlQueryRaw<int>("SELECT bulk_check_tries AS \"Value\" FROM message_ref").SingleAsync();
        tries.ShouldBe(0);
    }

    [Test]
    public async Task A_reference_stored_before_the_promotion_column_existed_has_no_persisted_promotion()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeBulkPromoted);
        await InsertOldRowsAsync(context, withNote: false);

        await context.GetService<IMigrator>().MigrateAsync();

        var promoted = await context.Database.SqlQueryRaw<bool>("SELECT bulk_promoted AS \"Value\" FROM message_ref").SingleAsync();
        promoted.ShouldBeFalse();
    }

    [Test]
    public async Task Rows_stored_before_the_messenger_columns_existed_are_mail_that_is_distilled_with_ai()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMessengerSources);
        await InsertOldRowsAsync(context);

        await context.GetService<IMigrator>().MigrateAsync();

        var mode = await context.Database.SqlQueryRaw<int>("SELECT processing_mode AS \"Value\" FROM source_account").SingleAsync();
        mode.ShouldBe((int)SourceProcessingMode.Distill);
        (await context.Database.SqlQueryRaw<bool>("SELECT external_team_id IS NULL AND external_user_id IS NULL AS \"Value\" FROM source_account").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<bool>("SELECT chat_context IS NULL AND chat_thread_ts IS NULL AS \"Value\" FROM message_ref").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<bool>("SELECT slack_workspace_url IS NULL AS \"Value\" FROM source_account").SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<bool>("SELECT excluded_from_ai AS \"Value\" FROM message_ref").SingleAsync()).ShouldBeFalse();
        (await context.Database.SqlQueryRaw<bool>("SELECT without_ai AS \"Value\" FROM message_note").SingleAsync()).ShouldBeFalse();
        (await context.Database.SqlQueryRaw<bool>("SELECT notify_preview_enabled AS \"Value\" FROM source_account").SingleAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task Going_back_before_the_messenger_columns_removes_every_slack_row_and_keeps_mail()
    {
        var context = _context;
        await InsertOldRowsAsync(context);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01')");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO chat_cursor (id, source_account_id, cursor_kind, conversation_id, thread_ts, conversation_label) " +
            $"VALUES (gen_random_uuid(), '{SlackAccountId}', 0, 'D0CONV01', '', 'Anna')");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context) " +
            $"VALUES ('{SlackMessageId}', '{SlackAccountId}', 'D0CONV01:1700000000.000100', {(int)MessagePlatform.Slack}, 'Anna', 'U0ANNA01', 'Anna', now(), 1, 0, now(), 0)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc) " +
            $"VALUES (gen_random_uuid(), '{SlackMessageId}', 'T', 'G', 4, 'R', 'en', now(), now())");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMessengerSources);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync()).ShouldBe([Guid.Parse(AccountId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM message_ref").ToListAsync()).ShouldBe([Guid.Parse(MessageId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync()).ShouldBe([Guid.Parse(MessageId)]);
    }

    [Test]
    public async Task The_constraints_migration_keeps_mail_accounts_of_both_sign_ins_and_valid_slack_rows()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeConstraints);
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{MicrosoftAccountId}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.MicrosoftOAuth}, 'M', 'outlook.office365.com', 993, true, 'm@outlook.com', 'x', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01')");
        await context.Database.ExecuteSqlRawAsync(
            $"UPDATE message_ref SET excluded_from_ai = true WHERE id = '{MessageId}'");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([Guid.Parse(AccountId), Guid.Parse(MicrosoftAccountId), Guid.Parse(SlackAccountId)], ignoreOrder: true);
        (await context.Database.SqlQueryRaw<bool>("SELECT excluded_from_ai AS \"Value\" FROM message_ref").SingleAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task The_mode_constraint_migration_keeps_mail_rows_of_both_sign_ins_and_slack_rows_of_both_modes()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeModeConstraint);
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{MicrosoftAccountId}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.MicrosoftOAuth}, 'M', 'outlook.office365.com', 993, true, 'm@outlook.com', 'x', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id, processing_mode) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01', {(int)SourceProcessingMode.NotifyOnly})");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([Guid.Parse(AccountId), Guid.Parse(MicrosoftAccountId), Guid.Parse(SlackAccountId)], ignoreOrder: true);
        (await context.Database.SqlQueryRaw<int>(
                $"SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = {(int)SourceKind.Imap} AND processing_mode = {(int)SourceProcessingMode.Distill}")
            .SingleAsync()).ShouldBe(2);
        (await context.Database.SqlQueryRaw<string>(
                "SELECT conname::text AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_mail_mode'")
            .ToListAsync()).ShouldBe(["ck_source_account_mail_mode"]);
    }

    [Test]
    public async Task Notes_stored_before_the_gist_kind_column_existed_are_summaries_and_notes_without_ai_never_pass_for_one()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeGistKind);
        await InsertOldRowsAsync(context);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id, processing_mode) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01', {(int)SourceProcessingMode.NotifyOnly})");
        await InsertSlackNoteWithoutAiAsync(context, SlackMessageId, "1700000000.000100", NotifyPreviewLabels.Photo);
        await InsertSlackNoteWithoutAiAsync(context, SecondSlackMessageId, "1700000000.000200", "Kommst du morgen?");

        await context.GetService<IMigrator>().MigrateAsync();

        (await GistKindOfAsync(context, MessageId)).ShouldBe((int)NoteGistKind.Summary);
        (await GistKindOfAsync(context, SlackMessageId)).ShouldBe((int)NoteGistKind.ContentLabel);
        (await GistKindOfAsync(context, SecondSlackMessageId)).ShouldBe((int)NoteGistKind.Template);
    }

    [Test]
    public async Task A_slack_account_read_before_the_backlog_columns_existed_gets_its_creation_less_the_clock_margin_as_boundary_and_a_closed_backlog()
    {
        const string CreatedUtc = "2026-11-20 08:00:00.4+00";
        const string ExpectedBoundaryUtc = "2026-11-20 07:58:00+00";
        const string NeverReadSlackAccountId = "abababab-abab-abab-abab-abababababab";
        const string MarginSlackMessageId = "acacacac-acac-acac-acac-acacacacacac";
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeChatBacklog);
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, '{CreatedUtc}', 'T0TEAM01', 'U0SELF01')");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{NeverReadSlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'N', 'other.slack.com', 0, true, 'anna', 'x', '', true, '{CreatedUtc}', 'T0TEAM02', 'U0SELF02')");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO chat_cursor (id, source_account_id, cursor_kind, conversation_id, thread_ts, conversation_label, last_ts) " +
            $"VALUES (gen_random_uuid(), '{SlackAccountId}', 0, 'D0CONV01', '', 'Anna', '1763020800.000000')");
        await InsertSlackRefAsync(context, SlackMessageId, "1763200000.000100", "'2026-11-15 10:00:00+00'");
        await InsertSlackRefAsync(context, SecondSlackMessageId, "1763700000.000200", "'2026-11-21 04:40:00+00'");
        await InsertSlackRefAsync(context, MarginSlackMessageId, "1763625540.000300", "'2026-11-20 07:59:00+00'");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>(
                $"SELECT chat_backlog_boundary_utc IS NULL AND chat_backlog_closed_utc IS NULL AND chat_backlog_taken = 0 AS \"Value\" FROM source_account WHERE id IN ('{AccountId}', '{NeverReadSlackAccountId}')")
            .ToListAsync()).ShouldBe([true, true]);
        (await context.Database.SqlQueryRaw<bool>(
                $"SELECT chat_backlog_boundary_utc = '{ExpectedBoundaryUtc}' AND chat_backlog_closed_utc IS NOT NULL AS \"Value\" FROM source_account WHERE id = '{SlackAccountId}'")
            .SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<int>($"SELECT chat_backlog_taken AS \"Value\" FROM source_account WHERE id = '{SlackAccountId}'")
            .SingleAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Accounts_stored_before_the_bot_switch_existed_read_messages_from_bots_and_apps()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeChatBotMessages);
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01')");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT include_bot_messages AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([true, true]);
    }

    [Test]
    public async Task References_stored_before_the_sender_flag_existed_count_as_not_from_a_bot()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMessageSenderIsBot);
        await InsertOldRowsAsync(context, withNote: false);

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT sender_is_bot AS \"Value\" FROM message_ref").SingleAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Accounts_stored_before_the_icon_column_existed_have_no_icon()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeAccountIcon);
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'x', '', true, now(), 'T0TEAM01', 'U0SELF01')");

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>("SELECT icon_key IS NULL AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([true, true]);
    }

    [Test]
    public async Task Going_back_before_the_icon_migration_drops_the_column_and_keeps_the_accounts()
    {
        var context = _context;
        await InsertOldRowsAsync(context, withNote: false);
        await context.Database.ExecuteSqlRawAsync($"UPDATE source_account SET icon_key = 'mail-at' WHERE id = '{AccountId}'");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeAccountIcon);

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'source_account' AND column_name = 'icon_key'")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync()).ShouldBe([Guid.Parse(AccountId)]);
    }

    [Test]
    public async Task Mail_and_slack_rows_stored_before_the_telegram_migration_keep_their_values()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTelegramSource);
        await InsertOldRowsAsync(context);
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{MicrosoftAccountId}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.MicrosoftOAuth}, 'M', 'outlook.office365.com', 993, true, 'm@outlook.com', 'x', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id, processing_mode, include_bot_messages, icon_key, notify_preview_enabled) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'token', '', true, now(), 'T0TEAM01', 'U0SELF01', {(int)SourceProcessingMode.NotifyOnly}, false, 'chat-dots', false)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO chat_cursor (id, source_account_id, cursor_kind, conversation_id, thread_ts, conversation_label, last_ts) " +
            $"VALUES (gen_random_uuid(), '{SlackAccountId}', 0, 'D0CONV01', '', 'Anna', '1763020800.000000')");
        await InsertSlackRefAsync(context, SlackMessageId, "1763200000.000100", "now()");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai, sender_is_bot) " +
            $"VALUES ('{SecondSlackMessageId}', '{SlackAccountId}', 'D0CONV01:1763200000.000200', {(int)MessagePlatform.Slack}, 'Bot', 'B0BOT001', 'Anna', now(), 1, 0, now(), {(int)ChatContext.Mention}, true, true)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai, gist_kind) " +
            $"VALUES (gen_random_uuid(), '{SecondSlackMessageId}', 'T', 'Kommst du morgen?', 4, 'R', 'und', now(), now(), true, {(int)NoteGistKind.Preview})");
        var accountsBefore = await RowsAsync(context, AccountRowsQuery);
        var referencesBefore = await RowsAsync(context, ReferenceRowsQuery);
        var notesBefore = await RowsAsync(context, NoteRowsQuery);
        var cursorsBefore = await RowsAsync(context, CursorRowsQuery);

        await context.GetService<IMigrator>().MigrateAsync(TelegramSourceMigration);

        accountsBefore.Count.ShouldBe(3);
        referencesBefore.Count.ShouldBe(3);
        (await RowsAsync(context, AccountRowsQuery)).ShouldBe(accountsBefore);
        (await RowsAsync(context, ReferenceRowsQuery)).ShouldBe(referencesBefore);
        (await RowsAsync(context, NoteRowsQuery)).ShouldBe(notesBefore);
        (await RowsAsync(context, CursorRowsQuery)).ShouldBe(cursorsBefore);
        (await context.Database.SqlQueryRaw<bool>("SELECT telegram_api_id IS NULL AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([true, true, true]);
        await context.GetService<IMigrator>().MigrateAsync();
        await using var check = TestDatabase.CreateContext();
        var slack = await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Kind == SourceKind.Slack);
        (slack.IncludeBotMessages, slack.IconKey, slack.ProtectedSecret, slack.ProcessingMode)
            .ShouldBe((false, "chat-dots", "token", SourceProcessingMode.NotifyOnly));
    }

    [Test]
    public async Task Going_back_before_the_telegram_migration_without_telegram_rows_keeps_every_row_and_restores_the_old_schema()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(TelegramSourceMigration);
        await InsertOldRowsAsync(context);
        await InsertCurrentSlackAccountAsync(context);
        await InsertSlackRefAsync(context, SlackMessageId, "1763200000.000100", "now()");
        var accountsBefore = await RowsAsync(context, AccountRowsQuery);
        var referencesBefore = await RowsAsync(context, ReferenceRowsQuery);
        var notesBefore = await RowsAsync(context, NoteRowsQuery);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTelegramSource);

        (await RowsAsync(context, AccountRowsQuery)).ShouldBe(accountsBefore);
        (await RowsAsync(context, ReferenceRowsQuery)).ShouldBe(referencesBefore);
        (await RowsAsync(context, NoteRowsQuery)).ShouldBe(notesBefore);
        await ShouldHaveTheSchemaBeforeTelegramAsync(context);
    }

    [Test]
    public async Task The_failing_mail_counter_starts_empty_for_stored_accounts_and_going_back_drops_it_and_keeps_every_row()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(TelegramSourceMigration);
        (await FailingMailColumnsAsync(context)).ShouldBe(0);
        await InsertOldRowsAsync(context);
        var accountsBefore = await RowsAsync(context, AccountRowsQuery);

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<string>(
                "SELECT coalesce(failing_mail_external_id, '') || ':' || failing_mail_passes AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([":0"]);

        await context.GetService<IMigrator>().MigrateAsync(TelegramSourceMigration);

        (await RowsAsync(context, AccountRowsQuery)).ShouldBe(accountsBefore);
        (await FailingMailColumnsAsync(context)).ShouldBe(0);
    }

    [Test]
    public async Task Stored_references_get_the_other_failure_reason_and_going_back_drops_it_and_keeps_every_row()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(FailingMailCounterMigration);
        (await FailureReasonColumnsAsync(context)).ShouldBe(0);
        await InsertOldRowsAsync(context);
        var referencesBefore = await RowsAsync(context, ReferenceRowsQuery);
        referencesBefore.ShouldNotBeEmpty();

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>("SELECT failure_reason AS \"Value\" FROM message_ref").ToListAsync())
            .ShouldAllBe(reason => reason == (int)MessageFailureReason.Other);

        await context.GetService<IMigrator>().MigrateAsync(FailingMailCounterMigration);

        (await RowsAsync(context, ReferenceRowsQuery)).ShouldBe(referencesBefore);
        (await FailureReasonColumnsAsync(context)).ShouldBe(0);
    }

    private static Task<int> FailureReasonColumnsAsync(DbContext context) =>
        context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'message_ref' AND column_name = 'failure_reason'")
            .SingleAsync();

    private static Task<int> FailingMailColumnsAsync(DbContext context) =>
        context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'source_account' AND column_name LIKE 'failing_mail%'")
            .SingleAsync();

    [Test]
    public async Task Going_back_before_the_telegram_migration_removes_every_telegram_row_and_keeps_mail_and_slack()
    {
        var context = _context;
        await InsertOldRowsAsync(context);
        await InsertCurrentSlackAccountAsync(context);
        await InsertSlackRefAsync(context, SlackMessageId, "1763200000.000100", "now()");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode, telegram_api_id) " +
            $"VALUES ('{TelegramAccountId}', {(int)SourceKind.Telegram}, {(int)SourceAuthKind.TelegramSession}, 'T', '', 0, true, 'Anna (…42)', '{new string('s', LongSessionLength)}', '', true, now(), '111111', {(int)SourceProcessingMode.NotifyOnly}, 12345)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO chat_cursor (id, source_account_id, cursor_kind, conversation_id, thread_ts, conversation_label, last_ts) " +
            $"VALUES (gen_random_uuid(), '{TelegramAccountId}', {(int)ChatCursorKind.Conversation}, 'u5', '', 'Anna', '7'), " +
            $"(gen_random_uuid(), '{TelegramAccountId}', {(int)ChatCursorKind.DialogList}, '', '', '', NULL)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{TelegramRefId}', '{TelegramAccountId}', 'u5:7', {(int)MessagePlatform.Telegram}, 'Anna', '', 'Anna', now(), 1, 0, now(), {(int)ChatContext.Reply}, true)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai, gist_kind) " +
            $"VALUES (gen_random_uuid(), '{TelegramRefId}', 'T', 'G', 4, 'R', 'und', now(), now(), true, {(int)NoteGistKind.Template})");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeTelegramSource);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([Guid.Parse(AccountId), Guid.Parse(SlackAccountId)], ignoreOrder: true);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM message_ref").ToListAsync())
            .ShouldBe([Guid.Parse(MessageId), Guid.Parse(SlackMessageId)], ignoreOrder: true);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync())
            .ShouldBe([Guid.Parse(MessageId)]);
        (await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM chat_cursor").SingleAsync()).ShouldBe(0);
        await ShouldHaveTheSchemaBeforeTelegramAsync(context);
    }

    [Test]
    public async Task Notes_and_accounts_stored_before_the_note_state_migration_are_open_and_step_back_when_read()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeNoteState);
        await InsertOldRowsAsync(context);

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<bool>(
                "SELECT done_utc IS NULL AND kept_open_utc IS NULL AND source_read_utc IS NULL AND source_checked_utc IS NULL " +
                "AND source_read_state = 0 AS \"Value\" FROM message_note")
            .SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<bool>("SELECT step_back_when_read AS \"Value\" FROM source_account").SingleAsync()).ShouldBeTrue();
    }

    [Test]
    public async Task Going_back_before_the_note_state_migration_drops_its_columns_check_and_index_and_keeps_every_row()
    {
        var context = _context;
        await InsertOldRowsAsync(context);
        await context.Database.ExecuteSqlRawAsync(
            "UPDATE message_note SET done_utc = now(), kept_open_utc = now(), source_read_state = 2, source_read_utc = now(), source_checked_utc = now()");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeNoteState);

        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE (table_name = 'message_note' AND column_name IN " +
                "('done_utc', 'kept_open_utc', 'source_read_state', 'source_read_utc', 'source_checked_utc')) " +
                "OR (table_name = 'source_account' AND column_name = 'step_back_when_read')")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_message_note_source_read_utc_matches_state'")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_message_note_not_done'")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync())
            .ShouldBe([Guid.Parse(MessageId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync())
            .ShouldBe([Guid.Parse(AccountId)]);
    }

    [Test]
    public async Task Stored_rows_have_no_message_id_and_no_open_links_and_going_back_drops_both_and_keeps_every_row()
    {
        var context = _context;
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMailOpenLinks);
        (await MailOpenLinkColumnsAsync(context)).ShouldBe(0);
        await InsertOldRowsAsync(context);
        var accountsBefore = await RowsAsync(context, AccountRowsQuery);
        var referencesBefore = await RowsAsync(context, ReferenceRowsQuery);
        var notesBefore = await RowsAsync(context, NoteRowsQuery);
        referencesBefore.ShouldNotBeEmpty();

        await context.GetService<IMigrator>().MigrateAsync();

        (await MailOpenLinkColumnsAsync(context)).ShouldBe(2);
        (await context.Database.SqlQueryRaw<bool>("SELECT internet_message_id IS NULL AS \"Value\" FROM message_ref").ToListAsync())
            .ShouldAllBe(isNull => isNull);
        (await context.Database.SqlQueryRaw<int>("SELECT mail_open_link_state AS \"Value\" FROM source_account").ToListAsync())
            .ShouldAllBe(state => state == (int)MailOpenLinkState.NotSetUp);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMailOpenLinks);

        (await MailOpenLinkColumnsAsync(context)).ShouldBe(0);
        (await RowsAsync(context, AccountRowsQuery)).ShouldBe(accountsBefore);
        (await RowsAsync(context, ReferenceRowsQuery)).ShouldBe(referencesBefore);
        (await RowsAsync(context, NoteRowsQuery)).ShouldBe(notesBefore);
    }

    [Test]
    public async Task Going_back_before_dropping_the_not_done_index_recreates_it_exactly_and_the_newest_schema_has_none()
    {
        var context = _context;
        await InsertOldRowsAsync(context);
        (await NotDoneIndexDefinitionsAsync(context)).ShouldBeEmpty();
        var notesBefore = await RowsAsync(context, NoteRowsQuery);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeDropNotDoneIndex);

        (await NotDoneIndexDefinitionsAsync(context)).ShouldBe([NotDoneIndexDefinition]);
        (await RowsAsync(context, NoteRowsQuery)).ShouldBe(notesBefore);

        await context.GetService<IMigrator>().MigrateAsync();

        (await NotDoneIndexDefinitionsAsync(context)).ShouldBeEmpty();
        (await RowsAsync(context, NoteRowsQuery)).ShouldBe(notesBefore);
    }

    private static Task<List<string>> NotDoneIndexDefinitionsAsync(DbContext context) =>
        context.Database.SqlQueryRaw<string>(
                "SELECT indexdef AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_message_note_not_done'")
            .ToListAsync();

    private static Task<int> MailOpenLinkColumnsAsync(DbContext context) =>
        context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE " +
                "(table_name = 'message_ref' AND column_name = 'internet_message_id') " +
                "OR (table_name = 'source_account' AND column_name = 'mail_open_link_state')")
            .SingleAsync();

    private static async Task ShouldHaveTheSchemaBeforeTelegramAsync(DbContext context)
    {
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'source_account' AND column_name = 'telegram_api_id'")
            .SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<string>(
                "SELECT data_type || coalesce('(' || character_maximum_length || ')', '') AS \"Value\" FROM information_schema.columns WHERE table_name = 'source_account' AND column_name = 'protected_secret'")
            .SingleAsync()).ShouldBe("character varying(16000)");
        (await context.Database.SqlQueryRaw<string>(
                "SELECT conname::text AS \"Value\" FROM pg_constraint WHERE conname IN ('ck_source_account_telegram_mode', 'ck_source_account_telegram_ids', 'ck_message_ref_telegram_excluded')")
            .ToListAsync()).ShouldBeEmpty();
        (await context.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_source_account_telegram_user'")
            .SingleAsync()).ShouldBe(0);
        var refused = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) " +
            $"VALUES (gen_random_uuid(), {(int)SourceKind.Telegram}, {(int)SourceAuthKind.TelegramSession}, 'T', '', 0, true, 'u', 'x', '', true, now(), '222222', {(int)SourceProcessingMode.NotifyOnly})"));
        refused.SqlState.ShouldBe(CheckViolation);
        refused.ConstraintName.ShouldBe("ck_source_account_kind_auth_kind");
    }

    private static async Task InsertCurrentSlackAccountAsync(DbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_team_id, external_user_id, include_bot_messages, icon_key) " +
            $"VALUES ('{SlackAccountId}', {(int)SourceKind.Slack}, {(int)SourceAuthKind.SlackUserToken}, 'S', 'example.slack.com', 0, true, 'anna', 'token', '', true, now(), 'T0TEAM01', 'U0SELF01', false, 'chat-dots')");
    }

    private static async Task<List<string>> RowsAsync(DbContext context, string query) =>
        await context.Database.SqlQueryRaw<string>(query).ToListAsync();

    private static async Task InsertSlackRefAsync(DbContext context, string messageId, string ts, string receivedUtc)
    {
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context) " +
            $"VALUES ('{messageId}', '{SlackAccountId}', 'D0CONV01:{ts}', {(int)MessagePlatform.Slack}, 'Anna', 'U0ANNA01', 'Anna', {receivedUtc}, 1, 0, now(), 0)");
    }

    private static async Task InsertSlackNoteWithoutAiAsync(DbContext context, string messageId, string ts, string gist)
    {
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{messageId}', '{SlackAccountId}', 'D0CONV01:{ts}', {(int)MessagePlatform.Slack}, 'Anna', 'U0ANNA01', 'Anna', now(), 1, 0, now(), 0, true)");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai) " +
            $"VALUES (gen_random_uuid(), '{messageId}', 'T', '{gist}', 4, 'R', 'und', now(), now(), true)");
    }

    private static async Task<int> GistKindOfAsync(DbContext context, string messageId) =>
        await context.Database.SqlQueryRaw<int>($"SELECT gist_kind AS \"Value\" FROM message_note WHERE message_ref_id = '{messageId}'").SingleAsync();

    private static async Task InsertOldRowsAsync(DbContext context, bool withNote = true)
    {
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{AccountId}', 0, 'A', 'imap.test', 993, true, 'u', 'x', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc) " +
            $"VALUES ('{MessageId}', '{AccountId}', '1:1', 0, 'S', 'a@b.c', 'Sub', now(), 1, 0, now())");
        if (!withNote)
        {
            return;
        }

        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc) " +
            $"VALUES (gen_random_uuid(), '{MessageId}', 'T', 'G', 4, 'R', 'en', now(), now())");
    }
}
