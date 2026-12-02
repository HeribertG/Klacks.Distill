// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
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
public class CreateHackerNewsAccountCommandHandlerTests
{
    private const string UserName = "owner-name-marker";
    private const int LockWaitMilliseconds = 1000;
    private const int LockProbeMilliseconds = 100;
    private const int UndefinedMode = 7;

    private static readonly DateTime Now = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

    private InMemorySourceAccountRepository _repository = null!;
    private FakeHackerNewsUserLookup _lookup = null!;
    private MailboxCreationLock _creationLock = null!;
    private LogCapture _logs = null!;
    private CreateHackerNewsAccountCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new InMemorySourceAccountRepository(conditionalWrites: true);
        _lookup = new FakeHackerNewsUserLookup();
        _creationLock = new MailboxCreationLock();
        _logs = new LogCapture();
        _handler = CreateHandler(_repository, _lookup);
    }

    [Test]
    public async Task A_found_user_creates_the_account_with_no_secret_no_host_and_distill_mode()
    {
        var outcome = await Create(new HackerNewsAccountInput { UserName = $"  {UserName}  ", DisplayName = "My HN" });

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.Created);
        outcome.Created.ShouldBe(new HackerNewsAccountCreated(outcome.Created!.AccountId, UserName));
        _lookup.CheckedNames.ShouldBe([UserName]);
        var stored = _repository.Read(outcome.Created.AccountId);
        stored.Kind.ShouldBe(SourceKind.HackerNews);
        stored.AuthKind.ShouldBe(SourceAuthKind.PublicProfile);
        stored.DisplayName.ShouldBe("My HN");
        stored.Host.ShouldBeEmpty();
        stored.Port.ShouldBe(0);
        stored.UseSsl.ShouldBeFalse();
        stored.ProtectedSecret.ShouldBeEmpty();
        stored.UserName.ShouldBe(UserName);
        stored.ExternalUserId.ShouldBe(UserName);
        stored.Folder.ShouldBeEmpty();
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        stored.NotifyPreviewEnabled.ShouldBeTrue();
        stored.IncludeBotMessages.ShouldBeTrue();
        stored.NeedsSignIn.ShouldBeFalse();
        stored.IsEnabled.ShouldBeTrue();
        stored.CreatedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task The_display_name_defaults_to_the_user_name()
    {
        var outcome = await Create(new HackerNewsAccountInput { UserName = UserName });

        _repository.Read(outcome.Created!.AccountId).DisplayName.ShouldBe(UserName);
    }

    [TestCase("")]
    [TestCase("p g")]
    [TestCase("pg/../x")]
    [TestCase("pg.json")]
    [TestCase("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task A_bad_user_name_is_refused_before_the_lookup(string userName)
    {
        var outcome = await Create(new HackerNewsAccountInput { UserName = userName });

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.InvalidUserName);
        outcome.Created.ShouldBeNull();
        _lookup.CheckedNames.ShouldBeEmpty();
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_before_the_lookup()
    {
        var outcome = await Create(new HackerNewsAccountInput { UserName = UserName, DisplayName = "\u200B\u202E" });

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.InvalidName);
        _lookup.CheckedNames.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unknown_user_is_user_not_found_and_stores_nothing()
    {
        _lookup.Result = HackerNewsUserCheckKind.NotFound;

        var outcome = await Create(new HackerNewsAccountInput { UserName = UserName });

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.UserNotFound);
        _repository.Calls.ShouldNotContain(call => call.StartsWith("AddHackerNews", StringComparison.Ordinal));
    }

    [Test]
    public async Task An_unavailable_api_is_server_unavailable()
    {
        _lookup.Result = HackerNewsUserCheckKind.Unavailable;

        var outcome = await Create(new HackerNewsAccountInput { UserName = UserName });

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.ServerUnavailable);
        _repository.Calls.ShouldNotContain(call => call.StartsWith("AddHackerNews", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_same_user_twice_is_already_exists()
    {
        (await Create(new HackerNewsAccountInput { UserName = UserName })).Result.ShouldBe(CreateHackerNewsAccountResult.Created);

        (await Create(new HackerNewsAccountInput { UserName = UserName })).Result.ShouldBe(CreateHackerNewsAccountResult.AlreadyExists);
    }

    [Test]
    public async Task Pg_and_pg_are_both_created()
    {
        (await Create(new HackerNewsAccountInput { UserName = "pg" })).Result.ShouldBe(CreateHackerNewsAccountResult.Created);
        (await Create(new HackerNewsAccountInput { UserName = "Pg" })).Result.ShouldBe(CreateHackerNewsAccountResult.Created);
    }

    [Test]
    public async Task An_undefined_mode_is_stored_as_notify_only()
    {
        var outcome = await Create(new HackerNewsAccountInput { UserName = UserName, ProcessingMode = (SourceProcessingMode)UndefinedMode });

        _repository.Read(outcome.Created!.AccountId).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    [Test]
    public async Task A_notify_only_account_keeps_its_preview_switch()
    {
        var outcome = await Create(new HackerNewsAccountInput
        {
            UserName = UserName, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = false,
        });

        var stored = _repository.Read(outcome.Created!.AccountId);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task The_lock_is_held_for_the_insert_only()
    {
        var lookup = Substitute.For<IHackerNewsUserLookup>();
        lookup.CheckAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            using var timeout = new CancellationTokenSource(LockWaitMilliseconds);
            using (await _creationLock.AcquireAsync(timeout.Token))
            {
                return HackerNewsUserCheckKind.Found;
            }
        });
        var lockHeldDuringInsert = false;
        var repository = Substitute.For<ISourceAccountRepository>();
        repository.AddHackerNewsAsync(Arg.Any<SourceAccount>(), Arg.Any<CancellationToken>()).Returns(async _ =>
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

        var outcome = await CreateHandler(repository, lookup)
            .Handle(new CreateHackerNewsAccountCommand(new HackerNewsAccountInput { UserName = UserName }), CancellationToken.None);

        outcome.Result.ShouldBe(CreateHackerNewsAccountResult.Created);
        lockHeldDuringInsert.ShouldBeTrue();
    }

    [Test]
    public async Task Log_lines_carry_no_user_name()
    {
        await Create(new HackerNewsAccountInput { UserName = UserName });
        await Create(new HackerNewsAccountInput { UserName = UserName });
        _lookup.Result = HackerNewsUserCheckKind.NotFound;
        await Create(new HackerNewsAccountInput { UserName = UserName + "2" });
        await Create(new HackerNewsAccountInput { UserName = UserName + " x" });

        _logs.Entries.ShouldNotBeEmpty();
        string.Join("\n", _logs.AllText).ShouldNotContain(UserName);
    }

    private Task<CreateHackerNewsAccountOutcome> Create(HackerNewsAccountInput input) =>
        _handler.Handle(new CreateHackerNewsAccountCommand(input), CancellationToken.None);

    private CreateHackerNewsAccountCommandHandler CreateHandler(ISourceAccountRepository repository, IHackerNewsUserLookup lookup) => new(
        repository, lookup, new FixedClock(Now), _creationLock, new CapturingLogger<CreateHackerNewsAccountCommandHandler>(_logs));
}
