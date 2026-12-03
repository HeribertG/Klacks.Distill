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
public class MisskeyRepositoryTests
{
    private const string Host = "misskey.example";
    private const string OtherHost = "other.example";
    private const string UserId = "9abcdefghi";
    private const string OtherUserId = "0123456789";
    private const string StoredSecret = "protected-token";
    private const string NewSecret = "protected-token-renewed";
    private const string ChatKey = "chat";

    private static readonly DateTime Now = new(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task AddMisskey_stores_and_returns_true()
    {
        var account = Account();
        await using var context = TestDatabase.CreateContext();

        (await new SourceAccountRepository(context).AddMisskeyAsync(account, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.Id.ShouldBe(account.Id);
        stored.Kind.ShouldBe(SourceKind.Misskey);
        stored.AuthKind.ShouldBe(SourceAuthKind.MisskeyToken);
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(NetworkDefaults.HttpsPort);
        stored.UseSsl.ShouldBeTrue();
        stored.ExternalUserId.ShouldBe(UserId);
        stored.ExternalTeamId.ShouldBeNull();
        stored.ProtectedSecret.ShouldBe(StoredSecret);
    }

    [Test]
    public async Task AddMisskey_returns_false_for_the_same_host_and_user()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddMisskeyAsync(Account(), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddMisskeyAsync(Account(), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddMisskeyAsync(Account(OtherHost), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddMisskeyAsync(Account(userId: OtherUserId), CancellationToken.None)).ShouldBeTrue();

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
    [TestCase("user-id-newline")]
    [TestCase("null-user-id")]
    public async Task AddMisskey_refuses_each_invalid_shape(string defect)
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
                account.Host = "Misskey.Example";
                break;
            case "host-url":
                account.Host = "https://misskey.example";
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
                account.ExternalUserId = "short";
                break;
            case "user-id-newline":
                account.ExternalUserId = UserId + "\n";
                break;
            case "null-user-id":
                account.ExternalUserId = null;
                break;
        }

        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(
            () => new SourceAccountRepository(context).AddMisskeyAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_lost_race_returns_false_and_leaves_one_row()
    {
        var interceptor = new CompetingRowInterceptor(Account());
        var options = TestDatabase.CreateOptionsBuilder().AddInterceptors(interceptor).Options;
        await using var context = new DistillDbContext(options);

        var added = await new SourceAccountRepository(context).AddMisskeyAsync(Account(), CancellationToken.None);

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
            await new SourceAccountRepository(seed).AddMisskeyAsync(account, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var renewed = await new SourceAccountRepository(write)
            .SaveRenewedMisskeyTokenAsync(account.Id, Host, UserId, NewSecret, CancellationToken.None);

        renewed.ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.SingleAsync();
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
        stored.DisplayName.ShouldBe("Kept name");
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.Host.ShouldBe(Host);
        stored.ExternalUserId.ShouldBe(UserId);
    }

    [Test]
    public async Task Renew_with_another_host_or_user_changes_nothing()
    {
        var account = Account();
        var mastodon = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "M", Host = Host,
            Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = "owner", ProtectedSecret = StoredSecret, IsEnabled = true,
            CreatedUtc = Now, ExternalUserId = "4711", ProcessingMode = SourceProcessingMode.Distill,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(seed);
            await repository.AddMisskeyAsync(account, CancellationToken.None);
            await repository.AddMastodonAsync(mastodon, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        var writer = new SourceAccountRepository(write);
        (await writer.SaveRenewedMisskeyTokenAsync(account.Id, OtherHost, UserId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMisskeyTokenAsync(account.Id, Host, OtherUserId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMisskeyTokenAsync(Guid.NewGuid(), Host, UserId, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await writer.SaveRenewedMisskeyTokenAsync(mastodon.Id, Host, "4711", NewSecret, CancellationToken.None)).ShouldBeFalse();
        await Should.ThrowAsync<ArgumentException>(() =>
            writer.SaveRenewedMisskeyTokenAsync(account.Id, Host, UserId, string.Empty, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => writer.SaveRenewedMisskeyTokenAsync(
            account.Id, Host, UserId, new string('x', FieldLimits.MaxProtectedSecretLength + 1), CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.Select(stored => stored.ProtectedSecret).Distinct().ToListAsync()).ShouldBe([StoredSecret]);
    }

    [Test]
    public async Task Deleting_the_account_removes_references_notes_and_both_cursors()
    {
        var account = Account();
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "note:9zyxwvutsr", Platform = MessagePlatform.Misskey,
            SenderName = "anna", Subject = string.Empty, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
            ChatContext = ChatContext.Reply, ExcludedFromAi = true,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(seed).AddMisskeyAsync(account, CancellationToken.None);
            seed.MessageRefs.Add(reference);
            seed.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Server", Gist = "Gist", Importance = 3, Reason = "Reason",
                Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
            });
            seed.ChatCursors.Add(Cursor(account.Id, string.Empty, "9abcdefghi"));
            seed.ChatCursors.Add(Cursor(account.Id, ChatKey, "9abcdefghj"));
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

    private static ChatCursor Cursor(Guid accountId, string conversationId, string lastTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, CursorKind = ChatCursorKind.NotificationList, ConversationId = conversationId,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = lastTs,
    };

    private static SourceAccount Account(string host = Host, string? userId = UserId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Server",
        Host = host, Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = "owner", ProtectedSecret = StoredSecret,
        Folder = string.Empty, IsEnabled = true, CreatedUtc = Now, ExternalUserId = userId,
        ProcessingMode = SourceProcessingMode.Distill,
    };
}
