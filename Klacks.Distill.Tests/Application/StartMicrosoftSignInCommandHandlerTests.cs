// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class StartMicrosoftSignInCommandHandlerTests
{
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const string DeviceCode = "device-code-marker-9a1b";
    private const string UserCode = "USERCODE7";
    private const string VerificationUri = "https://microsoft.com/devicelogin";
    private const string DisplayName = "Outlook";
    private const string MailboxAddress = "someone@outlook.com";
    private const int ExpiresInSeconds = 900;
    private const int IntervalSeconds = 5;
    private const int LongLifetimeSeconds = 3600;
    private const int MaxLifetimeSeconds = 900;
    private const int MinIntervalSeconds = 1;
    private const int Capacity = 3;
    private const int TestTimeoutSeconds = 10;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private ISourceAccountRepository _repository = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private InMemoryPendingSignInStore _store = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>())
            .Returns(MicrosoftDeviceCodeStart.Started(new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds)));
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([]);
        _store = new InMemoryPendingSignInStore();
        _logs = new LogCapture();
    }

    [TestCase("")]
    [TestCase("not a client id")]
    public async Task Without_configuration_nothing_is_started_and_microsoft_is_not_asked(string clientId)
    {
        var outcome = await CreateHandler(clientId).Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.NotConfigured);
        outcome.Started.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
        await _repository.DidNotReceiveWithAnyArgs().FindAsync(default, default);
    }

    [Test]
    public async Task A_new_sign_in_is_held_with_its_device_code_and_only_the_user_facing_parts_are_returned()
    {
        var outcome = await CreateHandler().Handle(
            new StartMicrosoftSignInCommand(new MicrosoftSignInInput { DisplayName = $" {DisplayName} ", MailboxAddress = $" {MailboxAddress} " }, null),
            CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        var started = outcome.Started!;
        started.UserCode.ShouldBe(UserCode);
        started.VerificationUri.ShouldBe(VerificationUri);
        started.ExpiresUtc.ShouldBe(Now.AddSeconds(ExpiresInSeconds));
        started.IntervalSeconds.ShouldBe(IntervalSeconds);
        JsonSerializer.Serialize(outcome).ShouldNotContain(DeviceCode);
        outcome.ToString().ShouldNotContain(DeviceCode);
        var held = _store.Find(started.SignInId)!;
        held.DeviceCode.ShouldBe(DeviceCode);
        held.DisplayName.ShouldBe(DisplayName);
        held.MailboxAddress.ShouldBe(MailboxAddress);
        held.AccountId.ShouldBeNull();
        held.NextPollUtc.ShouldBe(Now.AddSeconds(IntervalSeconds));
        LogShowsNoSecret();
    }

    [Test]
    public async Task Microsoft_refusing_gives_microsoft_unavailable_and_nothing_is_held()
    {
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>()).Returns(MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable));

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.MicrosoftUnavailable);
        outcome.Started.ShouldBeNull();
        for (var index = 0; index < Capacity; index++)
        {
            _store.TryAdd(NewHeldSignIn(), Now).ShouldBeTrue();
        }
    }

    [Test]
    public async Task Microsoft_rejecting_the_application_gives_client_rejected_and_nothing_is_held()
    {
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>()).Returns(MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.ClientRejected));

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.ClientRejected);
        outcome.Started.ShouldBeNull();
        for (var index = 0; index < Capacity; index++)
        {
            _store.TryAdd(NewHeldSignIn(), Now).ShouldBeTrue();
        }
    }

    [Test]
    public async Task A_full_store_gives_too_many_pending()
    {
        for (var index = 0; index < Capacity; index++)
        {
            _store.TryAdd(NewHeldSignIn(), Now);
        }

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.TooManyPending);
        outcome.Started.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_start_waiting_for_microsoft_holds_a_place_so_concurrent_starts_never_exceed_the_bound()
    {
        var answer = new TaskCompletionSource<MicrosoftDeviceCodeStart>(TaskCreationOptions.RunContinuationsAsynchronously);
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>()).Returns(answer.Task);

        var waiting = Enumerable.Range(0, Capacity).Select(_ => CreateHandler().Handle(NewAccountCommand(), CancellationToken.None)).ToList();
        var refused = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(TestTimeoutSeconds));
        answer.SetResult(MicrosoftDeviceCodeStart.Started(new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds)));
        var started = await Task.WhenAll(waiting);

        refused.Result.ShouldBe(StartMicrosoftSignInResult.TooManyPending);
        started.ShouldAllBe(outcome => outcome.Result == StartMicrosoftSignInResult.Started);
        await _tokenClient.Received(Capacity).StartDeviceCodeAsync(Arg.Any<CancellationToken>());
        _store.TryAdd(NewHeldSignIn(), Now).ShouldBeFalse();
    }

    [Test]
    public async Task A_start_that_microsoft_does_not_answer_or_that_is_cancelled_frees_its_place()
    {
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>()).Returns(
            _ => Task.FromResult(MicrosoftDeviceCodeStart.Of(MicrosoftDeviceCodeStartKind.Unavailable)),
            _ => Task.FromException<MicrosoftDeviceCodeStart>(new OperationCanceledException()));

        (await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None)).Result.ShouldBe(StartMicrosoftSignInResult.MicrosoftUnavailable);
        await Should.ThrowAsync<OperationCanceledException>(() => CreateHandler().Handle(NewAccountCommand(), CancellationToken.None));

        for (var index = 0; index < Capacity; index++)
        {
            _store.TryAdd(NewHeldSignIn(), Now).ShouldBeTrue();
        }
    }

    [Test]
    public async Task Renewing_an_unknown_account_is_unknown_account()
    {
        var outcome = await CreateHandler().Handle(new StartMicrosoftSignInCommand(null, Guid.NewGuid()), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.UnknownAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    [Test]
    public async Task Renewing_a_password_account_is_refused_and_microsoft_is_not_asked()
    {
        var account = StoredAccount(SourceAuthKind.Password);

        var outcome = await CreateHandler().Handle(new StartMicrosoftSignInCommand(null, account.Id), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.NotMicrosoftAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    [Test]
    public async Task Renewing_a_microsoft_account_takes_name_and_address_from_the_account()
    {
        var account = StoredAccount(SourceAuthKind.MicrosoftOAuth);

        var outcome = await CreateHandler().Handle(new StartMicrosoftSignInCommand(null, account.Id), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        var held = _store.Find(outcome.Started!.SignInId)!;
        held.AccountId.ShouldBe(account.Id);
        held.DisplayName.ShouldBe(account.DisplayName);
        held.MailboxAddress.ShouldBe(account.UserName);
    }

    [Test]
    public async Task The_interval_is_at_least_one_second_and_the_lifetime_at_most_fifteen_minutes()
    {
        _tokenClient.StartDeviceCodeAsync(Arg.Any<CancellationToken>())
            .Returns(MicrosoftDeviceCodeStart.Started(new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, LongLifetimeSeconds, 0)));

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Started!.IntervalSeconds.ShouldBe(MinIntervalSeconds);
        outcome.Started.ExpiresUtc.ShouldBe(Now.AddSeconds(MaxLifetimeSeconds));
    }

    [TestCase(SourceAuthKind.Password, "OUTLOOK.office365.com", " SomeOne@Outlook.com ")]
    [TestCase(SourceAuthKind.MicrosoftOAuth, MicrosoftMailboxDefaults.ImapHost, MailboxAddress)]
    public async Task A_new_sign_in_for_a_mailbox_that_already_has_an_account_is_refused_and_microsoft_is_not_asked(
        SourceAuthKind existingKind, string existingHost, string existingUserName)
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([
            new SourceAccount { Id = Guid.NewGuid(), AuthKind = existingKind, Host = existingHost, UserName = existingUserName },
        ]);

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.AccountAlreadyExists);
        outcome.Started.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    [Test]
    public async Task The_same_user_name_on_another_mail_server_does_not_block_a_new_sign_in()
    {
        _repository.ListAsync(Arg.Any<CancellationToken>()).Returns([
            new SourceAccount { Id = Guid.NewGuid(), AuthKind = SourceAuthKind.Password, Host = "imap.example.org", UserName = MailboxAddress },
        ]);

        var outcome = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
    }

    [Test]
    public async Task A_pending_sign_in_for_the_same_address_does_not_block_a_new_start()
    {
        var first = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);
        var second = await CreateHandler().Handle(NewAccountCommand(), CancellationToken.None);

        first.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        second.Result.ShouldBe(StartMicrosoftSignInResult.Started);
    }

    [TestCase("Work\r\nMail", "Work Mail")]
    [TestCase("  Outlook  ", "Outlook")]
    [TestCase("{RLO}Outlook{LRI}", "Outlook")]
    public async Task The_name_of_a_new_sign_in_is_cleaned_with_the_account_name_rule(string typed, string expected)
    {
        var name = typed.Replace("{RLO}", char.ConvertFromUtf32(0x202E), StringComparison.Ordinal)
            .Replace("{LRI}", char.ConvertFromUtf32(0x2066), StringComparison.Ordinal);

        var outcome = await CreateHandler().Handle(
            new StartMicrosoftSignInCommand(new MicrosoftSignInInput { DisplayName = name, MailboxAddress = MailboxAddress }, null),
            CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        _store.Find(outcome.Started!.SignInId)!.DisplayName.ShouldBe(expected);
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_before_microsoft_is_asked_or_a_place_is_taken()
    {
        var outcome = await CreateHandler().Handle(
            new StartMicrosoftSignInCommand(
                new MicrosoftSignInInput { DisplayName = char.ConvertFromUtf32(0x202E) + "\r\n", MailboxAddress = MailboxAddress }, null),
            CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.InvalidName);
        outcome.Started.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
        await _repository.DidNotReceiveWithAnyArgs().ListAsync(default);
        _store.TryReserve(Now).ShouldBeTrue();
    }

    [Test]
    public async Task An_open_link_sign_in_asks_only_for_the_graph_scope_and_is_held_with_its_purpose()
    {
        var account = StoredAccount(SourceAuthKind.MicrosoftOAuth);
        _tokenClient.StartOpenLinkDeviceCodeAsync(Arg.Any<CancellationToken>())
            .Returns(MicrosoftDeviceCodeStart.Started(new MicrosoftDeviceCode(DeviceCode, UserCode, VerificationUri, ExpiresInSeconds, IntervalSeconds)));

        var outcome = await CreateHandler().Handle(
            new StartMicrosoftSignInCommand(null, account.Id, MicrosoftSignInPurpose.OpenLinks), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        await _tokenClient.Received(1).StartOpenLinkDeviceCodeAsync(Arg.Any<CancellationToken>());
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
        var held = _store.Find(outcome.Started!.SignInId);
        held.ShouldNotBeNull();
        held.Purpose.ShouldBe(MicrosoftSignInPurpose.OpenLinks);
        held.AccountId.ShouldBe(account.Id);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_mailbox_renewal_is_held_with_the_mailbox_purpose_and_never_asks_for_the_graph_scope()
    {
        var account = StoredAccount(SourceAuthKind.MicrosoftOAuth);

        var outcome = await CreateHandler().Handle(new StartMicrosoftSignInCommand(null, account.Id), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.Started);
        _store.Find(outcome.Started!.SignInId).ShouldNotBeNull().Purpose.ShouldBe(MicrosoftSignInPurpose.Mailbox);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartOpenLinkDeviceCodeAsync(default);
    }

    [Test]
    public async Task An_open_link_sign_in_for_a_mailbox_that_needs_a_new_sign_in_is_refused_before_microsoft()
    {
        var account = StoredAccount(SourceAuthKind.MicrosoftOAuth);
        account.NeedsSignIn = true;

        var outcome = await CreateHandler().Handle(
            new StartMicrosoftSignInCommand(null, account.Id, MicrosoftSignInPurpose.OpenLinks), CancellationToken.None);

        outcome.Result.ShouldBe(StartMicrosoftSignInResult.MailboxNeedsSignIn);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartOpenLinkDeviceCodeAsync(default);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartDeviceCodeAsync(default);
    }

    [Test]
    public async Task An_open_link_sign_in_for_a_password_mailbox_is_refused()
    {
        var account = StoredAccount(SourceAuthKind.Password);

        (await CreateHandler().Handle(new StartMicrosoftSignInCommand(null, account.Id, MicrosoftSignInPurpose.OpenLinks), CancellationToken.None))
            .Result.ShouldBe(StartMicrosoftSignInResult.NotMicrosoftAccount);
        await _tokenClient.DidNotReceiveWithAnyArgs().StartOpenLinkDeviceCodeAsync(default);
    }

    [Test]
    public async Task An_open_link_sign_in_without_an_account_is_a_programming_error()
    {
        await Should.ThrowAsync<ArgumentException>(() => CreateHandler().Handle(
            new StartMicrosoftSignInCommand(
                new MicrosoftSignInInput { DisplayName = DisplayName, MailboxAddress = MailboxAddress }, null, MicrosoftSignInPurpose.OpenLinks),
            CancellationToken.None));
        await _tokenClient.DidNotReceiveWithAnyArgs().StartOpenLinkDeviceCodeAsync(default);
    }

    private StartMicrosoftSignInCommandHandler CreateHandler(string clientId = ClientId) => new(
        _repository,
        _tokenClient,
        _store,
        Options.Create(new MicrosoftSignInOptions { ClientId = clientId }),
        new FixedClock(Now),
        new CapturingLogger<StartMicrosoftSignInCommandHandler>(_logs));

    private SourceAccount StoredAccount(SourceAuthKind authKind)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), AuthKind = authKind, DisplayName = "Stored", UserName = "stored@outlook.com", Folder = "INBOX",
        };
        _repository.FindAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        return account;
    }

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(DeviceCode);
        logged.ShouldNotContain(UserCode);
    }

    private static StartMicrosoftSignInCommand NewAccountCommand() =>
        new(new MicrosoftSignInInput { DisplayName = DisplayName, MailboxAddress = MailboxAddress }, null);

    private static PendingMicrosoftSignIn NewHeldSignIn() => new()
    {
        Id = Guid.NewGuid(), DeviceCode = "other", DisplayName = "Other", MailboxAddress = "other@outlook.com",
        ExpiresUtc = Now.AddSeconds(ExpiresInSeconds), IntervalSeconds = IntervalSeconds, NextPollUtc = Now.AddSeconds(IntervalSeconds),
    };
}
