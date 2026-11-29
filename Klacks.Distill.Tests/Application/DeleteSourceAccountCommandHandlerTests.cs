// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Telegram;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class DeleteSourceAccountCommandHandlerTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task The_answer_of_the_repository_tells_whether_an_account_was_removed_and_its_cached_token_is_dropped(bool removed)
    {
        var id = Guid.NewGuid();
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.RemoveAsync(id, Arg.Any<CancellationToken>()).Returns(removed);
        var tokenCache = Substitute.For<IMicrosoftAccessTokenCache>();
        var graphTokens = Substitute.For<IMicrosoftGraphTokenCache>();
        var names = Substitute.For<IChatNameCache>();
        var world = new FakeTelegram();
        var handler = Handler(repository, tokenCache, graphTokens, names, world);

        var result = await handler.Handle(new DeleteSourceAccountCommand(id), CancellationToken.None);

        result.Removed.ShouldBe(removed);
        result.RemoteLogout.ShouldBe(RemoteLogoutResult.NotNeeded);
        await repository.Received(1).RemoveAsync(id, Arg.Any<CancellationToken>());
        tokenCache.Received(1).Forget(id);
        graphTokens.Received(1).Forget(id);
        names.Received(1).Forget(id);
        world.Requests.ShouldBeEmpty();
    }

    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.Password)]
    public async Task A_mail_or_slack_account_is_removed_as_before_without_any_telegram_call(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind, ProtectedSecret = "protected-value" };
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        repository.RemoveAsync(account.Id, Arg.Any<CancellationToken>()).Returns(true);
        var world = new FakeTelegram();
        var handler = Handler(
            repository, Substitute.For<IMicrosoftAccessTokenCache>(), Substitute.For<IMicrosoftGraphTokenCache>(),
            Substitute.For<IChatNameCache>(), world);

        var result = await handler.Handle(new DeleteSourceAccountCommand(account.Id), CancellationToken.None);

        result.Removed.ShouldBeTrue();
        result.RemoteLogout.ShouldBe(RemoteLogoutResult.NotNeeded);
        world.Requests.ShouldBeEmpty();
        world.Calls.ShouldBeEmpty();
    }

    private static DeleteSourceAccountCommandHandler Handler(
        ISourceAccountRepository repository, IMicrosoftAccessTokenCache tokenCache, IMicrosoftGraphTokenCache graphTokens,
        IChatNameCache names, FakeTelegram world) =>
        new(
            repository, tokenCache, graphTokens, names,
            TelegramAccountSessions.Create(
                world, repository, Substitute.For<IMailboxCredentialResolver>(), Substitute.For<ISecretProtector>()),
            LinkedDeviceAccountSessions.Unused(repository));
}
