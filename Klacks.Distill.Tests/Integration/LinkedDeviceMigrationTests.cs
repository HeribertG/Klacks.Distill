// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Migration LinkedDeviceSources keeps every older row with notice None, and going back removes the WhatsApp and Signal accounts with
/// their references and notes first (as the Telegram migration does) and keeps every other row.
/// </summary>
[TestFixture]
public class LinkedDeviceMigrationTests
{
    private const string MigrationBeforeLinkedDevice = "20261129075803_ServiceVerdictChecks";
    private const string MailAccountId = "a1a1a1a1-a1a1-a1a1-a1a1-a1a1a1a1a1a1";
    private const string LinkedAccountId = "c3c3c3c3-c3c3-c3c3-c3c3-c3c3c3c3c3c3";
    private const string MailRefId = "a2a2a2a2-a2a2-a2a2-a2a2-a2a2a2a2a2a2";
    private const string LinkedRefId = "c4c4c4c4-c4c4-c4c4-c4c4-c4c4c4c4c4c4";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
    }

    [Test]
    public async Task A_note_stored_before_the_migration_gets_notice_none()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeLinkedDevice);
        await InsertMailAsync(context);

        await context.GetService<IMigrator>().MigrateAsync();

        (await context.Database.SqlQueryRaw<int>("SELECT notice AS \"Value\" FROM message_note").SingleAsync()).ShouldBe((int)NoteNotice.None);
    }

    [Test]
    public async Task Going_back_removes_every_linked_device_row_and_keeps_mail()
    {
        await using var context = TestDatabase.CreateContext();
        await InsertMailAsync(context);
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) " +
            $"VALUES ('{LinkedAccountId}', {(int)SourceKind.WhatsApp}, {(int)SourceAuthKind.LinkedDevice}, 'W', '', 0, false, 'Owner (…42)', 'p', '', true, now(), '{LinkedDeviceTestData.SelfKey}', {(int)SourceProcessingMode.NotifyOnly})");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{LinkedRefId}', '{LinkedAccountId}', '{LinkedDeviceTestData.AnnaKey}:A1', {(int)MessagePlatform.WhatsApp}, 'A', '{LinkedDeviceTestData.AnnaKey}', 'A', now(), 1, 0, now(), {(int)ChatContext.DirectMessage}, true)");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai, gist_kind, notice) " +
            $"VALUES (gen_random_uuid(), '{LinkedRefId}', 'T', 'G', 4, 'R', 'und', now(), now(), true, {(int)NoteGistKind.Template}, {(int)NoteNotice.DeletedBySender})");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO linked_device_key (id, protected_key, created_utc) VALUES (1, 'p', now())");

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeLinkedDevice);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync()).ShouldBe([Guid.Parse(MailAccountId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM message_ref").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await context.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name = 'linked_device_key'").SingleAsync()).ShouldBe(0);
        (await context.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'message_note' AND column_name = 'notice'").SingleAsync()).ShouldBe(0);
    }

    private static async Task InsertMailAsync(DbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{MailAccountId}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.Password}, 'M', 'imap.example.org', 993, true, 'm@example.org', 'p', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc) " +
            $"VALUES ('{MailRefId}', '{MailAccountId}', '1:5', {(int)MessagePlatform.Mail}, 'S', 's@example.org', 'Subj', now(), 1, 0, now())");
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc, without_ai, gist_kind) " +
            $"VALUES (gen_random_uuid(), '{MailRefId}', 'T', 'G', 3, 'R', 'de', now(), now(), false, {(int)NoteGistKind.Summary})");
    }
}
