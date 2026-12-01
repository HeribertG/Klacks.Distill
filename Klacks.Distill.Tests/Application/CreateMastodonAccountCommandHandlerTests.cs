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
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class CreateMastodonAccountCommandHandlerTests
{
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string Host = "social.example";
    private const string NameMarker = "owner-name-marker-5a6b";
    private const int LockWaitMilliseconds = 1000;
    private const int LockProbeMilliseconds = 100;
    private const int RetryAfterSeconds = 90;
    private const int UndefinedMode = 7;

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private InMemorySourceAccountRepository _repository = null!;
    private FakeMastodonTokenVerifier _verifier = null!;
    private DataProtectionSecretProtector _protector = null!;
    private MailboxCreationLock _creationLock = null!;
    private LogCapture _logs = null!;
    private CreateMastodonAccountCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _verifier = new FakeMastodonTokenVerifier();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _creationLock = new MailboxCreationLock();
        _logs = new LogCapture();
        _handler = CreateHandler(_repository, _verifier);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_answer_carries_whether_the_scopes_were_proven(bool proven)
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity, proven);

        var outcome = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        outcome.Created!.ScopesProven.ShouldBe(proven);
    }

    [Test]
    public async Task A_valid_token_creates_the_account_with_the_normalised_host()
    {
        var outcome = await Create(new MastodonAccountInput { Instance = "  https://Social.Example/  ", AccessToken = $"  {Token}  " });

        outcome.Result.ShouldBe(CreateMastodonAccountResult.Created);
        outcome.Created.ShouldBe(new MastodonAccountCreated(outcome.Created!.AccountId, Host, "owner@social.example", false));
        _verifier.VerifiedTokens.ShouldBe([Token]);
        _verifier.Hosts.ShouldBe([Host]);
        _verifier.AccountIds.ShouldBe([Guid.Empty]);
        var stored = _repository.Read(outcome.Created.AccountId);
        stored.Kind.ShouldBe(SourceKind.Mastodon);
        stored.AuthKind.ShouldBe(SourceAuthKind.MastodonToken);
        stored.DisplayName.ShouldBe("owner@social.example");
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(443);
        stored.UseSsl.ShouldBeTrue();
        stored.UserName.ShouldBe("owner@social.example");
        stored.ExternalUserId.ShouldBe("1001");
        stored.ExternalTeamId.ShouldBeNull();
        stored.SlackWorkspaceUrl.ShouldBeNull();
        stored.Folder.ShouldBeEmpty();
        stored.IsEnabled.ShouldBeTrue();
        stored.NotifyPreviewEnabled.ShouldBeTrue();
        stored.IncludeBotMessages.ShouldBeTrue();
        stored.CreatedUtc.ShouldBe(Now);
        stored.ProtectedSecret.ShouldNotContain(Token);
    }

    [Test]
    public async Task The_secret_is_protected_before_it_reaches_the_repository()
    {
        var outcome = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        var stored = _repository.Read(outcome.Created!.AccountId);
        stored.ProtectedSecret.ShouldNotBe(Token);
        _protector.Unprotect(stored.ProtectedSecret).ShouldBe(Token);
    }

    [TestCase("  Arbeit  ", "owner", "Arbeit")]
    [TestCase(null, "owner", "owner@social.example")]
    [TestCase("", "owner", "owner@social.example")]
    [TestCase("   ", "owner", "owner@social.example")]
    [TestCase(null, "owner@other.example", "owner@other.example")]
    [TestCase(null, "", Host)]
    public async Task The_display_name_defaults_to_the_acct_and_then_the_host(string? requested, string acct, string expected)
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { Acct = acct, DisplayName = NameMarker });

        var outcome = await Create(new MastodonAccountInput { DisplayName = requested, Instance = Host, AccessToken = Token });

        _repository.Read(outcome.Created!.AccountId).DisplayName.ShouldBe(expected);
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_before_the_instance_is_asked()
    {
        var outcome = await Create(new MastodonAccountInput { DisplayName = char.ConvertFromUtf32(0x202E), Instance = Host, AccessToken = Token });

        outcome.Result.ShouldBe(CreateMastodonAccountResult.InvalidName);
        outcome.Created.ShouldBeNull();
        _verifier.VerifiedTokens.ShouldBeEmpty();
    }

    [TestCase("http://x.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("x.example:8443")]
    [TestCase("x.example/path")]
    [TestCase("")]
    [TestCase("   ")]
    public async Task An_instance_the_host_rule_refuses_is_not_asked(string instance)
    {
        var verifier = Substitute.For<IMastodonTokenVerifier>();

        var outcome = await CreateHandler(_repository, verifier)
            .Handle(new CreateMastodonAccountCommand(new MastodonAccountInput { Instance = instance, AccessToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateMastodonAccountResult.InvalidInstance);
        verifier.ReceivedCalls().ShouldBeEmpty();
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(MastodonTokenCheck.Refused(), CreateMastodonAccountResult.TokenRefused);
        yield return new TestCaseData(MastodonTokenCheck.Missing(["profile"]), CreateMastodonAccountResult.ScopeProblem);
        yield return new TestCaseData(MastodonTokenCheck.Writable(["write:statuses"]), CreateMastodonAccountResult.ScopeProblem);
        yield return new TestCaseData(MastodonTokenCheck.Limited(RetryAfterSeconds), CreateMastodonAccountResult.RateLimited);
        yield return new TestCaseData(MastodonTokenCheck.Unavailable(), CreateMastodonAccountResult.ServerUnavailable);
    }

    [TestCaseSource(nameof(Refusals))]
    public async Task Each_refusal_kind_maps_to_its_result_and_stores_nothing(MastodonTokenCheck check, CreateMastodonAccountResult expected)
    {
        _verifier.Result = check;

        var outcome = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        outcome.Result.ShouldBe(expected);
        outcome.Created.ShouldBeNull();
        outcome.RetryAfterSeconds.ShouldBe(check.RetryAfterSeconds);
        outcome.ScopeProblem?.MissingScopes.ShouldBe(check.MissingScopes);
        outcome.ScopeProblem?.WritableScopes.ShouldBe(check.WritableScopes);
        (expected == CreateMastodonAccountResult.ScopeProblem).ShouldBe(outcome.ScopeProblem is not null);
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task The_given_mode_is_stored_and_an_undefined_one_becomes_notify_only()
    {
        var distill = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token, ProcessingMode = SourceProcessingMode.Distill });
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = "1002" });
        var notifyOnly = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token, ProcessingMode = SourceProcessingMode.NotifyOnly });
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = "1003" });
        var undefined = await Create(
            new MastodonAccountInput { Instance = Host, AccessToken = Token, ProcessingMode = (SourceProcessingMode)UndefinedMode });

        _repository.Read(distill.Created!.AccountId).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        _repository.Read(notifyOnly.Created!.AccountId).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        _repository.Read(undefined.Created!.AccountId).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task The_default_mode_of_the_input_is_distill()
    {
        new MastodonAccountInput().ProcessingMode.ShouldBe(SourceProcessingMode.Distill);

        var outcome = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        _repository.Read(outcome.Created!.AccountId).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    [Test]
    public async Task The_switches_and_the_icon_are_stored()
    {
        var outcome = await Create(
            new MastodonAccountInput { Instance = Host, AccessToken = Token, NotifyPreviewEnabled = false, IncludeBotMessages = false, IconKey = "star" });

        var stored = _repository.Read(outcome.Created!.AccountId);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
        stored.IncludeBotMessages.ShouldBeFalse();
        stored.IconKey.ShouldBe("star");
    }

    [Test]
    public async Task A_second_account_for_the_same_instance_and_id_is_already_exists()
    {
        await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        var second = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        second.Result.ShouldBe(CreateMastodonAccountResult.AlreadyExists);
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [TestCase("")]
    [TestCase("abc")]
    [TestCase("0123")]
    public async Task An_identity_with_an_unusable_account_id_stores_nothing(string accountId)
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = accountId });

        var outcome = await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });

        outcome.Result.ShouldBe(CreateMastodonAccountResult.ServerUnavailable);
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _repository.Calls.ShouldNotContain(call => call.StartsWith("AddMastodon", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_creation_lock_is_held_for_the_insert_only_not_for_the_network_call()
    {
        var verifier = Substitute.For<IMastodonTokenVerifier>();
        verifier.VerifyAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            using var timeout = new CancellationTokenSource(LockWaitMilliseconds);
            using (await _creationLock.AcquireAsync(timeout.Token))
            {
                return MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity);
            }
        });
        var lockHeldDuringInsert = false;
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddMastodonAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>()).Returns(async _ =>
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

        var outcome = await CreateHandler(repository, verifier)
            .Handle(new CreateMastodonAccountCommand(new MastodonAccountInput { Instance = Host, AccessToken = Token }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateMastodonAccountResult.Created);
        lockHeldDuringInsert.ShouldBeTrue();
    }

    [Test]
    public async Task Log_lines_carry_no_token_host_or_name()
    {
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { DisplayName = NameMarker });
        await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token, DisplayName = NameMarker });
        await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token, DisplayName = NameMarker });
        _verifier.Result = MastodonTokenCheck.Refused();
        await Create(new MastodonAccountInput { Instance = Host, AccessToken = Token });
        await Create(new MastodonAccountInput { Instance = "http://x.example", AccessToken = Token });

        _logs.Entries.ShouldNotBeEmpty();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain("x.example");
        logged.ShouldNotContain(NameMarker);
        logged.ShouldNotContain("owner");
    }

    private Task<CreateMastodonAccountOutcome> Create(MastodonAccountInput input) =>
        _handler.Handle(new CreateMastodonAccountCommand(input), CancellationToken.None);

    private CreateMastodonAccountCommandHandler CreateHandler(ISourceAccountRepository repository, IMastodonTokenVerifier verifier) => new(
        repository, verifier, _protector, new FixedClock(Now), _creationLock, new CapturingLogger<CreateMastodonAccountCommandHandler>(_logs));
}
