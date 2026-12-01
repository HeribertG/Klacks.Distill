// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class RenewMastodonTokenCommandHandlerTests
{
    private const string OldSecret = "old-protected";
    private const string NewToken = "mastodon-new-token-marker-1a2b3c4d5e6f";
    private const string StoredHost = "social.example";
    private const string OtherAccountId = "2002";
    private const int RetryAfterSeconds = 90;

    private InMemorySourceAccountRepository _repository = null!;
    private FakeMastodonTokenVerifier _verifier = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;
    private RenewMastodonTokenCommandHandler _handler = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public async Task SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _verifier = new FakeMastodonTokenVerifier();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
        _handler = new RenewMastodonTokenCommandHandler(
            _repository, _verifier, _protector, new CapturingLogger<RenewMastodonTokenCommandHandler>(_logs));
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, ProtectedSecret = OldSecret,
            NeedsSignIn = true, LastError = "SignInRequired", Host = StoredHost, ExternalUserId = FakeMastodonTokenVerifier.DefaultIdentity.AccountId,
        };
        await _repository.AddAsync(_account, CancellationToken.None);
    }

    [Test]
    public async Task A_token_of_the_same_account_is_stored_and_flags_are_cleared()
    {
        var outcome = await _handler.Handle(new RenewMastodonTokenCommand(_account.Id, $" {NewToken} "), CancellationToken.None);

        outcome.Result.ShouldBe(RenewMastodonTokenResult.Renewed);
        _verifier.AccountIds.ShouldBe([_account.Id]);
        _verifier.VerifiedTokens.ShouldBe([NewToken]);
        var stored = _repository.Read(_account.Id);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(NewToken);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
    }

    [Test]
    public async Task Another_account_id_is_wrong_account_and_nothing_is_written()
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = OtherAccountId });

        var outcome = await _handler.Handle(new RenewMastodonTokenCommand(_account.Id, NewToken), CancellationToken.None);

        outcome.Result.ShouldBe(RenewMastodonTokenResult.WrongAccount);
        outcome.ScopeProblem.ShouldBeNull();
        outcome.RetryAfterSeconds.ShouldBeNull();
        var stored = _repository.Read(_account.Id);
        stored.ProtectedSecret.ShouldBe(OldSecret);
        stored.NeedsSignIn.ShouldBeTrue();
        _repository.Calls.ShouldNotContain(call => call.StartsWith("RenewMastodon", StringComparison.Ordinal));
        var logText = string.Join("\n", _logs.AllText);
        logText.ShouldNotContain(OtherAccountId);
        logText.ShouldNotContain(NewToken);
    }

    [Test]
    public async Task An_unknown_id_is_unknown()
    {
        (await _handler.Handle(new RenewMastodonTokenCommand(Guid.NewGuid(), NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewMastodonTokenResult.UnknownAccount);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession)]
    public async Task Another_kind_of_account_is_not_a_mastodon_account_and_the_instance_is_not_asked(SourceKind kind, SourceAuthKind authKind)
    {
        var other = new SourceAccount { Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind };
        await _repository.AddAsync(other, CancellationToken.None);

        (await _handler.Handle(new RenewMastodonTokenCommand(other.Id, NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewMastodonTokenResult.NotMastodonAccount);
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [Test]
    public async Task The_stored_host_is_used_not_a_value_from_the_input()
    {
        await _handler.Handle(new RenewMastodonTokenCommand(_account.Id, NewToken), CancellationToken.None);

        _verifier.Hosts.ShouldBe([StoredHost]);
    }

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(MastodonTokenCheck.Refused(), RenewMastodonTokenResult.TokenRefused);
        yield return new TestCaseData(MastodonTokenCheck.Missing(["read:notifications"]), RenewMastodonTokenResult.ScopeProblem);
        yield return new TestCaseData(MastodonTokenCheck.Writable(["follow"]), RenewMastodonTokenResult.ScopeProblem);
        yield return new TestCaseData(MastodonTokenCheck.Limited(RetryAfterSeconds), RenewMastodonTokenResult.RateLimited);
        yield return new TestCaseData(MastodonTokenCheck.Unavailable(), RenewMastodonTokenResult.ServerUnavailable);
    }

    [TestCaseSource(nameof(Refusals))]
    public async Task Each_refusal_kind_maps_to_its_result(MastodonTokenCheck check, RenewMastodonTokenResult expected)
    {
        _verifier.Result = check;

        var outcome = await _handler.Handle(new RenewMastodonTokenCommand(_account.Id, NewToken), CancellationToken.None);

        outcome.Result.ShouldBe(expected);
        outcome.RetryAfterSeconds.ShouldBe(check.RetryAfterSeconds);
        outcome.ScopeProblem?.MissingScopes.ShouldBe(check.MissingScopes);
        outcome.ScopeProblem?.WritableScopes.ShouldBe(check.WritableScopes);
        _repository.Read(_account.Id).ProtectedSecret.ShouldBe(OldSecret);
    }

    [Test]
    public async Task The_renewed_account_keeps_its_cursor_and_notes()
    {
        await _handler.Handle(new RenewMastodonTokenCommand(_account.Id, NewToken), CancellationToken.None);

        _repository.Calls.ShouldBe(["RenewMastodon:True"]);
        _repository.Read(_account.Id).Host.ShouldBe(StoredHost);
    }

    [Test]
    public async Task A_renewal_the_repository_does_not_find_any_more_is_unknown()
    {
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        repository.SaveRenewedMastodonTokenAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        var handler = new RenewMastodonTokenCommandHandler(
            repository, _verifier, _protector, new CapturingLogger<RenewMastodonTokenCommandHandler>(_logs));

        (await handler.Handle(new RenewMastodonTokenCommand(_account.Id, NewToken), CancellationToken.None)).Result
            .ShouldBe(RenewMastodonTokenResult.UnknownAccount);
    }
}
