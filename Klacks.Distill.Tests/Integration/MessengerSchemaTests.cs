// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database itself keeps one Slack account per workspace and Slack user, one cursor per conversation or thread, and removes the
/// cursors of a removed account.
/// </summary>
[TestFixture]
public class MessengerSchemaTests
{
    private const string TeamId = "T0TEAM01";
    private const string UserId = "U0SELF01";
    private const string Conversation = "D0CONV01";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_second_slack_account_for_the_same_workspace_and_user_is_refused()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(SlackAccount(Guid.NewGuid(), UserId));
            await context.SaveChangesAsync();
        }

        await using var second = TestDatabase.CreateContext();
        second.SourceAccounts.Add(SlackAccount(Guid.NewGuid(), UserId));

        var exception = await Should.ThrowAsync<DbUpdateException>(() => second.SaveChangesAsync());
        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Test]
    public async Task Another_slack_user_of_the_same_workspace_and_mail_accounts_without_ids_are_allowed()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(
            SlackAccount(Guid.NewGuid(), UserId), SlackAccount(Guid.NewGuid(), "U0OTHER1"), MailAccount(), MailAccount());

        await context.SaveChangesAsync();

        (await context.SourceAccounts.CountAsync()).ShouldBe(4);
    }

    [Test]
    public async Task A_cursor_is_unique_per_conversation_and_goes_with_its_account()
    {
        var accountId = Guid.NewGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(SlackAccount(accountId, UserId));
            context.ChatCursors.Add(Cursor(accountId));
            await context.SaveChangesAsync();
        }

        await using (var duplicate = TestDatabase.CreateContext())
        {
            duplicate.ChatCursors.Add(Cursor(accountId));
            var exception = await Should.ThrowAsync<DbUpdateException>(() => duplicate.SaveChangesAsync());
            exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        }

        await using var check = TestDatabase.CreateContext();
        await check.SourceAccounts.Where(account => account.Id == accountId).ExecuteDeleteAsync();
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }

    private static SourceAccount SlackAccount(Guid id, string userId) => new()
    {
        Id = id, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Workspace",
        Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now,
        ExternalTeamId = TeamId, ExternalUserId = userId,
    };

    private static SourceAccount MailAccount() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, DisplayName = "Mail", Host = "imap.example.test", Port = 993, UseSsl = true,
        UserName = "u", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static ChatCursor Cursor(Guid accountId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, CursorKind = ChatCursorKind.Conversation, ConversationId = Conversation,
        ConversationLabel = "Anna",
    };
}
