// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the Misskey invariants of migration MisskeySource with plain SQL (no Distill code involved): the pair of kind
/// 6 and sign-in kind 6 is the only pair of that kind, a Misskey row has a host, TLS, port 443, a Misskey user id of 10 to 26 ASCII
/// letters and digits and a protected token, one account per server host and user id, no mode check, and a reference of a Misskey
/// account never loses its AI exclusion. A chat cursor row and a notification cursor row of one account may coexist.
/// </summary>
[TestFixture]
public class MisskeySchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const string RaisedException = "P0001";
    private const string UserId = "9abcdefghi";
    private const string Host = "misskey.example";
    private const string OtherHost = "other.example";
    private const string ClearedMessage = "excluded_from_ai cannot be cleared";
    private const string ChatKey = "chat";

    private static readonly string KindPairRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.KindPairName}";
    private static readonly string IdsRefused = $"{CheckViolation}/{SourceAccountCheckConstraints.MisskeyIdsName}";
    private static readonly string SameAccountRefused = $"{UniqueViolation}/{SourceAccountCheckConstraints.MisskeyUserIndexName}";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_pair_constraint_admits_6_with_6_and_nothing_else_of_kind_6()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
        foreach (var authKind in Enum.GetValues<SourceAuthKind>().Where(kind => kind != SourceAuthKind.MisskeyToken))
        {
            (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "auth_kind", ((int)authKind).ToString()))))
                .ShouldBe(KindPairRefused, authKind.ToString());
        }

        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "kind", ((int)SourceKind.Mastodon).ToString())))).ShouldBe(KindPairRefused);
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), "kind", ((int)SourceKind.Slack).ToString())))).ShouldBe(KindPairRefused);
    }

    [TestCase("host", "''")]
    [TestCase("host", "'   '")]
    [TestCase("use_ssl", "false")]
    [TestCase("port", "80")]
    [TestCase("port", "0")]
    [TestCase("external_user_id", "NULL")]
    [TestCase("external_user_id", "''")]
    [TestCase("external_user_id", "'9abcdefgh'")]
    [TestCase("external_user_id", "'9abcdefghijklmnopqrstuvwxyz'")]
    [TestCase("external_user_id", "'9abcdefgh-'")]
    [TestCase("external_user_id", "'9abcdefgh_'")]
    [TestCase("external_user_id", "'9abcdefgh '")]
    [TestCase("external_user_id", "' 9abcdefghi'")]
    [TestCase("external_user_id", "'9abcdefghi\n'")]
    [TestCase("external_user_id", "'9abcdefghä'")]
    [TestCase("protected_secret", "''")]
    public async Task A_row_without_host_tls_443_valid_user_id_or_secret_is_refused(string column, string value)
    {
        (await FailureOfAsync(Insert(Guid.NewGuid(), With(Row(), column, value)))).ShouldBe(IdsRefused);
    }

    [TestCase("0123456789")]
    [TestCase("0123456789abcdefABCDEFghij")]
    [TestCase("g0a1b2c3d4e5f6a7b8c9d0e1")]
    [TestCase("01HZX3Q7M8N9P0R1S2T3V4W5X6")]
    public async Task A_user_id_of_10_to_26_ascii_letters_and_digits_is_accepted(string userId)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", $"'{userId}'")));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_team_id_is_not_part_of_a_misskey_row()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account WHERE external_team_id IS NULL")).ShouldBe(1);
    }

    [Test]
    public async Task The_same_user_id_on_two_hosts_is_two_accounts_but_twice_on_one_host_conflicts()
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), Row()));

        (await FailureOfAsync(Insert(Guid.NewGuid(), Row()))).ShouldBe(SameAccountRefused);
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "host", $"'{OtherHost}'")));
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "external_user_id", "'0123456789'")));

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
                $"SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE indexname = '{SourceAccountCheckConstraints.MisskeyUserIndexName}' AND indexdef LIKE '%WHERE (kind = 6)%'"))
            .ShouldBe(1);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_misskey_row_may_be_distill_or_notify_only(SourceProcessingMode mode)
    {
        await ExecuteAsync(Insert(Guid.NewGuid(), With(Row(), "processing_mode", ((int)mode).ToString())));

        (await CountAsync("SELECT count(*)::int AS \"Value\" FROM source_account")).ShouldBe(1);
    }

    [Test]
    public async Task The_trigger_still_forbids_clearing_excluded_from_ai_on_a_misskey_reference()
    {
        var account = Guid.NewGuid();
        var reference = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));
        await ExecuteAsync(
            "INSERT INTO message_ref (id, source_account_id, external_id, platform, sender_name, sender_address, subject, received_utc, state, attempts, created_utc, chat_context, excluded_from_ai) " +
            $"VALUES ('{reference}', '{account}', 'note:9zyxwvutsr', {(int)MessagePlatform.Misskey}, 'anna', '@anna', '', now(), 1, 0, now(), {(int)ChatContext.Mention}, true)");

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync($"UPDATE message_ref SET excluded_from_ai = false WHERE id = '{reference}'"));

        exception.SqlState.ShouldBe(RaisedException);
        exception.MessageText.ShouldContain(ClearedMessage);
    }

    [Test]
    public async Task Two_notification_list_cursors_with_different_conversation_ids_coexist()
    {
        var account = Guid.NewGuid();
        await ExecuteAsync(Insert(account, Row()));

        await using (var context = TestDatabase.CreateContext())
        {
            context.ChatCursors.Add(Cursor(account, string.Empty, "100"));
            context.ChatCursors.Add(Cursor(account, ChatKey, "200"));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.Where(cursor => cursor.SourceAccountId == account).CountAsync()).ShouldBe(2);
        await using var duplicate = TestDatabase.CreateContext();
        duplicate.ChatCursors.Add(Cursor(account, ChatKey, "300"));
        await Should.ThrowAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
    }

    private static ChatCursor Cursor(Guid account, string conversationId, string lastTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = account, CursorKind = ChatCursorKind.NotificationList, ConversationId = conversationId,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastTs,
    };

    private static Dictionary<string, string> Row() => new()
    {
        ["kind"] = ((int)SourceKind.Misskey).ToString(),
        ["auth_kind"] = ((int)SourceAuthKind.MisskeyToken).ToString(),
        ["host"] = $"'{Host}'",
        ["port"] = "443",
        ["use_ssl"] = "true",
        ["external_user_id"] = $"'{UserId}'",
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
        ["external_user_id"] = "'4711'",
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
        ["external_user_id"] = $"'{UserId}'",
        ["external_team_id"] = $"'{teamId}'",
        ["protected_secret"] = "'p'",
        ["processing_mode"] = ((int)SourceProcessingMode.Distill).ToString(),
    };

    private static string Insert(Guid id, Dictionary<string, string> row) =>
        "INSERT INTO source_account (id, display_name, user_name, folder, is_enabled, created_utc, " +
        $"{string.Join(", ", row.Keys)}) VALUES ('{id}', 'M', 'owner', '', true, now(), {string.Join(", ", row.Values)})";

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
