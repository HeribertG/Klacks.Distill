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
public class StartDiscourseRenewalCommandHandlerTests
{
    private const string Host = "forum.example";
    private const string ClientId = "0123456789abcdef0123456789abcdef";

    private InMemorySourceAccountRepository _repository = null!;
    private FakeDiscourseAuthorisation _authorisation = null!;
    private StartDiscourseRenewalCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _authorisation = new FakeDiscourseAuthorisation();
        _handler = new StartDiscourseRenewalCommandHandler(
            _repository, _authorisation, new CapturingLogger<StartDiscourseRenewalCommandHandler>(new LogCapture()));
    }

    [Test]
    public async Task Renewal_uses_the_stored_host_and_client_id()
    {
        var account = DiscourseAccount();
        await _repository.AddAsync(account, CancellationToken.None);

        var start = await _handler.Handle(new StartDiscourseRenewalCommand(account.Id), CancellationToken.None);

        start.ShouldBeSameAs(_authorisation.StartResult);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Host);
        call.ClientId.ShouldBe(ClientId);
        call.RenewAccountId.ShouldBe(account.Id);
    }

    [Test]
    public async Task An_unknown_account_is_refused_and_no_forum_is_contacted()
    {
        var start = await _handler.Handle(new StartDiscourseRenewalCommand(Guid.NewGuid()), CancellationToken.None);

        start.Result.ShouldBe(StartDiscourseAuthorisationResult.UnknownAccount);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [Test]
    public async Task An_account_of_another_kind_is_refused_and_no_forum_is_contacted()
    {
        var account = DiscourseAccount();
        account.Kind = SourceKind.Mastodon;
        account.AuthKind = SourceAuthKind.MastodonToken;
        await _repository.AddAsync(account, CancellationToken.None);

        var start = await _handler.Handle(new StartDiscourseRenewalCommand(account.Id), CancellationToken.None);

        start.Result.ShouldBe(StartDiscourseAuthorisationResult.NotDiscourseAccount);
        _authorisation.Starts.ShouldBeEmpty();
    }

    private static SourceAccount DiscourseAccount() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, DisplayName = "Forum",
        Host = Host, Port = 443, UseSsl = true, UserName = "owner", ProtectedSecret = "protected", Folder = string.Empty, IsEnabled = true,
        ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = "7", ExternalTeamId = ClientId,
    };
}
