// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class HackerNewsRepositoryTests
{
    private const string UserId = "owner";

    private static readonly DateTime Now = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task AddHackerNews_stores_and_returns_true()
    {
        var account = Account();
        await using var context = TestDatabase.CreateContext();

        (await new SourceAccountRepository(context).AddHackerNewsAsync(account, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.Id.ShouldBe(account.Id);
        stored.Kind.ShouldBe(SourceKind.HackerNews);
        stored.AuthKind.ShouldBe(SourceAuthKind.PublicProfile);
        stored.Host.ShouldBeEmpty();
        stored.ProtectedSecret.ShouldBeEmpty();
        stored.UserName.ShouldBe(UserId);
        stored.ExternalUserId.ShouldBe(UserId);
    }

    [Test]
    public async Task AddHackerNews_returns_false_for_the_same_user_id()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddHackerNewsAsync(Account(), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddHackerNewsAsync(Account(), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddHackerNewsAsync(Account("Owner"), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(2);
    }

    [TestCase("secret")]
    [TestCase("host")]
    [TestCase("bad-id")]
    [TestCase("null-id")]
    [TestCase("user-name")]
    [TestCase("pair")]
    [TestCase("other-kind")]
    public async Task AddHackerNews_refuses_a_secret_a_host_a_bad_id_or_another_pair(string defect)
    {
        var account = Account();
        switch (defect)
        {
            case "secret":
                account.ProtectedSecret = "p";
                break;
            case "host":
                account.Host = "hacker-news.firebaseio.com";
                break;
            case "bad-id":
                account.ExternalUserId = "p g";
                account.UserName = "p g";
                break;
            case "null-id":
                account.ExternalUserId = null;
                break;
            case "user-name":
                account.UserName = "Owner";
                break;
            case "pair":
                account.AuthKind = SourceAuthKind.Password;
                break;
            case "other-kind":
                account.Kind = SourceKind.Mastodon;
                break;
        }

        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddHackerNewsAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_lost_race_returns_false_and_leaves_one_row()
    {
        var interceptor = new CompetingRowInterceptor(Account());
        var options = TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options;
        await using var context = new DistillDbContext(options);

        var added = await new SourceAccountRepository(context).AddHackerNewsAsync(Account(), CancellationToken.None);

        interceptor.Fired.ShouldBeTrue();
        added.ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Deleting_the_account_removes_references_notes_and_the_cursor()
    {
        var account = Account();
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "200:100", Platform = MessagePlatform.HackerNews,
            SenderName = "anna", Subject = "Hacker News", ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Reply, ExcludedFromAi = true,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddHackerNewsAsync(account, CancellationToken.None);
            seed.MessageRefs.Add(reference);
            seed.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Hacker News", Gist = "Gist", Importance = 3, Reason = "Reason",
                Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
            });
            seed.ChatCursors.Add(new ChatCursor
            {
                Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
                ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "200",
            });
            await seed.SaveChangesAsync();
        }

        await using (var write = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(write).RemoveAsync(account.Id, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
    }

    private static SourceAccount Account(string userId = UserId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, DisplayName = userId,
        Host = string.Empty, Port = 0, UseSsl = false, UserName = userId, ProtectedSecret = string.Empty, Folder = string.Empty,
        IsEnabled = true, CreatedUtc = Now, ExternalUserId = userId, ProcessingMode = SourceProcessingMode.Distill,
    };
}
