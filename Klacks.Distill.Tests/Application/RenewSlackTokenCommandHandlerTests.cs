// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class RenewSlackTokenCommandHandlerTests
{
    private const string OldSecret = "old-protected";
    private const string NewToken = "xoxp-3333-4444-new-token-marker-1a2b";
    private const string OtherTeamId = "T0OTHER1";
    private const string OtherUserId = "U0OTHER1";

    private InMemorySourceAccountRepository _repository = null!;
    private FakeSlackTokenVerifier _verifier = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;
    private RenewSlackTokenCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public async Task SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _verifier = new FakeSlackTokenVerifier();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
        _handler = new RenewSlackTokenCommandHandler(
            _repository, _verifier, _protector, new CapturingLogger<RenewSlackTokenCommandHandler>(_logs));
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, ProtectedSecret = OldSecret,
            NeedsSignIn = true, LastError = "SignInRequired", ExternalTeamId = FakeSlackTokenVerifier.DefaultIdentity.TeamId,
            ExternalUserId = FakeSlackTokenVerifier.DefaultIdentity.UserId,
        };
        await _repository.AddAsync(_account, CancellationToken.None);
    }

    [Test]
    public async Task A_token_of_the_same_workspace_and_user_is_stored_and_clears_the_flag()
    {
        var outcome = await _handler.Handle(new RenewSlackTokenCommand(_account.Id, $" {NewToken} "), CancellationToken.None);

        outcome.Result.ShouldBe(RenewSlackTokenResult.Renewed);
        _verifier.AccountIds.ShouldBe([_account.Id]);
        _verifier.VerifiedTokens.ShouldBe([NewToken]);
        var stored = _repository.Read(_account.Id);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(NewToken);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
    }

    private static IEnumerable<TestCaseData> OtherIdentities()
    {
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = OtherTeamId }).SetName("{m}(another workspace)");
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { UserId = OtherUserId }).SetName("{m}(another user)");
    }

    [TestCaseSource(nameof(OtherIdentities))]
    public async Task A_token_of_another_workspace_or_user_changes_nothing_and_names_no_id(SlackIdentity identity)
    {
        _verifier.Result = SlackTokenCheck.Valid(identity);

        var outcome = await _handler.Handle(new RenewSlackTokenCommand(_account.Id, NewToken), CancellationToken.None);

        outcome.Result.ShouldBe(RenewSlackTokenResult.WrongAccount);
        outcome.MissingScopes.ShouldBeEmpty();
        outcome.RetryAfterSeconds.ShouldBeNull();
        var stored = _repository.Read(_account.Id);
        stored.ProtectedSecret.ShouldBe(OldSecret);
        stored.NeedsSignIn.ShouldBeTrue();
        _repository.Calls.ShouldNotContain(call => call.StartsWith("SaveRenewedSlackToken", StringComparison.Ordinal));
        var logText = string.Join("\n", _logs.AllText);
        logText.ShouldNotContain(OtherTeamId);
        logText.ShouldNotContain(OtherUserId);
        logText.ShouldNotContain(NewToken);
    }

    [Test]
    public async Task An_unknown_account_or_a_mail_account_is_refused_before_slack_is_asked()
    {
        var mail = new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password };
        await _repository.AddAsync(mail, CancellationToken.None);

        (await _handler.Handle(new RenewSlackTokenCommand(Guid.NewGuid(), NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewSlackTokenResult.UnknownAccount);
        (await _handler.Handle(new RenewSlackTokenCommand(mail.Id, NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewSlackTokenResult.NotSlackAccount);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task A_refused_token_changes_nothing()
    {
        _verifier.Result = SlackTokenCheck.Refused();

        (await _handler.Handle(new RenewSlackTokenCommand(_account.Id, NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewSlackTokenResult.TokenRefused);
        _repository.Read(_account.Id).ProtectedSecret.ShouldBe(OldSecret);
    }
}
