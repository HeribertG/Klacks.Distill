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
/// Migration MisskeySource: going back removes the Misskey accounts with their references, notes and both cursors, keeps every other
/// row, restores the nine old pairs of kind and sign-in kind exactly (the hand-written text of the migration's Down) and drops the
/// Misskey check and index; going up again admits Misskey rows. The model snapshot carries no change that a migration does not.
/// </summary>
[TestFixture]
public class MisskeyMigrationTests
{
    private const string MigrationBeforeMisskey = "20261203101236_StartGreetingSetting";
    private const string CheckViolation = "23514";
    private const string MailAccountId = "c1c1c1c1-c1c1-c1c1-c1c1-c1c1c1c1c1c1";
    private const string MailRefId = "c2c2c2c2-c2c2-c2c2-c2c2-c2c2c2c2c2c2";
    private const string DiscourseAccountId = "d1d1d1d1-d1d1-d1d1-d1d1-d1d1d1d1d1d1";
    private const string Host = "misskey.example";
    private const string UserId = "9abcdefghi";
    private const string ChatKey = "chat";
    private const string ClientId = "0123456789abcdef0123456789abcdef";

    private static readonly DateTime Now = new(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        await using var context = TestDatabase.CreateContext();
        await context.GetService<IMigrator>().MigrateAsync();
    }

    [Test]
    public async Task Down_restores_the_pair_constraint_exactly()
    {
        await using var context = TestDatabase.CreateContext();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBeforeMisskey);
        var before = await PairConstraintAsync(context);

        await migrator.MigrateAsync();
        (await PairConstraintAsync(context)).ShouldNotBe(before);
        await migrator.MigrateAsync(MigrationBeforeMisskey);

        (await PairConstraintAsync(context)).ShouldBe(before);
    }

    [Test]
    public async Task Up_then_down_restores_the_discourse_pairs_and_removes_misskey_rows_with_references_notes_and_cursors()
    {
        await using var context = TestDatabase.CreateContext();
        await InsertMailAsync(context);
        await InsertDiscourseAsync(context);
        await InsertMisskeyAsync(context);

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeMisskey);

        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM source_account ORDER BY id").ToListAsync())
            .ShouldBe([Guid.Parse(MailAccountId), Guid.Parse(DiscourseAccountId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT id AS \"Value\" FROM message_ref").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await context.Database.SqlQueryRaw<Guid>("SELECT message_ref_id AS \"Value\" FROM message_note").ToListAsync()).ShouldBe([Guid.Parse(MailRefId)]);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM chat_cursor")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_misskey_ids'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_source_account_misskey_user'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind' AND pg_get_constraintdef(oid) LIKE '%(kind = 6)%'")).ShouldBe(0);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind' AND pg_get_constraintdef(oid) LIKE '%(kind = 8)%'")).ShouldBe(1);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_discourse_ids'")).ShouldBe(1);
        var refused = await Should.ThrowAsync<PostgresException>(() => InsertMisskeyRowAsync(context));
        refused.SqlState.ShouldBe(CheckViolation);

        await context.GetService<IMigrator>().MigrateAsync();

        await InsertMisskeyRowAsync(context);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = 6")).ShouldBe(1);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind <> 6")).ShouldBe(2);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind' AND pg_get_constraintdef(oid) LIKE '%(kind = 6)%'")).ShouldBe(1);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_misskey_ids'")).ShouldBe(1);
        (await Count(context, "SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = 'ix_source_account_misskey_user'")).ShouldBe(1);
    }

    [Test]
    public async Task The_model_snapshot_matches_the_model()
    {
        await using var context = TestDatabase.CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private static Task<int> Count(DbContext context, string sql) => context.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<string> PairConstraintAsync(DbContext context) =>
        context.Database.SqlQueryRaw<string>(
            "SELECT pg_get_constraintdef(oid) AS \"Value\" FROM pg_constraint WHERE conname = 'ck_source_account_kind_auth_kind'").SingleAsync();

    private static Task<int> InsertMisskeyRowAsync(DbContext context) =>
        context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) " +
            $"VALUES (gen_random_uuid(), {(int)SourceKind.Misskey}, {(int)SourceAuthKind.MisskeyToken}, 'M', '{Host}', 443, true, 'owner', 'p', '', true, now(), '{UserId}', {(int)SourceProcessingMode.Distill})");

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

    private static async Task InsertDiscourseAsync(DbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, external_team_id, processing_mode) " +
            $"VALUES ('{DiscourseAccountId}', {(int)SourceKind.Discourse}, {(int)SourceAuthKind.DiscourseUserApiKey}, 'D', 'forum.example', 443, true, 'owner', 'p', '', true, now(), '4711', '{ClientId}', {(int)SourceProcessingMode.Distill})");
    }

    private static async Task InsertMisskeyAsync(DistillDbContext context)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Server",
            Host = Host, Port = 443, UseSsl = true, UserName = "owner", ProtectedSecret = "p", IsEnabled = true, CreatedUtc = Now,
            ExternalUserId = UserId, ProcessingMode = SourceProcessingMode.Distill,
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "note:9zyxwvutsr", Platform = MessagePlatform.Misskey,
            SenderName = "anna", Subject = string.Empty, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Mention, ExcludedFromAi = true,
        };
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Server", Gist = "Gist", Importance = 3, Reason = "Reason",
            Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
        });
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "9abcdefghi",
        });
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.NotificationList, ConversationId = ChatKey,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "9abcdefghj",
        });
        await context.SaveChangesAsync();
    }
}
