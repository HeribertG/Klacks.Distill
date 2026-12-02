// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the Discourse invariants of migration DiscourseSource with plain SQL (no Distill code involved): the pair of kind
/// 8 and sign-in kind 7 is the only pair of that kind, a Discourse row has a host, TLS, port 443, a numeric forum user id, a 32-hex
/// client id and a protected key, one account per forum host and forum user, no mode check, and a reference of a Discourse account
/// never loses its AI exclusion.
/// </summary>
[TestFixture]
public class DiscourseSchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string RaisedException = "P0001";
    private const string ForumUserId = "4711";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string Host = "forum.example";
    private const string OtherHost = "other.example";
    private const string ClearedMessage = "excluded_from_ai cannot be cleared";

    private static readonly string KindPairRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.KindPairName}";
    private static readonly string IdsRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.DiscourseIdsName}";
    private static readonly string SameAccountRefused = $"{UniqueViolation}/{SourceAccountCheckConstraints.DiscourseUserIndexName}";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_pair_constraint_admits_8_with_7_and_nothing_else_of_kind_8()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.Password).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.MastodonToken).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)SourceAuthKind.PublicProfile).ToString()))))
            .ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "kind", ((int)SourceKind.Mastodon).ToString())))).ShouldBe(KindPairRefused);
    }

    [TestCase("host", "''")]
    [TestCase("host", "'   '")]
    [TestCase("use_ssl", "false")]
    [TestCase("port", "80")]
    [TestCase("port", "0")]
    [TestCase("external_user_id", "NULL")]
    [TestCase("external_user_id", "''")]
    [TestCase("external_user_id", "'0'")]
    [TestCase("external_user_id", "'012'")]
    [TestCase("external_user_id", "'12a'")]
    [TestCase("external_user_id", "'1234567890123456789'")]
    [TestCase("external_team_id", "NULL")]
    [TestCase("external_team_id", "''")]
    [TestCase("external_team_id", "'0123456789ABCDEF0123456789ABCDEF'")]
    [TestCase("external_team_id", "'0123456789abcdef0123456789abcde'")]
    [TestCase("external_team_id", "'0123456789abcdef0123456789abcdeg'")]
    [TestCase("external_team_id", "'0123456789abcdef-123456789abcdef'")]
    [TestCase("protected_secret", "''")]
    public async Task A_row_without_host_tls_443_numeric_user_id_hex_client_id_or_secret_is_refused(string column, string value)
    {
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), column, value)))).ShouldBe(IdsRefused);
    }

    [Test]
    public async Task A_user_id_of_exactly_18_digits_is_accepted()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", "'123456789012345678'")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_same_forum_user_on_two_hosts_is_two_accounts_but_twice_on_one_host_conflicts()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await FailureOfAsync(Insert(Guid.NewGuid(), Row()))).ShouldBe(SameAccountRefused);
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "host", $"'{OtherHost}'")));
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", "'42'")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(3);
    }

    [Test]
    public async Task The_index_does_not_touch_other_kinds()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        await ExecuteAsync(Insert(Guid.NewGuid(), MastodonRow()));
        await ExecuteAsync(Insert(Guid.NewGuid(), SlackRow("T0TEAM01")));
        await ExecuteAsync(Insert(Guid.NewGuid(), SlackRow("T0TEAM02")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(4);
        (await CountAsync(
                $"SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = '{SourceAccountCheckConstraints.DiscourseUserIndexName}' AND indexdef LIKE '%WHERE (kind = 8)%'"))
            .ShouldBe(1);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_discourse_row_may_be_distill_or_notify_only(SourceProcessingMode mode)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "processing_mode", ((int)mode).ToString())));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_trigger_still_forbids_clearing_excluded_from_ai_on_a_discourse_reference()
    {
        var account = Guid.NewGuid();
        var reference = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));
        await ExecuteAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{reference}', '{account}', '2073413', {(int)MessagePlatform.Discourse}, 'anna', 'anna', 'Topic', now(), 1, 0, now(), {(int)ChatContext.Mention}, true)");

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"UPDATE message_ref SET excluded_from_ai = false WHERE id = '{reference}'"));

        exception.SqlState.ShouldBe(RaisedException);
        exception.MessageText.ShouldContain(ClearedMessage);
    }

    private static Dictionary<string, string> Row() => new()
    {
        ["kind"] = ((int)SourceKind.Discourse).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.DiscourseUserApiKey).ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "443",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{ForumUserId}'",
        ["external_team_id"] = $"'{ClientId}'",
        ["protected_secret"] = "'p'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static Dictionary<string, string> With(Dictionary<string, string> row, string column, string value)
    {
        row[column] = value;
        return row;
    }

    private static Dictionary<string, string> MastodonRow() => new()
    {
        ["kind"] = ((int)SourceKind.Mastodon).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.MastodonToken).ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "443",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{ForumUserId}'",
        ["protected_secret"] = "'p'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static Dictionary<string, string> SlackRow(string teamId) => new()
    {
        ["kind"] = ((int)SourceKind.Slack).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.SlackUserToken).ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "0",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{ForumUserId}'",
        ["external_team_id"] = $"'{teamId}'",
        ["protected_secret"] = "'p'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static string Insert(Guid id, Dictionary<string, string> row) =>
        "INSERT INTO source_account (id, display_name, user_name, folder, is_enabled, created_utc, " +
        $"{string.Join(", ", row.Keys)}) VALUES ('{id}', 'D', 'owner', '', true, now(), {string.Join(", ", row.Values)})";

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
