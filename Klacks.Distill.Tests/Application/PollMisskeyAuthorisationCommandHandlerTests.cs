// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class PollMisskeyAuthorisationCommandHandlerTests
{
    private const string Host = "misskey.example";
    private const string ProtectedToken = "protected-token-blob-marker";
    private const string OtherProtectedToken = "other-protected-token-blob-marker";
    private const string UserName = "owner-name-marker";
    private const string UserId = "9z0aaaaaaa";
    private const string OtherUserId = "9y0bbbbbbb";
    private const string NameMarker = "given-name-marker-5a6b";
    private const string ServerName = "Misskey Example";
    private const int LockProbeMilliseconds = 100;
    private const int RetryAfterSeconds = 90;

    private static readonly DateTime Now = new(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc);

    private InMemorySourceAccountRepository _repository = null!;
    private FakeMisskeyAuthorisation _authorisation = null!;
    private MailboxCreationLock _creationLock = null!;
    private LogCapture _logs = null!;
    private PollMisskeyAuthorisationCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _authorisation = new FakeMisskeyAuthorisation();
        _creationLock = new MailboxCreationLock();
        _logs = new LogCapture();
        _handler = CreateHandler(_repository);
    }

    [Test]
    public async Task An_authorised_token_creates_the_account_with_protected_secret_and_distill_mode()
    {
        _authorisation.PollOutcome = Authorised(new MisskeyAuthorisationOptions(null, SourceProcessingMode.Distill, true, "network-community"));

        var status = await Poll();

        status!.State.ShouldBe(MisskeyWireWords.StateCreated);
        status.Server.ShouldBe(Host);
        status.UserName.ShouldBe(UserName);
        status.RetryAfterSeconds.ShouldBeNull();
        _authorisation.Completed.ShouldBe([FakeMisskeyAuthorisation.AttemptId]);
        var stored = _repository.Read(status.AccountId!.Value);
        stored.Kind.ShouldBe(SourceKind.Misskey);
        stored.AuthKind.ShouldBe(SourceAuthKind.MisskeyToken);
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(443);
        stored.UseSsl.ShouldBeTrue();
        stored.UserName.ShouldBe(UserName);
        stored.ExternalUserId.ShouldBe(UserId);
        stored.ExternalTeamId.ShouldBeNull();
        stored.ProtectedSecret.ShouldBe(ProtectedToken);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        stored.NotifyPreviewEnabled.ShouldBeTrue();
        stored.IncludeBotMessages.ShouldBeTrue();
        stored.IconKey.ShouldBe("network-community");
        stored.IsEnabled.ShouldBeTrue();
        stored.Folder.ShouldBeEmpty();
        stored.CreatedUtc.ShouldBe(Now);
    }

    [TestCase("  Arbeit  ", ServerName, "Arbeit")]
    [TestCase(null, ServerName, ServerName)]
    [TestCase("", ServerName, ServerName)]
    [TestCase("   ", "", Host)]
    [TestCase(null, "", Host)]
    public async Task The_display_name_falls_back_to_the_server_name_then_the_host(string? given, string serverName, string expected)
    {
        _authorisation.PollOutcome = Authorised(new MisskeyAuthorisationOptions(given, SourceProcessingMode.Distill, true, null), serverName);

        var status = await Poll();

        _repository.Read(status!.AccountId!.Value).DisplayName.ShouldBe(expected);
    }

    [Test]
    public async Task An_undefined_mode_becomes_notify_only_and_the_switches_are_stored()
    {
        _authorisation.PollOutcome = Authorised(new MisskeyAuthorisationOptions(null, (SourceProcessingMode)7, false, null));

        var status = await Poll();

        var stored = _repository.Read(status!.AccountId!.Value);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_same_user_twice_is_already_exists()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        await Poll();

        var second = await Poll();

        second!.State.ShouldBe(MisskeyWireWords.StateAlreadyExists);
        second.AccountId.ShouldBeNull();
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_by_the_same_user_replaces_the_token_and_keeps_notes()
    {
        var existing = await SeedAccountAsync();
        _authorisation.PollOutcome = Authorised(DefaultOptions(), renewAccountId: existing.Id, protectedToken: OtherProtectedToken);

        var status = await Poll();

        status!.State.ShouldBe(MisskeyWireWords.StateRenewed);
        status.AccountId.ShouldBe(existing.Id);
        var stored = _repository.Read(existing.Id);
        stored.ProtectedSecret.ShouldBe(OtherProtectedToken);
        stored.DisplayName.ShouldBe(existing.DisplayName);
        stored.NeedsSignIn.ShouldBeFalse();
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_by_another_user_is_wrong_account_and_writes_nothing()
    {
        var existing = await SeedAccountAsync();
        _authorisation.PollOutcome = Authorised(
            DefaultOptions(), renewAccountId: existing.Id, protectedToken: OtherProtectedToken, identity: new MisskeyIdentity(OtherUserId, "x"));

        var status = await Poll();

        status!.State.ShouldBe(MisskeyWireWords.StateWrongAccount);
        _repository.Read(existing.Id).ProtectedSecret.ShouldBe(ProtectedToken);
    }

    [Test]
    public async Task A_cancelled_attempt_stores_nothing()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        _authorisation.CompleteResult = false;

        var status = await Poll();

        status.ShouldBeNull();
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_poll_with_a_cancelled_token_that_consumed_the_attempt_still_creates_the_account()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var status = await _handler.Handle(new PollMisskeyAuthorisationCommand(FakeMisskeyAuthorisation.AttemptId), cancelled.Token);

        status!.State.ShouldBe(MisskeyWireWords.StateCreated);
        _repository.Read(status.AccountId!.Value).ProtectedSecret.ShouldBe(ProtectedToken);
    }

    [Test]
    public async Task A_storage_failure_still_ends_the_attempt_and_surfaces()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddMisskeyAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>())
            .Returns<bool>(_ => throw new InvalidOperationException("storage"));

        var act = () => CreateHandler(repository).Handle(new PollMisskeyAuthorisationCommand(FakeMisskeyAuthorisation.AttemptId), CancellationToken.None);

        await act.ShouldThrowAsync<InvalidOperationException>();
        _authorisation.Completed.ShouldBe([FakeMisskeyAuthorisation.AttemptId]);
    }

    [Test]
    public async Task An_unknown_attempt_is_null()
    {
        _authorisation.PollOutcome = null;

        (await Poll()).ShouldBeNull();
    }

    [TestCase(MisskeyAuthorisationState.Pending, MisskeyWireWords.StatePending)]
    [TestCase(MisskeyAuthorisationState.Expired, MisskeyWireWords.StateExpired)]
    [TestCase(MisskeyAuthorisationState.MissingPermission, MisskeyWireWords.StateMissingPermission)]
    [TestCase(MisskeyAuthorisationState.Failed, MisskeyWireWords.StateFailed)]
    public async Task An_outcome_without_a_token_is_handed_on_as_its_state_word_and_stores_nothing(MisskeyAuthorisationState state, string word)
    {
        _authorisation.PollOutcome = new MisskeyPollOutcome(state);

        var status = await Poll();

        status.ShouldBe(new MisskeyAuthorisationStatus(word));
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _authorisation.Completed.ShouldBeEmpty();
    }

    [Test]
    public async Task A_rate_limit_carries_the_seconds()
    {
        _authorisation.PollOutcome = new MisskeyPollOutcome(MisskeyAuthorisationState.RateLimited, RetryAfterSeconds);

        var status = await Poll();

        status!.State.ShouldBe(MisskeyWireWords.StateRateLimited);
        status.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public async Task The_lock_is_held_for_the_insert_only()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        var lockHeldDuringInsert = false;
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddMisskeyAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>()).Returns(async _ =>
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

        var status = await CreateHandler(repository).Handle(
            new PollMisskeyAuthorisationCommand(FakeMisskeyAuthorisation.AttemptId), CancellationToken.None);

        status!.State.ShouldBe(MisskeyWireWords.StateCreated);
        lockHeldDuringInsert.ShouldBeTrue();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        using (await _creationLock.AcquireAsync(timeout.Token))
        {
        }
    }

    [Test]
    public async Task Log_lines_carry_no_token_host_or_user_name()
    {
        _authorisation.PollOutcome = Authorised(new MisskeyAuthorisationOptions(NameMarker, SourceProcessingMode.Distill, true, null));
        await Poll();
        await Poll();
        _authorisation.PollOutcome = new MisskeyPollOutcome(MisskeyAuthorisationState.Failed);
        await Poll();

        _logs.Entries.ShouldNotBeEmpty();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(ProtectedToken);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(UserName);
        logged.ShouldNotContain(UserId);
        logged.ShouldNotContain(NameMarker);
    }

    private static MisskeyAuthorisationOptions DefaultOptions() => new(null, SourceProcessingMode.Distill, true, null);

    private static MisskeyPollOutcome Authorised(
        MisskeyAuthorisationOptions options,
        string serverName = "",
        Guid? renewAccountId = null,
        string protectedToken = ProtectedToken,
        MisskeyIdentity? identity = null) => new(
            MisskeyAuthorisationState.Pending,
            Authorised: new MisskeyAuthorisedAttempt(
                FakeMisskeyAuthorisation.AttemptId, Host, serverName, protectedToken, identity ?? new MisskeyIdentity(UserId, UserName),
                options, renewAccountId));

    private async Task<SourceAccount> SeedAccountAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Mine",
            Host = Host, Port = 443, UseSsl = true, UserName = UserName, ProtectedSecret = ProtectedToken, Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = UserId, NeedsSignIn = true,
        };
        await _repository.AddAsync(account, CancellationToken.None);
        return account;
    }

    private Task<MisskeyAuthorisationStatus?> Poll() =>
        _handler.Handle(new PollMisskeyAuthorisationCommand(FakeMisskeyAuthorisation.AttemptId), CancellationToken.None);

    private PollMisskeyAuthorisationCommandHandler CreateHandler(ISourceAccountRepository repository) => new(
        repository, _authorisation, new FixedClock(Now), _creationLock, new CapturingLogger<PollMisskeyAuthorisationCommandHandler>(_logs));
}
