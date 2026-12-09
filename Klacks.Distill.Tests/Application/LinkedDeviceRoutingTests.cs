// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The connection test and the delete route a WhatsApp or Signal account to the linked-device session and never to the mail tester,
/// the Slack verifier or the Telegram session. The delete marks the account as being removed with its own network, ends a pending
/// link of the account first, stops the helper itself, and takes the removal mark back when it fails before the rows are gone.
/// </summary>
[TestFixture]
public class LinkedDeviceRoutingTests
{
    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task The_connection_test_goes_to_the_helpers_and_nowhere_else(SourceKind kind)
    {
        var (repository, account) = Seed(kind);
        var helpers = Substitute.For<ILinkedDeviceHelpers>();
        helpers.TestAsync(account.Id, Arg.Any<HelperNetwork>(), Arg.Any<CancellationToken>()).Returns(SourceConnectionTestResult.ConnectedWithoutCount());
        var tester = Substitute.For<ISourceConnectionTester>();
        var verifier = Substitute.For<ISlackTokenVerifier>();
        var handler = new TestSourceAccountConnectionCommandHandler(
            repository, Substitute.For<IMailboxCredentialResolver>(), tester, verifier, null!, Session(repository, helpers),
            Substitute.For<IMastodonTokenVerifier>(), Substitute.For<IHackerNewsUserLookup>(),
            Substitute.For<IDiscourseIdentityLookup>(), Substitute.For<IMisskeyTokenProbe>(),
            new SignInHaltLedger());

        (await handler.Handle(new TestSourceAccountConnectionCommand(account.Id), CancellationToken.None))!.Kind
            .ShouldBe(SourceConnectionTestKind.Connected);

        tester.ReceivedCalls().ShouldBeEmpty();
        verifier.ReceivedCalls().ShouldBeEmpty();
    }

    [TestCase(SourceKind.WhatsApp, HelperNetwork.WhatsApp)]
    [TestCase(SourceKind.Signal, HelperNetwork.Signal)]
    public async Task The_delete_goes_to_the_helpers_and_reports_their_unlink(SourceKind kind, HelperNetwork network)
    {
        var (repository, account) = Seed(kind);
        var helpers = Substitute.For<ILinkedDeviceHelpers>();
        var links = Substitute.For<ILinkedDeviceLinkRemoval>();
        helpers.UnlinkAsync(account.Id, Arg.Any<CancellationToken>()).Returns(RemoteLogoutResult.Done);
        var handler = new DeleteSourceAccountCommandHandler(
            repository, Substitute.For<IMicrosoftAccessTokenCache>(), Substitute.For<IMicrosoftGraphTokenCache>(),
            Substitute.For<IChatNameCache>(), null!, Session(repository, helpers, links));

        var outcome = await handler.Handle(new DeleteSourceAccountCommand(account.Id), CancellationToken.None);

        (outcome.Removed, outcome.RemoteLogout).ShouldBe((true, RemoteLogoutResult.Done));
        Received.InOrder(() =>
        {
            helpers.BeginRemoval(account.Id, network);
            links.EndLinksOfAccountAsync(account.Id);
            helpers.UnlinkAsync(account.Id, Arg.Any<CancellationToken>());
            helpers.StopAndForgetAsync(account.Id);
        });
        helpers.DidNotReceive().EndRemoval(Arg.Any<Guid>());
        (await repository.FindAsync(account.Id, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_delete_whose_unlink_throws_takes_the_removal_mark_back_and_keeps_the_account()
    {
        var (repository, account) = Seed(SourceKind.WhatsApp);
        var helpers = Substitute.For<ILinkedDeviceHelpers>();
        helpers.UnlinkAsync(account.Id, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("broken"));

        await Should.ThrowAsync<IOException>(Session(repository, helpers).UnlinkAndRemoveAsync(account.Id, CancellationToken.None));

        helpers.Received(1).EndRemoval(account.Id);
        await helpers.DidNotReceive().StopAndForgetAsync(Arg.Any<Guid>());
        (await repository.FindAsync(account.Id, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_delete_of_an_unknown_account_touches_no_helper()
    {
        var (repository, _) = Seed(SourceKind.WhatsApp);
        var helpers = Substitute.For<ILinkedDeviceHelpers>();

        var outcome = await Session(repository, helpers).UnlinkAndRemoveAsync(Guid.NewGuid(), CancellationToken.None);

        (outcome.Removed, outcome.RemoteLogout).ShouldBe((false, RemoteLogoutResult.NotNeeded));
        helpers.ReceivedCalls().ShouldBeEmpty();
    }

    private static LinkedDeviceAccountSession Session(
        InMemorySourceAccountRepository repository, ILinkedDeviceHelpers helpers, ILinkedDeviceLinkRemoval? links = null) =>
        new(repository, helpers, new LinkedDeviceLock(TimeProvider.System), links ?? Substitute.For<ILinkedDeviceLinkRemoval>());

    private static (InMemorySourceAccountRepository Repository, SourceAccount Account) Seed(SourceKind kind)
    {
        var repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = "L", ProtectedSecret = "p",
            IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, ExternalUserId = LinkedDeviceTestData.SelfKey,
        };
        repository.AddLinkedDeviceAsync(account, CancellationToken.None).GetAwaiter().GetResult();
        return (repository, account);
    }
}
