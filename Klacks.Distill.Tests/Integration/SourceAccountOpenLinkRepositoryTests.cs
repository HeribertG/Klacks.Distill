// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The two writes of the open links are conditional on the stored secret they were made with, touch only Microsoft mailboxes, and
/// never set "needs sign-in" (decisions D10, D12).
/// </summary>
[TestFixture]
public class SourceAccountOpenLinkRepositoryTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task An_open_link_sign_in_replaces_the_secret_and_enables_open_links_only_for_the_secret_it_was_read_with()
    {
        var account = await SeedAsync(SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NotSetUp);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.SaveOpenLinkSignInAsync(account.Id, "other-secret", "new-secret", CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveOpenLinkSignInAsync(account.Id, "old-secret", "new-secret", CancellationToken.None)).ShouldBeTrue();

        var stored = await ReadAsync(account.Id);
        stored.ProtectedSecret.ShouldBe("new-secret");
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
        stored.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task A_proven_open_link_sign_in_clears_the_do_not_ask_again_choice()
    {
        var account = await SeedAsync(SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NotSetUp, declined: true);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.SaveOpenLinkSignInAsync(account.Id, "old-secret", "new-secret", CancellationToken.None)).ShouldBeTrue();

        (await ReadAsync(account.Id)).MailOpenLinksDeclined.ShouldBeFalse();
    }

    [Test]
    public async Task The_do_not_ask_again_choice_is_stored_alone_and_only_for_a_microsoft_mailbox()
    {
        var microsoft = await SeedAsync(SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.NeedsRenewal);
        var password = await SeedAsync(SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.SaveOpenLinksDeclinedAsync(microsoft.Id, true, CancellationToken.None)).ShouldBeTrue();
        (await repository.SaveOpenLinksDeclinedAsync(password.Id, true, CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveOpenLinksDeclinedAsync(Guid.NewGuid(), true, CancellationToken.None)).ShouldBeFalse();

        var stored = await ReadAsync(microsoft.Id);
        stored.MailOpenLinksDeclined.ShouldBeTrue();
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        stored.ProtectedSecret.ShouldBe("old-secret");
        (await ReadAsync(password.Id)).MailOpenLinksDeclined.ShouldBeFalse();

        (await repository.SaveOpenLinksDeclinedAsync(microsoft.Id, false, CancellationToken.None)).ShouldBeTrue();
        (await ReadAsync(microsoft.Id)).MailOpenLinksDeclined.ShouldBeFalse();
    }

    [Test]
    public async Task A_renewal_mark_leaves_the_mailbox_readable_and_needs_the_secret_it_was_made_with()
    {
        var account = await SeedAsync(SourceAuthKind.MicrosoftOAuth, MailOpenLinkState.Enabled);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.MarkOpenLinksNeedRenewalAsync(account.Id, "other-secret", CancellationToken.None)).ShouldBeFalse();
        (await repository.MarkOpenLinksNeedRenewalAsync(account.Id, "old-secret", CancellationToken.None)).ShouldBeTrue();

        var stored = await ReadAsync(account.Id);
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.ProtectedSecret.ShouldBe("old-secret");
    }

    [Test]
    public async Task A_password_mailbox_is_never_touched()
    {
        var account = await SeedAsync(SourceAuthKind.Password, MailOpenLinkState.NotSetUp);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.SaveOpenLinkSignInAsync(account.Id, "old-secret", "new-secret", CancellationToken.None)).ShouldBeFalse();
        (await ReadAsync(account.Id)).ProtectedSecret.ShouldBe("old-secret");
    }

    [Test]
    public async Task A_password_mailbox_is_never_marked_for_open_link_renewal()
    {
        var account = await SeedAsync(SourceAuthKind.Password, MailOpenLinkState.Enabled);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.MarkOpenLinksNeedRenewalAsync(account.Id, "old-secret", CancellationToken.None)).ShouldBeFalse();
        (await ReadAsync(account.Id)).MailOpenLinkState.ShouldBe(MailOpenLinkState.Enabled);
    }

    private static async Task<SourceAccount> SeedAsync(SourceAuthKind authKind, MailOpenLinkState state, bool declined = false)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Mail", Host = "outlook.office365.com",
            Port = 993, UseSsl = true, UserName = "me@hotmail.com", ProtectedSecret = "old-secret", Folder = "INBOX", IsEnabled = true,
            CreatedUtc = Now, MailOpenLinkState = state, MailOpenLinksDeclined = declined,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account;
    }

    private static async Task<SourceAccount> ReadAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == accountId);
    }
}
