// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Migration MastodonSource: going back removes the Mastodon accounts with their references, notes and cursors, keeps every other row,
/// restores the six old pairs of kind and sign-in kind and drops the two Mastodon constraints; going up again admits Mastodon rows. The
/// model snapshot carries no change that a migration does not.
/// </summary>
[TestFixture]
public class MastodonMigrationTests
{
    private const string MigrationBeforeMastodon = "20261130004327_WebSearchCount";
    private const string CheckViolation = "23514";
    private const string MailAccountId = "a1a1a1a1-a1a1-a1a1-a1a1-a1a1a1a1a1a1";
    private const string MailRefId = "a2a2a2a2-a2a2-a2a2-a2a2-a2a2a2a2a2a2";
    private const string Host = "social.example";
    private const string AccountId = "109876543210987654";

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
    }

    [Test]
    public async Task Up_then_down_restores_the_six_old_pairs_and_removes_mastodon_rows_with_their_references_notes_and_cursors()
    {
        await using var context = TestDatabase.CreateContext();
        await InsertMailAsync(context);
        await InsertMastodonAsync(context);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMastodon);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account").ToListAsync()).ShouldBe([Guid.Parse(MailAccountId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM message_ref").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM chat_cursor")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_mastodon_ids'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_source_account_mastodon_user'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind' AND pg_get_constraintdef(oid) LIKE '%kind = 5%'")).ShouldBe(0);
        var refused = await Should.ThrowAsync<PostgresException>(() => InsertMastodonRowAsync(context));
        refused.SqlState.ShouldBe(CheckViolation);

        await context.GetService<IMigrator>().MigrateAsync();

        await InsertMastodonRowAsync(context);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = 5")).ShouldBe(1);
    }

    [Test]
    public async Task The_model_snapshot_matches_the_model()
    {
        await using var context = TestDatabase.CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private static Task<int> Count(DbContext context, string sql) => context.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<int> InsertMastodonRowAsync(DbContext context) =>
        context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) " +
            $"VALUES (gen_random_uuid(), {(int)SourceKind.Mastodon}, {(int)SourceAuthKind.MastodonToken}, 'M', '{Host}', 443, true, 'owner@{Host}', 'p', '', true, now(), '{AccountId}', {(int)SourceProcessingMode.Distill})");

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

    private static async Task InsertMastodonAsync(DistillDbContext context)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon", Host = Host,
            Port = 443, UseSsl = true, UserName = $"owner@{Host}", ProtectedSecret = "p", IsEnabled = true, CreatedUtc = Now,
            ExternalUserId = AccountId, ProcessingMode = SourceProcessingMode.Distill,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "100:200", Platform = MessagePlatform.Mastodon,
            SenderName = "Anna", Subject = Host, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Mention, ExcludedFromAi = true,
        };
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Mastodon", Gist = "Gist", Importance = 3, Reason = "Reason",
            Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
        });
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "100",
        });
        await context.SaveChangesAsync();
    }
}
