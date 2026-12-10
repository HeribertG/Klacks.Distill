// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The "do not ask again" choice for the open links is stored for a Microsoft mailbox only and changes nothing else.
/// </summary>
[TestFixture]
public class SetOpenLinksDeclinedCommandHandlerTests
{
    [Test]
    public async Task A_microsoft_mailbox_stores_the_choice_and_keeps_its_open_link_state()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = Account(SourceAuthKind.MicrosoftOAuth);
        await repository.AddAsync(account, CancellationToken.None);
        var handler = new SetOpenLinksDeclinedCommandHandler(repository);

        (await handler.Handle(new SetOpenLinksDeclinedCommand(account.Id, true), CancellationToken.None))
            .ShouldBe(SetOpenLinksDeclinedResult.Changed);

        var stored = await repository.FindAsync(account.Id, CancellationToken.None);
        stored!.MailOpenLinksDeclined.ShouldBeTrue();
        stored.MailOpenLinkState.ShouldBe(MailOpenLinkState.NeedsRenewal);
    }

    [Test]
    public async Task Another_kind_of_account_is_refused()
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = Account(SourceAuthKind.Password);
        await repository.AddAsync(account, CancellationToken.None);
        var handler = new SetOpenLinksDeclinedCommandHandler(repository);

        (await handler.Handle(new SetOpenLinksDeclinedCommand(account.Id, true), CancellationToken.None))
            .ShouldBe(SetOpenLinksDeclinedResult.NotMicrosoftMailbox);
        (await repository.FindAsync(account.Id, CancellationToken.None))!.MailOpenLinksDeclined.ShouldBeFalse();
    }

    [Test]
    public async Task An_unknown_account_is_reported()
    {
        var handler = new SetOpenLinksDeclinedCommandHandler(new InMemorySourceAccountRepository(conditionalWrites: true));

        (await handler.Handle(new SetOpenLinksDeclinedCommand(Guid.NewGuid(), true), CancellationToken.None))
            .ShouldBe(SetOpenLinksDeclinedResult.UnknownAccount);
    }

    private static SourceAccount Account(SourceAuthKind authKind) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Main Email", Host = "outlook.office365.com",
        Port = 993, UseSsl = true, UserName = "me@hotmail.com", ProtectedSecret = "secret", Folder = "INBOX", IsEnabled = true,
        CreatedUtc = DateTime.UnixEpoch, MailOpenLinkState = MailOpenLinkState.NeedsRenewal,
    };
}
