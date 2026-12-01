// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the Mastodon invariants of migration MastodonSource with plain SQL (no Distill code involved): the pair of kind
/// 5 and sign-in kind 5 is the only pair of that kind, a Mastodon row has a host, TLS, port 443 and a numeric account id, one account
/// per instance and account id, no mode check, and a reference of a Mastodon account never loses its AI exclusion.
/// </summary>
[TestFixture]
public class MastodonSchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string RaisedException = "P0001";
    private const string AccountId = "109876543210987654";
    private const string Host = "social.example";
    private const string OtherHost = "other.example";
    private const string SlackTeam = "T0TEAM01";
    private const string ClearedMessage = "excluded_from_ai cannot be cleared";

    private static readonly string KindPairRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.KindPairName}";
    private static readonly string IdsRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.MastodonIdsName}";
    private static readonly string SameAccountRefused = $"{UniqueViolation}/{SourceAccountCheckConstraints.MastodonUserIndexName}";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_kind_pair_constraint_admits_mastodon_with_its_token_and_nothing_else_of_kind_5()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
        (await FailureOfAsync(Insert(Guid.NewGuid(), Row(authKind: (int)SourceAuthKind.Password)))).ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), Row(authKind: (int)SourceAuthKind.SlackUserToken)))).ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), Row(kind: (int)SourceKind.Imap)))).ShouldBe(KindPairRefused);
    }

    [TestCase("host", "''")]
    [TestCase("host", "'   '")]
    [TestCase("use_ssl", "false")]
    [TestCase("port", "80")]
    [TestCase("port", "0")]
    [TestCase("external_user_id", "NULL")]
    [TestCase("external_user_id", "''")]
    [TestCase("external_user_id", "'12a'")]
    [TestCase("external_user_id", "'-12'")]
    [TestCase("external_user_id", "'1234567890123456789012345'")]
    public async Task A_mastodon_row_needs_a_host_ssl_port_443_and_a_numeric_external_user_id(string column, string value)
    {
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), column, value)))).ShouldBe(IdsRefused);
    }

    [Test]
    public async Task Two_accounts_of_one_instance_and_id_conflict_but_the_same_id_on_another_host_does_not()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await FailureOfAsync(Insert(Guid.NewGuid(), Row()))).ShouldBe(SameAccountRefused);
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "host", $"'{OtherHost}'")));
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", "'42'")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(3);
    }

    [Test]
    public async Task The_mastodon_index_does_not_touch_slack_or_telegram_rows()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        await ExecuteAsync(Insert(Guid.NewGuid(), SlackRow(SlackTeam)));
        await ExecuteAsync(Insert(Guid.NewGuid(), SlackRow("T0TEAM02")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account WHERE kind = 1")).ShouldBe(2);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_mastodon_row_may_be_distill_or_notify_only(SourceProcessingMode mode)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "processing_mode", ((int)mode).ToString())));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_trigger_still_forbids_clearing_excluded_from_ai_on_a_mastodon_reference()
    {
        var account = Guid.NewGuid();
        var reference = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));
        await ExecuteAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{reference}', '{account}', '100:200', {(int)MessagePlatform.Mastodon}, 'A', 'a@{Host}', '{Host}', now(), 1, 0, now(), {(int)ChatContext.Mention}, true)");

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"UPDATE message_ref SET excluded_from_ai = false WHERE id = '{reference}'"));

        exception.SqlState.ShouldBe(RaisedException);
        exception.MessageText.ShouldContain(ClearedMessage);
    }

    private static Dictionary<string, string> Row(int kind = (int)SourceKind.Mastodon, int authKind = (int)SourceAuthKind.MastodonToken) => new()
    {
        ["kind"] = kind.ToString(),
        ["auth_kind"] = authKind.ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "443",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{AccountId}'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static Dictionary<string, string> With(Dictionary<string, string> row, string column, string value)
    {
        row[column] = value;
        return row;
    }

    private static Dictionary<string, string> SlackRow(string teamId) => new()
    {
        ["kind"] = ((int)SourceKind.Slack).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.SlackUserToken).ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "0",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{AccountId}'",
        ["external_team_id"] = $"'{teamId}'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static string Insert(Guid id, Dictionary<string, string> row) =>
        "INSERT INTO source_account (id, display_name, user_name, protected_secret, folder, is_enabled, created_utc, " +
        $"{string.Join(", ", row.Keys)}) VALUES ('{id}', 'M', 'owner@{Host}', 'p', '', true, now(), {string.Join(", ", row.Values)})";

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
