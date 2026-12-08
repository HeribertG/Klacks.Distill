// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The schema of Stage A of the note state: a note starts with no facts, an account steps back read notes by default, the database
/// keeps the read time in step with the read state. The partial index over the notes not done that Stage A first created is gone
/// again: it duplicated the unique index on the same column (every note list joins on <c>message_ref_id</c>, which the unique index
/// serves), and because its predicate reads <c>done_utc</c>, every done and reopen was an update PostgreSQL cannot do in place (no
/// HOT update), so every index of the row was written again; only the unique index remains.
/// </summary>
[TestFixture]
public class NoteStateSchemaTests
{
    private const string CheckViolation = "23514";
    private const string AccountId = "a1a1a1a1-a1a1-a1a1-a1a1-a1a1a1a1a1a1";
    private const string MessageId = "b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2";
    private const string NotDoneIndexName = "ix_message_note_not_done";

    private static readonly DateTime Seen = new(2026, 11, 28, 7, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_row_written_without_the_new_columns_has_no_facts_and_its_account_steps_back_when_read()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO source_account (id, kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) " +
            $"VALUES ('{AccountId}', 0, 'A', 'imap.test', 993, true, 'u', 'x', 'INBOX', true, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc) " +
            $"VALUES ('{MessageId}', '{AccountId}', '1:1', 0, 'S', 'a@b.c', 'Sub', now(), 1, 0, now())");
        await context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO message_note (id, message_ref_id, topic, gist, importance, reason, language, created_utc, expires_utc) " +
            $"VALUES (gen_random_uuid(), '{MessageId}', 'T', 'G', 4, 'R', 'en', now(), now())");

        (await context.Database.SqlQueryRaw<bool>(
                "SELECT done_utc IS NULL AND kept_open_utc IS NULL AND source_read_utc IS NULL AND source_checked_utc IS NULL " +
                "AND source_read_state = 0 AS \"Value\" FROM message_note")
            .SingleAsync()).ShouldBeTrue();
        (await context.Database.SqlQueryRaw<bool>("SELECT step_back_when_read AS \"Value\" FROM source_account").SingleAsync()).ShouldBeTrue();
    }

    [TestCase(SourceReadState.Unknown, false, true)]
    [TestCase(SourceReadState.Unknown, true, false)]
    [TestCase(SourceReadState.Unread, false, true)]
    [TestCase(SourceReadState.Unread, true, false)]
    [TestCase(SourceReadState.Read, true, true)]
    [TestCase(SourceReadState.Read, false, false)]
    [TestCase(SourceReadState.Gone, true, true)]
    [TestCase(SourceReadState.Gone, false, false)]
    [TestCase(SourceReadState.Deleted, true, true)]
    [TestCase(SourceReadState.Deleted, false, false)]
    public async Task The_read_time_is_stored_exactly_for_read_gone_and_deleted(SourceReadState state, bool withReadTime, bool stored)
    {
        var accountId = await NoteStateSeed.AccountAsync();

        var write = () => NoteStateSeed.NoteAsync(accountId, facts: note =>
        {
            note.SourceReadState = state;
            note.SourceReadUtc = withReadTime ? Seen : null;
        });

        if (stored)
        {
            await write();
            await using var check = TestDatabase.CreateContext();
            (await check.MessageNotes.SingleAsync()).SourceReadState.ShouldBe(state);
            return;
        }

        var refused = await Should.ThrowAsync<DbUpdateException>(write);
        var postgres = refused.InnerException.ShouldBeOfType<PostgresException>();
        postgres.SqlState.ShouldBe(CheckViolation);
        postgres.ConstraintName.ShouldBe(MessageNoteCheckConstraints.SourceReadUtcMatchesStateName);
    }

    [Test]
    public async Task The_notes_have_no_partial_index_over_the_notes_not_done_and_keep_the_unique_one_on_the_message_reference()
    {
        await using var context = TestDatabase.CreateContext();

        var definitions = await context.Database.SqlQueryRaw<string>(
                "SELECT indexdef AS \"Value\" FROM pg_indexes WHERE tablename = 'message_note' AND indexdef LIKE '%(message_ref_id)%'")
            .ToListAsync();

        definitions.ShouldHaveSingleItem().ShouldStartWith("CREATE UNIQUE INDEX");
        (await context.Database.SqlQueryRaw<int>(
                $"SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = '{NotDoneIndexName}'")
            .SingleAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_read_state_is_a_small_integer_column()
    {
        await using var context = TestDatabase.CreateContext();

        (await context.Database.SqlQueryRaw<string>(
                "SELECT data_type AS \"Value\" FROM information_schema.columns WHERE table_name = 'message_note' AND column_name = 'source_read_state'")
            .SingleAsync()).ShouldBe("smallint");
    }
}
