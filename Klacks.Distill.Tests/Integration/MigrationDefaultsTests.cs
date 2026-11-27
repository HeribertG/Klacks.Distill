// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
