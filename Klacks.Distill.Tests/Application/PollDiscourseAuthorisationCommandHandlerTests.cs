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
public class PollDiscourseAuthorisationCommandHandlerTests
{
    private const string Host = "forum.example";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string ProtectedKey = "protected-key-blob-marker";
    private const string OtherProtectedKey = "other-protected-key-blob-marker";
    private const string UserName = "owner-name-marker";
    private const string UserId = "7";
    private const string OtherUserId = "8";
    private const string NameMarker = "given-name-marker-5a6b";
    private const int LockWaitMilliseconds = 1000;
    private const int LockProbeMilliseconds = 100;
    private const int RetryAfterSeconds = 90;

    private static readonly DateTime Now = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

    private InMemorySourceAccountRepository _repository = null!;
    private FakeDiscourseAuthorisation _authorisation = null!;
    private MailboxCreationLock _creationLock = null!;
    private LogCapture _logs = null!;
    private PollDiscourseAuthorisationCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _authorisation = new FakeDiscourseAuthorisation();
        _creationLock = new MailboxCreationLock();
        _logs = new LogCapture();
        _handler = CreateHandler(_repository);
    }

    [Test]
    public async Task An_authorised_key_creates_the_account_with_protected_secret_client_id_and_distill_mode()
    {
        _authorisation.PollOutcome = Authorised(new DiscourseAuthorisationOptions(null, SourceProcessingMode.Distill, true, "network-forum"));

        var status = await Poll();

        status!.State.ShouldBe(DiscourseWireWords.StateCreated);
        status.Forum.ShouldBe(Host);
        status.UserName.ShouldBe(UserName);
        status.RetryAfterSeconds.ShouldBeNull();
        _authorisation.Completed.ShouldBe([FakeDiscourseAuthorisation.AttemptId]);
        var stored = _repository.Read(status.AccountId!.Value);
        stored.Kind.ShouldBe(SourceKind.Discourse);
        stored.AuthKind.ShouldBe(SourceAuthKind.DiscourseUserApiKey);
        stored.Host.ShouldBe(Host);
        stored.Port.ShouldBe(443);
        stored.UseSsl.ShouldBeTrue();
        stored.UserName.ShouldBe(UserName);
        stored.ExternalUserId.ShouldBe(UserId);
        stored.ExternalTeamId.ShouldBe(ClientId);
        stored.ProtectedSecret.ShouldBe(ProtectedKey);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        stored.NotifyPreviewEnabled.ShouldBeTrue();
        stored.IncludeBotMessages.ShouldBeTrue();
        stored.IconKey.ShouldBe("network-forum");
        stored.IsEnabled.ShouldBeTrue();
        stored.Folder.ShouldBeEmpty();
        stored.CreatedUtc.ShouldBe(Now);
    }

    [TestCase("  Arbeit  ", "Forum Title", "Arbeit")]
    [TestCase(null, "Forum Title", "Forum Title")]
    [TestCase("", "Forum Title", "Forum Title")]
    [TestCase("   ", "", Host)]
    [TestCase(null, "", Host)]
    public async Task The_display_name_falls_back_to_the_forum_title_then_the_host(string? given, string title, string expected)
    {
        _authorisation.PollOutcome = Authorised(new DiscourseAuthorisationOptions(given, SourceProcessingMode.Distill, true, null), title);

        var status = await Poll();

        _repository.Read(status!.AccountId!.Value).DisplayName.ShouldBe(expected);
    }

    [Test]
    public async Task An_undefined_mode_becomes_notify_only_and_the_switches_are_stored()
    {
        _authorisation.PollOutcome = Authorised(new DiscourseAuthorisationOptions(null, (SourceProcessingMode)7, false, null));

        var status = await Poll();

        var stored = _repository.Read(status!.AccountId!.Value);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_same_forum_user_twice_is_already_exists()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        await Poll();

        var second = await Poll();

        second!.State.ShouldBe(DiscourseWireWords.StateAlreadyExists);
        second.AccountId.ShouldBeNull();
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_by_the_same_user_replaces_the_key_and_keeps_the_account()
    {
        var existing = await SeedAccountAsync();
        _authorisation.PollOutcome = Authorised(DefaultOptions(), renewAccountId: existing.Id, protectedKey: OtherProtectedKey);

        var status = await Poll();

        status!.State.ShouldBe(DiscourseWireWords.StateRenewed);
        status.AccountId.ShouldBe(existing.Id);
        var stored = _repository.Read(existing.Id);
        stored.ProtectedSecret.ShouldBe(OtherProtectedKey);
        stored.DisplayName.ShouldBe(existing.DisplayName);
        (await _repository.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_by_another_user_is_wrong_account_and_writes_nothing()
    {
        var existing = await SeedAccountAsync();
        _authorisation.PollOutcome = Authorised(
            DefaultOptions(), renewAccountId: existing.Id, protectedKey: OtherProtectedKey, identity: new DiscourseIdentity(OtherUserId, "x"));

        var status = await Poll();

        status!.State.ShouldBe(DiscourseWireWords.StateWrongAccount);
        _repository.Read(existing.Id).ProtectedSecret.ShouldBe(ProtectedKey);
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

        var status = await _handler.Handle(new PollDiscourseAuthorisationCommand(FakeDiscourseAuthorisation.AttemptId), cancelled.Token);

        status!.State.ShouldBe(DiscourseWireWords.StateCreated);
        _repository.Read(status.AccountId!.Value).ProtectedSecret.ShouldBe(ProtectedKey);
    }

    [Test]
    public async Task A_storage_failure_still_ends_the_attempt_and_surfaces()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddDiscourseAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>())
            .Returns<bool>(_ => throw new InvalidOperationException("storage"));

        var act = () => CreateHandler(repository).Handle(new PollDiscourseAuthorisationCommand(FakeDiscourseAuthorisation.AttemptId), CancellationToken.None);

        await act.ShouldThrowAsync<InvalidOperationException>();
        _authorisation.Completed.ShouldBe([FakeDiscourseAuthorisation.AttemptId]);
    }

    [Test]
    public async Task An_unknown_attempt_is_null()
    {
        _authorisation.PollOutcome = null;

        (await Poll()).ShouldBeNull();
    }

    [TestCase(DiscourseAuthorisationState.Pending, DiscourseWireWords.StatePending)]
    [TestCase(DiscourseAuthorisationState.Denied, DiscourseWireWords.StateDenied)]
    [TestCase(DiscourseAuthorisationState.Expired, DiscourseWireWords.StateExpired)]
    [TestCase(DiscourseAuthorisationState.ScopeNotAllowed, DiscourseWireWords.StateScopeNotAllowed)]
    [TestCase(DiscourseAuthorisationState.Failed, DiscourseWireWords.StateFailed)]
    public async Task An_outcome_without_a_key_is_handed_on_as_its_state_word_and_stores_nothing(DiscourseAuthorisationState state, string word)
    {
        _authorisation.PollOutcome = new DiscoursePollOutcome(state);

        var status = await Poll();

        status.ShouldBe(new DiscourseAuthorisationStatus(word));
        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _authorisation.Completed.ShouldBeEmpty();
    }

    [Test]
    public async Task A_rate_limit_carries_the_seconds()
    {
        _authorisation.PollOutcome = new DiscoursePollOutcome(DiscourseAuthorisationState.RateLimited, RetryAfterSeconds);

        var status = await Poll();

        status!.State.ShouldBe(DiscourseWireWords.StateRateLimited);
        status.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public async Task The_lock_is_held_for_the_insert_only()
    {
        _authorisation.PollOutcome = Authorised(DefaultOptions());
        var lockHeldDuringInsert = false;
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddDiscourseAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>()).Returns(async _ =>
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
            new PollDiscourseAuthorisationCommand(FakeDiscourseAuthorisation.AttemptId), CancellationToken.None);

        status!.State.ShouldBe(DiscourseWireWords.StateCreated);
        lockHeldDuringInsert.ShouldBeTrue();
        using var timeout = new CancellationTokenSource(LockWaitMilliseconds);
        using (await _creationLock.AcquireAsync(timeout.Token))
        {
        }
    }

    [Test]
    public async Task Log_lines_carry_no_key_host_or_user_name()
    {
        _authorisation.PollOutcome = Authorised(new DiscourseAuthorisationOptions(NameMarker, SourceProcessingMode.Distill, true, null));
        await Poll();
        await Poll();
        _authorisation.PollOutcome = new DiscoursePollOutcome(DiscourseAuthorisationState.Denied);
        await Poll();

        _logs.Entries.ShouldNotBeEmpty();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(ProtectedKey);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(UserName);
        logged.ShouldNotContain(NameMarker);
        logged.ShouldNotContain(ClientId);
    }

    private static DiscourseAuthorisationOptions DefaultOptions() => new(null, SourceProcessingMode.Distill, true, null);

    private static DiscoursePollOutcome Authorised(
        DiscourseAuthorisationOptions options,
        string title = "",
        Guid? renewAccountId = null,
        string protectedKey = ProtectedKey,
        DiscourseIdentity? identity = null) => new(
            DiscourseAuthorisationState.Pending,
            Authorised: new DiscourseAuthorisedAttempt(
                FakeDiscourseAuthorisation.AttemptId, Host, ClientId, title, protectedKey, identity ?? new DiscourseIdentity(UserId, UserName),
                options, renewAccountId));

    private async Task<SourceAccount> SeedAccountAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, DisplayName = "Mine",
            Host = Host, Port = 443, UseSsl = true, UserName = UserName, ProtectedSecret = ProtectedKey, Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = UserId, ExternalTeamId = ClientId, NeedsSignIn = true,
        };
        await _repository.AddAsync(account, CancellationToken.None);
        return account;
    }

    private Task<DiscourseAuthorisationStatus?> Poll() =>
        _handler.Handle(new PollDiscourseAuthorisationCommand(FakeDiscourseAuthorisation.AttemptId), CancellationToken.None);

    private PollDiscourseAuthorisationCommandHandler CreateHandler(ISourceAccountRepository repository) => new(
        repository, _authorisation, new FixedClock(Now), _creationLock, new CapturingLogger<PollDiscourseAuthorisationCommandHandler>(_logs));
}
