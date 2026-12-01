// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MastodonRepositoryTests
{
    private const string Host = "social.example";
    private const string OtherHost = "other.example";
    private const string AccountId = "109876543210987654";
    private const string OtherAccountId = "42";
    private const string StoredSecret = "protected-token";
    private const string NewSecret = "protected-token-renewed";

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task AddMastodon_stores_the_account_and_returns_true()
    {
        var account = Account();
        await using var context = TestDatabase.CreateContext();

        (await new SourceAccountRepository(context).AddMastodonAsync(account, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.Id.ShouldBe(account.Id);
        stored.Kind.ShouldBe(SourceKind.Mastodon);
        stored.AuthKind.ShouldBe(SourceAuthKind.MastodonToken);
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(MastodonDefaults.HttpsPort);
        stored.UseSsl.ShouldBeTrue();
        stored.ExternalUserId.ShouldBe(AccountId);
        stored.ProtectedSecret.ShouldBe(StoredSecret);
    }

    [Test]
    public async Task AddMastodon_returns_false_for_the_same_instance_and_user()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddMastodonAsync(Account(), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddMastodonAsync(Account(), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddMastodonAsync(Account(OtherHost), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddMastodonAsync(Account(userId: OtherAccountId), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(3);
    }

    [TestCase("Social.Example")]
    [TestCase("social.example/")]
    [TestCase("https://social.example")]
    [TestCase("localhost")]
    [TestCase("")]
    public async Task AddMastodon_refuses_a_host_that_the_rule_would_change_or_refuse(string host)
    {
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddMastodonAsync(Account(host), CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [TestCase("abc")]
    [TestCase("")]
    [TestCase(null)]
    [TestCase("012")]
    [TestCase("1234567890123456789012345")]
    public async Task AddMastodon_refuses_a_non_numeric_user_id(string? userId)
    {
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddMastodonAsync(Account(userId: userId), CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task AddMastodon_refuses_a_secret_over_the_limit()
    {
        var account = Account();
        account.ProtectedSecret = new string('x', FieldLimits.MaxProtectedSecretLength + 1);
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddMastodonAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [TestCase(SourceKind.Mastodon, SourceAuthKind.Password)]
    [TestCase(SourceKind.Slack, SourceAuthKind.MastodonToken)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MastodonToken)]
    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    public async Task AddMastodon_refuses_another_pair(SourceKind kind, SourceAuthKind authKind)
    {
        var account = Account();
        account.Kind = kind;
        account.AuthKind = authKind;
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddMastodonAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_lost_race_returns_false_and_leaves_one_row()
    {
        var interceptor = new CompetingRowInterceptor(Account());
        var options = TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options;
        await using var context = new DistillDbContext(options);

        var added = await new SourceAccountRepository(context).AddMastodonAsync(Account(), CancellationToken.None);

        interceptor.Fired.ShouldBeTrue();
        added.ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task SaveRenewedMastodonToken_replaces_only_the_secret_and_clears_flag_and_error()
    {
        var account = Account();
        account.NeedsSignIn = true;
        account.LastError = "SignInRequired";
        account.DisplayName = "Kept name";
        account.ProcessingMode = SourceProcessingMode.NotifyOnly;
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddMastodonAsync(account, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var renewed = await new SourceAccountRepository(write)
            .SaveRenewedMastodonTokenAsync(account.Id, Host, AccountId, NewSecret, CancellationToken.None);

        renewed.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
        stored.DisplayName.ShouldBe("Kept name");
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.Host.ShouldBe(Host);
        stored.ExternalUserId.ShouldBe(AccountId);
    }

    [Test]
    public async Task SaveRenewedMastodonToken_does_nothing_for_another_host_or_user_id_or_kind()
    {
        var account = Account();
        var slack = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "S", Host = Host,
            UserName = "anna", ProtectedSecret = StoredSecret, IsEnabled = true, CreatedUtc = Now, ExternalTeamId = "T0TEAM01",
            ExternalUserId = AccountId,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(seed);
            await repository.AddMastodonAsync(account, CancellationToken.None);
            await repository.AddSlackAsync(slack, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var writer = new SourceAccountRepository(write);
        (await writer.SaveRenewedMastodonTokenAsync(account.Id, OtherHost, AccountId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMastodonTokenAsync(account.Id, Host, OtherAccountId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMastodonTokenAsync(Guid.NewGuid(), Host, AccountId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMastodonTokenAsync(slack.Id, Host, AccountId, NewSecret, CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.Select(stored => stored.ProtectedSecret).Distinct().ToListAsync()).ShouldBe([StoredSecret]);
    }

    [Test]
    public async Task SaveRenewedMastodonToken_refuses_a_secret_over_the_limit()
    {
        var account = Account();
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddMastodonAsync(account, CancellationToken.None);

        await Should.ThrowAsync<ArgumentException>(() => repository.SaveRenewedMastodonTokenAsync(
            account.Id, Host, AccountId, new string('x', FieldLimits.MaxProtectedSecretLength + 1), CancellationToken.None));
    }

    [Test]
    public async Task Deleting_the_account_removes_references_notes_and_the_cursor()
    {
        var account = Account();
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "100:200", Platform = MessagePlatform.Mastodon,
            SenderName = "Anna", Subject = Host, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Mention, ExcludedFromAi = true,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddMastodonAsync(account, CancellationToken.None);
            seed.MessageRefs.Add(reference);
            seed.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Mastodon", Gist = "Gist", Importance = 3, Reason = "Reason",
                Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
            });
            seed.ChatCursors.Add(new ChatCursor
            {
                Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.NotificationList, ConversationId = string.Empty,
                ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "100",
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

    private static SourceAccount Account(string host = Host, string? userId = AccountId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon", Host = host,
        Port = MastodonDefaults.HttpsPort, UseSsl = true, UserName = $"owner@{host}", ProtectedSecret = StoredSecret, IsEnabled = true,
        CreatedUtc = Now, ExternalUserId = userId, ProcessingMode = SourceProcessingMode.Distill,
    };
}
