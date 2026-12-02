// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class DiscourseRepositoryTests
{
    private const string Host = "forum.example";
    private const string OtherHost = "other.example";
    private const string ForumUserId = "4711";
    private const string OtherForumUserId = "42";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string OtherClientId = "fedcba9876543210fedcba9876543210";
    private const string StoredSecret = "protected-key";
    private const string NewSecret = "protected-key-renewed";

    private static readonly DateTime Now = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task AddDiscourse_stores_and_returns_true()
    {
        var account = Account();
        await using var context = TestDatabase.CreateContext();

        (await new SourceAccountRepository(context).AddDiscourseAsync(account, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.Id.ShouldBe(account.Id);
        stored.Kind.ShouldBe(SourceKind.Discourse);
        stored.AuthKind.ShouldBe(SourceAuthKind.DiscourseUserApiKey);
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(NetworkDefaults.HttpsPort);
        stored.UseSsl.ShouldBeTrue();
        stored.ExternalUserId.ShouldBe(ForumUserId);
        stored.ExternalTeamId.ShouldBe(ClientId);
        stored.ProtectedSecret.ShouldBe(StoredSecret);
    }

    [Test]
    public async Task AddDiscourse_returns_false_for_the_same_host_and_user()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddDiscourseAsync(Account(), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddDiscourseAsync(Account(clientId: OtherClientId), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddDiscourseAsync(Account(OtherHost), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddDiscourseAsync(Account(userId: OtherForumUserId), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(3);
    }

    [TestCase("pair")]
    [TestCase("other-kind")]
    [TestCase("empty-secret")]
    [TestCase("long-secret")]
    [TestCase("host-case")]
    [TestCase("host-url")]
    [TestCase("host-private")]
    [TestCase("host-empty")]
    [TestCase("port")]
    [TestCase("no-tls")]
    [TestCase("user-id")]
    [TestCase("null-user-id")]
    [TestCase("client-id")]
    [TestCase("null-client-id")]
    public async Task AddDiscourse_refuses_each_invalid_shape(string defect)
    {
        var account = Account();
        switch (defect)
        {
            case "pair":
                account.AuthKind = SourceAuthKind.MastodonToken;
                break;
            case "other-kind":
                account.Kind = SourceKind.Mastodon;
                break;
            case "empty-secret":
                account.ProtectedSecret = string.Empty;
                break;
            case "long-secret":
                account.ProtectedSecret = new string('x', FieldLimits.MaxProtectedSecretLength + 1);
                break;
            case "host-case":
                account.Host = "Forum.Example";
                break;
            case "host-url":
                account.Host = "https://forum.example";
                break;
            case "host-private":
                account.Host = "localhost";
                break;
            case "host-empty":
                account.Host = string.Empty;
                break;
            case "port":
                account.Port = 8443;
                break;
            case "no-tls":
                account.UseSsl = false;
                break;
            case "user-id":
                account.ExternalUserId = "012";
                break;
            case "null-user-id":
                account.ExternalUserId = null;
                break;
            case "client-id":
                account.ExternalTeamId = ClientId.ToUpperInvariant();
                break;
            case "null-client-id":
                account.ExternalTeamId = null;
                break;
        }

        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddDiscourseAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_lost_race_returns_false_and_leaves_one_row()
    {
        var interceptor = new CompetingRowInterceptor(Account());
        var options = TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options;
        await using var context = new DistillDbContext(options);

        var added = await new SourceAccountRepository(context).AddDiscourseAsync(Account(), CancellationToken.None);

        interceptor.Fired.ShouldBeTrue();
        added.ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Renew_replaces_the_secret_and_clears_flag_and_error()
    {
        var account = Account();
        account.NeedsSignIn = true;
        account.LastError = "SignInRequired";
        account.DisplayName = "Kept name";
        account.ProcessingMode = SourceProcessingMode.NotifyOnly;
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddDiscourseAsync(account, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var renewed = await new SourceAccountRepository(write)
            .SaveRenewedDiscourseKeyAsync(account.Id, Host, ForumUserId, ClientId, NewSecret, CancellationToken.None);

        renewed.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
        stored.DisplayName.ShouldBe("Kept name");
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.Host.ShouldBe(Host);
        stored.ExternalUserId.ShouldBe(ForumUserId);
        stored.ExternalTeamId.ShouldBe(ClientId);
    }

    [Test]
    public async Task Renew_with_another_host_user_or_client_changes_nothing()
    {
        var account = Account();
        var mastodon = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "M", Host = Host,
            Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = "owner", ProtectedSecret = StoredSecret, IsEnabled = true,
            CreatedUtc = Now, ExternalUserId = ForumUserId, ExternalTeamId = ClientId, ProcessingMode = SourceProcessingMode.Distill,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(seed);
            await repository.AddDiscourseAsync(account, CancellationToken.None);
            await repository.AddMastodonAsync(mastodon, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var writer = new SourceAccountRepository(write);
        (await writer.SaveRenewedDiscourseKeyAsync(account.Id, OtherHost, ForumUserId, ClientId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedDiscourseKeyAsync(account.Id, Host, OtherForumUserId, ClientId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedDiscourseKeyAsync(account.Id, Host, ForumUserId, OtherClientId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedDiscourseKeyAsync(Guid.NewGuid(), Host, ForumUserId, ClientId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedDiscourseKeyAsync(mastodon.Id, Host, ForumUserId, ClientId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        await Should.ThrowAsync<ArgumentException>(() =>
            writer.SaveRenewedDiscourseKeyAsync(account.Id, Host, ForumUserId, ClientId, string.Empty, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => writer.SaveRenewedDiscourseKeyAsync(
            account.Id, Host, ForumUserId, ClientId, new string('x', FieldLimits.MaxProtectedSecretLength + 1), CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.Select(stored => stored.ProtectedSecret).Distinct().ToListAsync()).ShouldBe([StoredSecret]);
    }

    [Test]
    public async Task Deleting_the_account_removes_references_notes_and_the_cursor()
    {
        var account = Account();
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "2073413", Platform = MessagePlatform.Discourse,
            SenderName = "anna", Subject = "Topic", ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Reply, ExcludedFromAi = true,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddDiscourseAsync(account, CancellationToken.None);
            seed.MessageRefs.Add(reference);
            seed.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Forum", Gist = "Gist", Importance = 3, Reason = "Reason",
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

    private static SourceAccount Account(string host = Host, string? userId = ForumUserId, string? clientId = ClientId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, DisplayName = "Forum",
        Host = host, Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = "owner", ProtectedSecret = StoredSecret,
        Folder = string.Empty, IsEnabled = true, CreatedUtc = Now, ExternalUserId = userId, ExternalTeamId = clientId,
        ProcessingMode = SourceProcessingMode.Distill,
    };
}
