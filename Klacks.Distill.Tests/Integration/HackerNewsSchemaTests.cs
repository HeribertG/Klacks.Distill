// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the Hacker News invariants of migration HackerNewsSource with plain SQL: the pair of kind 7 and sign-in kind 8
/// is the only pair of that kind, a Hacker News row stores no secret and no host and its user name equals its HN user id, one account
/// per HN user id (case-sensitive), no mode check, and a reference of such an account never loses its AI exclusion.
/// </summary>
[TestFixture]
public class HackerNewsSchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string RaisedException = "P0001";
    private const string UserId = "owner";
    private const string ClearedMessage = "excluded_from_ai cannot be cleared";

    private static readonly string KindPairRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.KindPairName}";
    private static readonly string IdsRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.HackerNewsIdsName}";
    private static readonly string SameAccountRefused = $"{UniqueViolation}/{SourceAccountCheckConstraints.HackerNewsUserIndexName}";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_pair_constraint_admits_7_with_8_and_nothing_else_of_kind_7()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.Password).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.MastodonToken).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "kind", ((int)SourceKind.Imap).ToString())))).ShouldBe(KindPairRefused);
    }

    [TestCase("protected_secret", "'p'")]
    [TestCase("host", "'hacker-news.firebaseio.com'")]
    [TestCase("external_user_id", "NULL")]
    [TestCase("external_user_id", "''")]
    [TestCase("external_user_id", "'p g'")]
    [TestCase("external_user_id", "'pg.json'")]
    [TestCase("external_user_id", "'pg/x'")]
    [TestCase("user_name", "'Owner'")]
    public async Task A_hacker_news_row_with_a_secret_a_host_a_bad_user_id_or_a_different_user_name_is_refused(string column, string value)
    {
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), column, value)))).ShouldBe(IdsRefused);
    }

    [Test]
    public async Task Pg_and_pg_are_two_accounts_but_pg_twice_conflicts()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row("pg")));
        await ExecuteAsync(Insert(Guid.NewGuid(), Row("Pg")));

        (await FailureOfAsync(Insert(Guid.NewGuid(), Row("pg")))).ShouldBe(SameAccountRefused);
        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(2);
    }

    [Test]
    public async Task The_index_does_not_touch_other_kinds()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        await ExecuteAsync(MailInsert(Guid.NewGuid()));
        await ExecuteAsync(MailInsert(Guid.NewGuid()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = 0")).ShouldBe(2);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_hacker_news_row_may_be_distill_or_notify_only(SourceProcessingMode mode)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "processing_mode", ((int)mode).ToString())));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_trigger_still_forbids_clearing_excluded_from_ai_on_a_hacker_news_reference()
    {
        var account = Guid.NewGuid();
        var reference = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));
        await ExecuteAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{reference}', '{account}', '200:100', {(int)MessagePlatform.HackerNews}, 'a', 'a', 'Hacker News', now(), 1, 0, now(), {(int)ChatContext.Reply}, true)");

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"UPDATE message_ref SET excluded_from_ai = false WHERE id = '{reference}'"));

        exception.SqlState.ShouldBe(RaisedException);
        exception.MessageText.ShouldContain(ClearedMessage);
    }

    private static Dictionary<string, string> Row(string userId = UserId) => new()
    {
        ["kind"] = ((int)SourceKind.HackerNews).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.PublicProfile).ToString(),
        ["host"] = "''",
        ["port"] = "0",
        ["use_ssl"] = "false",
        ["user_name"] = $"'{userId}'",
        ["protected_secret"] = "''",
        ["external_user_id"] = $"'{userId}'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static Dictionary<string, string> With(Dictionary<string, string> row, string column, string value)
    {
        row[column] = value;
        return row;
    }

    private static string Insert(Guid id, Dictionary<string, string> row) =>
        "INSERT INTO source_account (id, display_name, folder, is_enabled, created_utc, " +
        $"{string.Join(", ", row.Keys)}) VALUES ('{id}', 'H', '', true, now(), {string.Join(", ", row.Values)})";

    private static string MailInsert(Guid id) =>
        "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id) " +
        $"VALUES ('{id}', {(int)SourceKind.Imap}, {(int)SourceAuthKind.Password}, 'M', 'imap.example.org', 993, true, 'm@example.org', 'p', 'INBOX', true, now(), '{UserId}')";

    private static async Task ExecuteAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task<int> CountAsync(string sql)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
    }

    private static async Task<string?> FailureOfAsync(string sql)
    {
        try
        {
            await ExecuteAsync(sql);
            return null;
        }
        catch (PostgresException exception)
        {
            return $"{exception.SqlState}/{exception.ConstraintName}";
        }
    }
}
