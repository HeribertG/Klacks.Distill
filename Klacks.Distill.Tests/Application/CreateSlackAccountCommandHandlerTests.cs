// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CreateSlackAccountCommandHandlerTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const int LockWaitMilliseconds = 1000;
    private const int LockProbeMilliseconds = 100;

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    private InMemorySourceAccountRepository _repository = null!;
    private FakeSlackTokenVerifier _verifier = null!;
    private DataProtectionSecretProtector _protector = null!;
    private MailboxCreationLock _creationLock = null!;
    private CreateSlackAccountCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _verifier = new FakeSlackTokenVerifier();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _creationLock = new MailboxCreationLock();
        _handler = CreateHandler(_repository, _verifier);
    }

    [Test]
    public async Task A_valid_token_becomes_a_slack_account_with_the_workspace_as_default_name()
    {
        var outcome = await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = $"  {Token}  " }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.Created);
        outcome.Created.ShouldBe(new SlackAccountCreated(outcome.Created!.AccountId, "Example Team", "example.slack.com", "anna"));
        _verifier.VerifiedTokens.ShouldBe([Token]);
        _verifier.AccountIds.ShouldBe([Guid.Empty]);
        var stored = _repository.Read(outcome.Created.AccountId);
        stored.Kind.ShouldBe(SourceKind.Slack);
        stored.AuthKind.ShouldBe(SourceAuthKind.SlackUserToken);
        stored.DisplayName.ShouldBe("Example Team");
        stored.Host.ShouldBe("example.slack.com");
        stored.Port.ShouldBe(0);
        stored.UseSsl.ShouldBeTrue();
        stored.UserName.ShouldBe("anna");
        stored.Folder.ShouldBeEmpty();
        stored.IsEnabled.ShouldBeTrue();
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        stored.NotifyPreviewEnabled.ShouldBeTrue();
        stored.ExternalTeamId.ShouldBe("T0TEAM01");
        stored.ExternalUserId.ShouldBe("U0SELF01");
        stored.SlackWorkspaceUrl.ShouldBe("https://example.slack.com/");
        stored.CreatedUtc.ShouldBe(Now);
        stored.ProtectedSecret.ShouldNotContain(Token);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(Token);
    }

    [Test]
    public async Task A_given_name_is_kept_trimmed_and_the_preview_switch_is_stored()
    {
        var outcome = await _handler.Handle(
            new CreateSlackAccountCommand(new SlackAccountInput { DisplayName = "  Arbeit  ", UserToken = Token, NotifyPreviewEnabled = false }),
            CancellationToken.None);

        var stored = _repository.Read(outcome.Created!.AccountId);
        stored.DisplayName.ShouldBe("Arbeit");
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(SlackTokenCheck.Refused(), CreateSlackAccountResult.TokenRefused);
        yield return new TestCaseData(SlackTokenCheck.Missing(["search:read"]), CreateSlackAccountResult.MissingScopes);
        yield return new TestCaseData(SlackTokenCheck.Limited(90), CreateSlackAccountResult.RateLimited);
        yield return new TestCaseData(SlackTokenCheck.Unavailable(), CreateSlackAccountResult.SlackUnavailable);
    }

    [TestCaseSource(nameof(Refusals))]
    public async Task A_token_slack_does_not_accept_stores_nothing(SlackTokenCheck check, CreateSlackAccountResult expected)
    {
        _verifier.Result = check;

        var outcome = await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(expected);
        outcome.Created.ShouldBeNull();
        outcome.MissingScopes.ShouldBe(check.MissingScopes);
        outcome.RetryAfterSeconds.ShouldBe(check.RetryAfterSeconds);
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_account_for_the_same_workspace_and_user_is_refused()
    {
        await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        var second = await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        second.Result.ShouldBe(CreateSlackAccountResult.AlreadyExists);
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    private static IEnumerable<TestCaseData> IdentitiesWithoutBothIds()
    {
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = string.Empty }).SetName("{m}(no team id)");
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { UserId = string.Empty }).SetName("{m}(no user id)");
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = "  " }).SetName("{m}(blank team id)");
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { UserId = "  " }).SetName("{m}(blank user id)");
    }

    [TestCaseSource(nameof(IdentitiesWithoutBothIds))]
    public async Task An_identity_without_both_ids_stores_nothing(SlackIdentity identity)
    {
        _verifier.Result = SlackTokenCheck.Valid(identity);

        var outcome = await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.SlackUnavailable);
        outcome.Created.ShouldBeNull();
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _repository.Calls.ShouldNotContain(call => call.StartsWith("AddSlack", StringComparison.Ordinal));
    }

    [TestCase("http://example.slack.com/")]
    [TestCase("https://evil.example/")]
    [TestCase("https://evilslack.com/")]
    [TestCase("https://slack.com.evil.example/")]
    [TestCase("https://user@example.slack.com/")]
    [TestCase("https://example.slack.com:8443/")]
    public async Task A_workspace_address_that_breaks_the_rule_is_not_stored(string workspaceUrl)
    {
        _verifier.Result = SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity with { WorkspaceUrl = workspaceUrl });

        var outcome = await _handler.Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.Created);
        _repository.Read(outcome.Created!.AccountId).SlackWorkspaceUrl.ShouldBeNull();
    }

    [Test]
    public async Task The_token_is_checked_outside_the_creation_lock()
    {
        var verifier = Substitute.For<ISlackTokenVerifier>();
        verifier.VerifyAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            using var timeout = new CancellationTokenSource(LockWaitMilliseconds);
            using (await _creationLock.AcquireAsync(timeout.Token))
            {
                return SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity);
            }
        });

        var outcome = await CreateHandler(_repository, verifier)
            .Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.Created);
    }

    [Test]
    public async Task The_insert_runs_under_the_creation_lock()
    {
        var lockHeldDuringInsert = false;
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddSlackAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            using var probe = new CancellationTokenSource(LockProbeMilliseconds);
            try
            {
                using (await _creationLock.AcquireAsync(probe.Token))
                {
                    lockHeldDuringInsert = false;
                }
            }
            catch (OperationCanceledException)
            {
                lockHeldDuringInsert = true;
            }

            return true;
        });

        var outcome = await CreateHandler(repository, _verifier)
            .Handle(new CreateSlackAccountCommand(new SlackAccountInput { UserToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.Created);
        lockHeldDuringInsert.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task A_missing_or_blank_name_falls_back_to_the_workspace_name(string? name)
    {
        var outcome = await _handler.Handle(
            new CreateSlackAccountCommand(new SlackAccountInput { DisplayName = name, UserToken = Token }), CancellationToken.None);

        _repository.Read(outcome.Created!.AccountId).DisplayName.ShouldBe("Example Team");
    }

    [Test]
    public async Task A_given_name_that_is_empty_after_cleaning_is_refused_before_slack_is_asked()
    {
        var outcome = await _handler.Handle(
            new CreateSlackAccountCommand(new SlackAccountInput { DisplayName = char.ConvertFromUtf32(0x202E), UserToken = Token }),
            CancellationToken.None);

        outcome.Result.ShouldBe(CreateSlackAccountResult.InvalidName);
        outcome.Created.ShouldBeNull();
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    private CreateSlackAccountCommandHandler CreateHandler(ISourceAccountRepository repository, ISlackTokenVerifier verifier) => new(
        repository, verifier, _protector, new FixedClock(Now), _creationLock, NullLogger<CreateSlackAccountCommandHandler>.Instance);
}
