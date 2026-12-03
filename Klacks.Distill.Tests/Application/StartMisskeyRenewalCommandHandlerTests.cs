// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class StartMisskeyRenewalCommandHandlerTests
{
    private const string Host = "misskey.example";

    private InMemorySourceAccountRepository _repository = null!;
    private FakeMisskeyAuthorisation _authorisation = null!;
    private StartMisskeyRenewalCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _authorisation = new FakeMisskeyAuthorisation();
        _handler = new StartMisskeyRenewalCommandHandler(
            _repository, _authorisation, new CapturingLogger<StartMisskeyRenewalCommandHandler>(new LogCapture()));
    }

    [Test]
    public async Task Renewal_uses_the_stored_host_and_the_stored_choices()
    {
        var account = MisskeyAccount();
        await _repository.AddAsync(account, CancellationToken.None);

        var start = await _handler.Handle(new StartMisskeyRenewalCommand(account.Id), CancellationToken.None);

        start.ShouldBeSameAs(_authorisation.StartResult);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Host);
        call.RenewAccountId.ShouldBe(account.Id);
        call.Options.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    [Test]
    public async Task An_unknown_account_is_refused_and_no_server_is_contacted()
    {
        var start = await _handler.Handle(new StartMisskeyRenewalCommand(Guid.NewGuid()), CancellationToken.None);

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.UnknownAccount);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_of_another_kind_is_refused_and_no_server_is_contacted()
    {
        var account = MisskeyAccount();
        account.Kind = SourceKind.Mastodon;
        account.AuthKind = SourceAuthKind.MastodonToken;
        await _repository.AddAsync(account, CancellationToken.None);

        var start = await _handler.Handle(new StartMisskeyRenewalCommand(account.Id), CancellationToken.None);

        start.Result.ShouldBe(StartMisskeyAuthorisationResult.NotMisskeyAccount);
        _authorisation.Starts.ShouldBeEmpty();
    }

    private static SourceAccount MisskeyAccount() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Misskey",
        Host = Host, Port = 443, UseSsl = true, UserName = "owner", ProtectedSecret = "protected", Folder = string.Empty, IsEnabled = true,
        ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = "9z0aaaaaaa",
    };
}
