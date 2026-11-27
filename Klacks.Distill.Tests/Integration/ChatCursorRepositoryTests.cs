// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class ChatCursorRepositoryTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AccountB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(Account(AccountA, "U0AAAAA1"), Account(AccountB, "U0BBBBB1"));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Replace_updates_known_cursors_inserts_new_ones_and_removes_missing_ones_of_this_account_only()
    {
        var kept = Cursor(AccountA, "D0KEEP01", "1.000001");
        var dropped = Cursor(AccountA, "D0DROP01", "1.000002");
        var other = Cursor(AccountB, "D0OTHER1", "1.000003");
        await using (var context = TestDatabase.CreateContext())
        {
            context.ChatCursors.AddRange(kept, dropped, other);
            await context.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new ChatCursorRepository(context);
            var current = await repository.ListAsync(AccountA, CancellationToken.None);
            current.Count.ShouldBe(2);
            var update = current.Single(cursor => cursor.Id == kept.Id);
            update.LastTs = "2.000001";
            update.LastPolledUtc = Now;
            var added = Cursor(AccountA, "D0NEW001", "3.000001");

            await repository.ReplaceAsync(AccountA, [update, added], CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var stored = await check.ChatCursors.AsNoTracking().OrderBy(cursor => cursor.ConversationId).ToListAsync();
        stored.Select(cursor => cursor.ConversationId).ShouldBe(["D0KEEP01", "D0NEW001", "D0OTHER1"]);
        stored.Single(cursor => cursor.Id == kept.Id).LastTs.ShouldBe("2.000001");
        stored.Single(cursor => cursor.Id == kept.Id).LastPolledUtc.ShouldBe(Now);
    }

    [Test]
    public async Task A_cursor_of_another_account_is_refused_and_nothing_changes()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChatCursorRepository(context);

        await Should.ThrowAsync<ArgumentException>(() =>
            repository.ReplaceAsync(AccountA, [Cursor(AccountB, "D0WRONG1", "1.000001")], CancellationToken.None));

        (await context.ChatCursors.CountAsync()).ShouldBe(0);
    }

    private static SourceAccount Account(Guid id, string userId) => new()
    {
        Id = id, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "W", Host = "w.slack.com",
        UseSsl = true, UserName = "anna", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now, ExternalTeamId = "T0TEAM01",
        ExternalUserId = userId,
    };

    private static ChatCursor Cursor(Guid accountId, string conversationId, string lastTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, CursorKind = ChatCursorKind.Conversation, ConversationId = conversationId,
        ConversationLabel = "Anna", LastTs = lastTs,
    };
}
