// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Concurrency;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The sign-in state machine over the fake Telegram (design 4.2 and the error table of Task 5): what each step sends, what each
/// Telegram answer becomes, the bounds, the duplicate and wrong-account cases with the log-out of the new session, that a dropped
/// request never strands an authorized session, that every connection is disposed exactly once, and that the code and the password
/// are never kept.
/// </summary>
[TestFixture]
public class TelegramSignInHandlerTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string Phone = "+41 79 000 00 42";
    private const string Code = "12345";
    private const string Password = "two-step-password-marker-5b1e";
    private const int FailureGuardSeconds = 10;
    private const int LaterResends = 3;
    private const int InsideTheSpacingWindowSeconds = 1;
    private const int SecondsIntoTheSettleWait = 5;
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] SessionBytes = [9, 8, 7, 6];

    private FakeTelegram _world = null!;
    private InMemorySourceAccountRepository _accounts = null!;
    private InMemoryPendingTelegramSignInStore _store = null!;
    private DataProtectionSecretProtector _protector = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private MailboxCreationLock _creationLock = null!;
    private ITelegramSessionLock _lock = null!;
    private TelegramSignInFloodGate _signInGate = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new FakeTelegram { SessionAfterConnect = SessionBytes };
        _accounts = new InMemorySourceAccountRepository(conditionalWrites: true);
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _store = new InMemoryPendingTelegramSignInStore(
            _time, new TelegramCallPacer(_time, TimeSpan.FromMilliseconds(TelegramDefaults.MinCallSpacingMilliseconds)));
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _clock = new MovableClock(Now);
        _creationLock = new MailboxCreationLock();
        _lock = new TelegramSessionLock();
        _signInGate = new TelegramSignInFloodGate();
    }

    [TearDown]
    public async Task TearDown()
    {
        _ = _time.NextTimerCreated().ContinueWith(
            _ => _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.ShutdownStepWaitSeconds)), TaskScheduler.Default);
        await _store.DisposeAsync();
    }

    [Test]
    public async Task Start_requests_a_code_and_keeps_the_sign_in_waiting()
    {
        var outcome = await StartAsync();

        outcome.Result.ShouldBe(StartTelegramSignInResult.Started);
        outcome.Started!.CodeDelivery.ShouldBe(TelegramCodeDelivery.App);
        outcome.Started.ExpiresUtc.ShouldBe(Now.AddSeconds(TelegramDefaults.SignInLifetimeSeconds));
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.SendCode]);
        var request = _world.Requests.Single();
        request.Purpose.ShouldBe(TelegramConnectionPurpose.SignIn);
        request.Session.ShouldBeNull();
        request.ReadMode.ShouldBe(NotificationReadMode.None);
        request.PacingKey.ShouldBe(outcome.Started.SignInId);
        var pending = _store.Find(outcome.Started.SignInId)!;
        pending.PhoneNumber.ShouldBe("+41790000042");
        pending.PhoneCodeHash.ShouldBe("hash-1");
        _world.OpenConnections.ShouldBe(1);
    }

    [TestCase(FakeTelegramConnection.SendCode)]
    [TestCase(FakeTelegramConnection.ResendCode)]
    [TestCase(FakeTelegramConnection.SignIn)]
    [TestCase(FakeTelegramConnection.Password)]
    [TestCase(FakeTelegramConnection.GetSelf)]
    public async Task A_flood_wait_on_any_sign_in_call_refuses_every_new_start_without_telegram_until_it_passed(string floodedCall)
    {
        const int waitSeconds = 120;
        await MeetFloodWaitAsync(floodedCall, waitSeconds);
        var callsBefore = _world.Calls.Count;
        var requestsBefore = _world.Requests.Count;

        var refused = await StartAsync();

        refused.Result.ShouldBe(StartTelegramSignInResult.RateLimited);
        refused.RetryAfterSeconds.ShouldBe(waitSeconds);
        _world.Calls.Count.ShouldBe(callsBefore);
        _world.Requests.Count.ShouldBe(requestsBefore);
        _clock.UtcNow = _clock.UtcNow.AddSeconds(waitSeconds);
        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.Started);
    }

    [Test]
    public async Task A_closed_sign_in_flood_gate_refuses_a_renewal_too_and_keeps_the_checks_before_it()
    {
        const int waitSeconds = 90;
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        await MeetFloodWaitAsync(FakeTelegramConnection.SendCode, waitSeconds);
        var callsBefore = _world.Calls.Count;

        var renewal = await RenewAsync(accountId);

        renewal.Result.ShouldBe(StartTelegramSignInResult.RateLimited);
        renewal.RetryAfterSeconds.ShouldBe(waitSeconds);
        (await RenewAsync(Guid.NewGuid())).Result.ShouldBe(StartTelegramSignInResult.UnknownAccount);
        var unnamed = Input();
        unnamed.DisplayName = "​";
        (await StartHandler().Handle(new StartTelegramSignInCommand(unnamed, null, Phone), CancellationToken.None))
            .Result.ShouldBe(StartTelegramSignInResult.InvalidName);
        _world.Calls.Count.ShouldBe(callsBefore);
        _store.TryReserve(_clock.UtcNow, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(_clock.UtcNow, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_third_waiting_sign_in_is_refused_without_asking_telegram()
    {
        await StartAsync();
        await StartAsync();
        _world.Calls.Clear();

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.TooManyPending);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.Count.ShouldBe(TelegramDefaults.MaxPendingSignIns);
    }

    [Test]
    public async Task An_expired_sign_in_is_swept_when_a_new_one_starts_and_its_connection_disposed()
    {
        var first = (await StartAsync()).Started!.SignInId;
        await StartAsync();
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.SignInLifetimeSeconds);

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.Started);

        _store.Find(first).ShouldBeNull();
        _world.DisposeCalls[first].ShouldBe(1);
        _world.OpenConnections.ShouldBe(1);
    }

    [TestCase(TelegramErrorKind.ApiCredentialsInvalid, TelegramSignInRefusal.ApiCredentialsInvalid)]
    [TestCase(TelegramErrorKind.ApiIdPublished, TelegramSignInRefusal.ApiIdPublished)]
    [TestCase(TelegramErrorKind.PhoneNumberInvalid, TelegramSignInRefusal.PhoneNumberInvalid)]
    [TestCase(TelegramErrorKind.PhoneNumberBanned, TelegramSignInRefusal.PhoneNumberBanned)]
    [TestCase(TelegramErrorKind.NotRegistered, TelegramSignInRefusal.NotRegistered)]
    public async Task A_refusal_of_the_code_request_is_its_kind_and_frees_the_place(TelegramErrorKind error, TelegramSignInRefusal expected)
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(error));

        var outcome = await StartAsync();

        outcome.Result.ShouldBe(StartTelegramSignInResult.Refused);
        outcome.Refusal.ShouldBe(expected);
        _world.OpenConnections.ShouldBe(0);
        _world.LogOuts.ShouldBe(0);
        _world.DisposeCalls.Values.ShouldBe([1]);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_flood_wait_of_the_code_request_is_rate_limited_with_the_wait()
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.FloodWait, 120));

        var outcome = await StartAsync();

        outcome.Result.ShouldBe(StartTelegramSignInResult.RateLimited);
        outcome.RetryAfterSeconds.ShouldBe(120);
        _world.OpenConnections.ShouldBe(0);
    }

    [TestCase(TelegramErrorKind.Unreachable)]
    [TestCase(TelegramErrorKind.SignInFailed)]
    [TestCase(TelegramErrorKind.Other)]
    public async Task Another_failure_of_the_code_request_is_unavailable_and_the_new_session_is_logged_out(TelegramErrorKind error)
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(error));

        var outcome = await StartAsync();

        outcome.Result.ShouldBe(StartTelegramSignInResult.TelegramUnavailable);
        _world.LogOuts.ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_connection_that_cannot_reach_telegram_is_unavailable_and_disposed()
    {
        _world.FailNext(FakeTelegramConnection.Connect, new TelegramCallException(TelegramErrorKind.Unreachable));

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.TelegramUnavailable);
        _world.DisposeCalls.Values.ShouldBe([1]);
        _world.LogOuts.ShouldBe(0);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_connection_that_cannot_be_built_frees_its_reserved_place()
    {
        var connections = Substitute.For<ITelegramConnectionFactory>();
        connections.Create(Arg.Any<TelegramConnectionRequest>()).Returns(_ => throw new InvalidOperationException());

        for (var attempt = 0; attempt < TelegramDefaults.MaxPendingSignIns; attempt++)
        {
            await Should.ThrowAsync<InvalidOperationException>(
                () => StartHandler(connections).Handle(new StartTelegramSignInCommand(Input(), null, Phone), CancellationToken.None));
        }

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.Started);
    }

    [Test]
    public async Task A_request_dropped_while_connecting_ends_the_sign_in_without_a_log_out()
    {
        _world.CancelWhen = call => call == FakeTelegramConnection.Connect;

        await Should.ThrowAsync<OperationCanceledException>(StartAsync);

        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        _world.DisposeCalls.Values.ShouldBe([1]);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_session_the_library_saves_at_disposal_replaces_the_one_stored_at_completion()
    {
        _world.SessionAfterDispose = [4, 4, 4, 4];
        var signInId = (await StartAsync()).Started!.SignInId;

        var outcome = await SubmitCodeAsync(signInId, Code);

        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(outcome.Completed!.AccountId).ProtectedSecret), out var secret)
            .ShouldBeTrue();
        secret!.Session.ShouldBe(new byte[] { 4, 4, 4, 4 });
        secret.ApiHash.ShouldBe(ApiHash);
        _accounts.Calls.ShouldBe(["AddTelegram:True", "SaveRotatedSecret:True"]);
    }

    [Test]
    public async Task An_unchanged_session_at_disposal_is_not_written_a_second_time()
    {
        _world.SessionAfterDispose = SessionBytes;
        var signInId = (await StartAsync()).Started!.SignInId;

        await SubmitCodeAsync(signInId, Code);

        _accounts.Calls.ShouldBe(["AddTelegram:True"]);
    }

    [Test]
    public async Task A_session_saved_at_disposal_after_a_refused_completion_is_never_written()
    {
        await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code);
        _world.SessionAfterDispose = [4, 4, 4, 4];
        _accounts.Calls.Clear();

        await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code);

        _accounts.Calls.ShouldBe(["AddTelegram:False"]);
    }

    [Test]
    public async Task A_code_request_that_times_out_logs_the_new_session_out()
    {
        _world.SendCode = _ => throw new OperationCanceledException();

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.TelegramUnavailable);
        _world.LogOuts.ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_number_that_must_set_up_a_login_email_first_is_refused_and_no_email_is_sent()
    {
        _world.SendCode = _ => new TelegramSentCode("hash", TelegramCodeDelivery.Other, emailSetupRequired: true);

        var outcome = await StartAsync();

        outcome.Refusal.ShouldBe(TelegramSignInRefusal.EmailLoginRequired);
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.SendCode]);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_code_request_that_signs_the_session_in_by_itself_creates_the_account_without_a_code()
    {
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);

        var outcome = await StartAsync();

        outcome.Result.ShouldBe(StartTelegramSignInResult.Completed);
        outcome.Completion!.Result.ShouldBe(SubmitTelegramSignInResult.Created);
        var account = _accounts.Read(outcome.Completion.Completed!.AccountId);
        account.ExternalUserId.ShouldBe(FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture));
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(0);
        _world.CallCount(FakeTelegramConnection.GetSelf).ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
        _world.DisposeCalls.Values.ShouldBe([1]);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_code_request_that_signs_a_known_user_in_by_itself_is_refused_and_logs_the_new_session_out()
    {
        var existing = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var before = _accounts.Read(existing).ProtectedSecret;
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);

        var outcome = await StartAsync();

        outcome.Completion!.Refusal.ShouldBe(TelegramSignInRefusal.AccountAlreadyExists);
        _world.LoggedOutPacingKeys.ShouldBe([_world.Requests[^1].PacingKey]);
        _accounts.Read(existing).ProtectedSecret.ShouldBe(before);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_right_code_creates_the_account_with_the_protected_session_and_keeps_no_code()
    {
        var started = await StartAsync();

        var outcome = await SubmitCodeAsync(started.Started!.SignInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Created);
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.NotNeeded);
        outcome.Completed!.Renewed.ShouldBeFalse();
        var account = _accounts.Read(outcome.Completed.AccountId);
        account.Kind.ShouldBe(SourceKind.Telegram);
        account.AuthKind.ShouldBe(SourceAuthKind.TelegramSession);
        account.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        account.NotifyPreviewEnabled.ShouldBeTrue();
        account.ExternalUserId.ShouldBe(FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture));
        account.TelegramApiId.ShouldBe(12345);
        account.UserName.ShouldBe("Owner (…42)");
        account.DisplayName.ShouldBe(TelegramDefaults.DefaultDisplayName);
        account.IconKey.ShouldBeNull();
        account.CreatedUtc.ShouldBe(Now);
        account.ProtectedSecret.ShouldNotContain(ApiHash);
        TelegramStoredSecret.TryParse(_protector.Unprotect(account.ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.ApiHash.ShouldBe(ApiHash);
        secret.Session.ShouldBe(SessionBytes);
        account.ProtectedSecret.ShouldNotContain(Code);
        _store.Find(started.Started.SignInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
        _world.DisposeCalls[started.Started.SignInId].ShouldBe(1);
        _world.LogOuts.ShouldBe(0);
    }

    [Test]
    public async Task The_cleaned_name_and_the_icon_of_the_start_reach_the_new_account()
    {
        var input = Input();
        input.DisplayName = "  Private‮ chats  ";
        input.IconKey = "chat-dots";
        var started = await StartHandler().Handle(new StartTelegramSignInCommand(input, null, Phone), CancellationToken.None);

        var outcome = await SubmitCodeAsync(started.Started!.SignInId, Code);

        var account = _accounts.Read(outcome.Completed!.AccountId);
        account.DisplayName.ShouldBe("Private chats");
        account.IconKey.ShouldBe("chat-dots");
        outcome.Completed.DisplayName.ShouldBe("Private chats");
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_before_anything_is_reserved_or_sent()
    {
        var input = Input();
        input.DisplayName = "‮​";

        var outcome = await StartHandler().Handle(new StartTelegramSignInCommand(input, null, Phone), CancellationToken.None);

        outcome.Result.ShouldBe(StartTelegramSignInResult.InvalidName);
        _world.Requests.ShouldBeEmpty();
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task An_authorized_sign_in_without_session_bytes_logs_the_new_session_out_and_saves_nothing()
    {
        _world.SessionAfterConnect = null;
        var signInId = (await StartAsync()).Started!.SignInId;

        var outcome = await SubmitCodeAsync(signInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        (await _accounts.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_protected_session_over_the_limit_logs_the_new_session_out_and_saves_nothing()
    {
        _world.SessionAfterConnect = new byte[FieldLimits.MaxProtectedSecretLength];
        var signInId = (await StartAsync()).Started!.SignInId;

        var outcome = await SubmitCodeAsync(signInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _accounts.Calls.ShouldNotContain(call => call.StartsWith("AddTelegram", StringComparison.Ordinal));
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_failure_to_read_the_signed_in_user_logs_the_new_session_out()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.Unreachable));

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_log_out_on_a_disposed_connection_never_escapes_and_the_session_may_remain()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.Unreachable));
        _world.LogOutFailure = new ObjectDisposedException(nameof(FakeTelegramConnection));

        var outcome = await SubmitCodeAsync(signInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task An_unexpected_failure_after_authorization_is_rethrown_once_the_new_session_is_logged_out()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.HoldSelf = Task.FromException(new NotSupportedException());

        await Should.ThrowAsync<NotSupportedException>(() => SubmitCodeAsync(signInId, Code));

        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task An_unexpected_failure_after_authorization_whose_log_out_fails_answers_that_the_session_may_remain()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.HoldSelf = Task.FromException(new NotSupportedException());
        _world.LogOutFailure = new ObjectDisposedException(nameof(FakeTelegramConnection));

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);

        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(1);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_code_call_that_fails_at_telegram_after_the_timeout_is_logged_out_only_once_it_settled()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        var settling = _time.NextTimerCreated();

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));

        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        hold.SetException(new TelegramCallException(TelegramErrorKind.Unreachable));
        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.Calls.ShouldBe(
            [FakeTelegramConnection.Connect, FakeTelegramConnection.SendCode, FakeTelegramConnection.SignIn, FakeTelegramConnection.LogOut]);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        (await _accounts.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_code_call_that_never_settles_is_logged_out_after_the_second_bound()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        var settling = _time.NextTimerCreated();
        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.InFlightSettleSeconds));

        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _world.OpenConnections.ShouldBe(0);
        hold.SetResult();
    }

    [Test]
    public async Task A_password_call_that_fails_at_telegram_after_the_timeout_is_logged_out_only_once_it_settled()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        await SubmitCodeAsync(signInId, Code);
        var hold = new TaskCompletionSource();
        _world.HoldPassword = hold.Task;
        var submit = SubmitPasswordAsync(signInId, Password);
        var settling = _time.NextTimerCreated();

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));

        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        hold.SetException(new TelegramCallException(TelegramErrorKind.Unreachable));
        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        (await _accounts.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }

    [Test]
    public async Task A_code_call_that_succeeds_inside_the_settle_wait_is_taken_as_its_real_result()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        var settling = _time.NextTimerCreated();

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));
        hold.SetResult();

        var outcome = await submit;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Created);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        (await _accounts.ListAsync(CancellationToken.None)).Single().Id.ShouldBe(outcome.Completed!.AccountId);
    }

    [Test]
    public async Task A_code_call_that_asks_for_the_password_inside_the_settle_wait_goes_on_to_the_password_step()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        var settling = _time.NextTimerCreated();

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));
        hold.SetResult();

        var outcome = await submit;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.PasswordRequired);
        outcome.State.ShouldBe(TelegramSignInState.Waiting);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
    }

    [Test]
    public async Task A_password_call_that_succeeds_inside_the_settle_wait_is_taken_as_its_real_result()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        await SubmitCodeAsync(signInId, Code);
        var hold = new TaskCompletionSource();
        _world.HoldPassword = hold.Task;
        var submit = SubmitPasswordAsync(signInId, Password);
        var settling = _time.NextTimerCreated();

        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));
        hold.SetResult();

        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.Created);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        (await _accounts.ListAsync(CancellationToken.None)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_flood_wait_answered_inside_the_settle_wait_closes_the_sign_in_gate_and_is_rate_limited()
    {
        const int waitSeconds = 300;
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        await PassTheCallLimitAsync();

        hold.SetException(new TelegramCallException(TelegramErrorKind.FloodWait, waitSeconds));

        var outcome = await submit;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.RateLimited);
        outcome.RetryAfterSeconds.ShouldBe(waitSeconds);
        var callsBefore = _world.Calls.Count;
        var refused = await StartAsync();
        refused.Result.ShouldBe(StartTelegramSignInResult.RateLimited);
        _world.Calls.Count.ShouldBe(callsBefore);
    }

    [Test]
    public async Task A_wrong_code_answered_inside_the_settle_wait_counts_a_try_and_keeps_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        var submit = SubmitCodeAsync(signInId, Code);
        await PassTheCallLimitAsync();

        hold.SetException(new TelegramCallException(TelegramErrorKind.CodeInvalid));

        var outcome = await submit;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Refused);
        outcome.Refusal.ShouldBe(TelegramSignInRefusal.CodeInvalid);
        outcome.State.ShouldBe(TelegramSignInState.Waiting);
        _store.Find(signInId)!.CodeTries.ShouldBe(1);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
    }

    [Test]
    public async Task A_wrong_password_answered_inside_the_settle_wait_counts_a_try_and_keeps_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        await SubmitCodeAsync(signInId, Code);
        var hold = new TaskCompletionSource();
        _world.HoldPassword = hold.Task;
        var submit = SubmitPasswordAsync(signInId, Password);
        await PassTheCallLimitAsync();

        hold.SetException(new TelegramCallException(TelegramErrorKind.PasswordInvalid));

        var outcome = await submit;
        outcome.Refusal.ShouldBe(TelegramSignInRefusal.PasswordInvalid);
        outcome.State.ShouldBe(TelegramSignInState.Waiting);
        _store.Find(signInId)!.PasswordTries.ShouldBe(1);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
    }

    private async Task PassTheCallLimitAsync()
    {
        var settling = _time.NextTimerCreated();
        _time.Advance(TimeSpan.FromSeconds(TelegramSignInRules.CallTimeoutSeconds));
        await settling.WaitAsync(TimeSpan.FromSeconds(FailureGuardSeconds));
        _time.Advance(TimeSpan.FromSeconds(SecondsIntoTheSettleWait));
    }

    [Test]
    public async Task A_failing_log_out_after_a_code_timeout_answers_that_the_session_may_remain()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new OperationCanceledException();
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_log_out_that_telegram_answers_with_an_unregistered_key_counts_as_ended()
    {
        _world.FailNext(FakeTelegramConnection.SendCode, new TelegramCallException(TelegramErrorKind.Other));
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.SignInRequired);

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.TelegramUnavailable);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(1);
    }

    [Test]
    public async Task A_code_request_that_times_out_and_cannot_be_logged_out_answers_that_the_session_may_remain()
    {
        _world.SendCode = _ => throw new OperationCanceledException();
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.SessionMayRemain);
        _world.OpenConnections.ShouldBe(0);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
        _store.TryReserve(Now, null).ShouldBe(TelegramSignInReservation.Reserved);
    }

    [Test]
    public async Task A_resend_that_signs_the_session_in_and_cannot_be_logged_out_answers_that_the_session_may_remain()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.SessionMayRemain);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_refused_completion_whose_log_out_fails_answers_that_the_session_may_remain()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.Self = new TelegramSelf(5555, "Mallory", "99");
        var renewal = await RenewAsync(accountId);
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var outcome = await SubmitCodeAsync(renewal.Started!.SignInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);
        outcome.Refusal.ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_wrong_code_keeps_the_sign_in_until_the_third_try_ends_it_and_no_further_code_reaches_telegram()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.CodeInvalid);

        (await SubmitCodeAsync(signInId, "11111")).Refusal.ShouldBe(TelegramSignInRefusal.CodeInvalid);
        _store.Find(signInId).ShouldNotBeNull();
        (await SubmitCodeAsync(signInId, "22222")).Refusal.ShouldBe(TelegramSignInRefusal.CodeInvalid);
        _store.Find(signInId).ShouldNotBeNull();
        (await SubmitCodeAsync(signInId, "33333")).Refusal.ShouldBe(TelegramSignInRefusal.CodeInvalid);

        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.UnknownSignIn);
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(TelegramDefaults.MaxCodeTries);
        _world.LogOuts.ShouldBe(0);
    }

    [Test]
    public async Task An_expired_code_ends_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.CodeExpired);

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.Expired);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_flood_wait_on_the_code_ends_the_sign_in_with_the_wait()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.FloodWait, 90);

        var outcome = await SubmitCodeAsync(signInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.RateLimited);
        outcome.RetryAfterSeconds.ShouldBe(90);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Another_failure_of_the_code_logs_the_new_session_out_and_ends_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new TelegramCallException(TelegramErrorKind.SignInFailed);

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_code_call_that_times_out_logs_the_new_session_out_and_ends_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => throw new OperationCanceledException();

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_past_its_lifetime_is_expired_without_asking_telegram()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.SignInLifetimeSeconds);
        _world.Calls.Clear();

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.Expired);
        _world.Calls.ShouldBeEmpty();
        _world.OpenConnections.ShouldBe(0);
        _store.Find(signInId).ShouldBeNull();
    }

    [Test]
    public async Task A_number_without_an_account_ends_the_sign_in_and_registers_nothing()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.SignUpRequired;

        var outcome = await SubmitCodeAsync(signInId, Code);

        outcome.Refusal.ShouldBe(TelegramSignInRefusal.NotRegistered);
        _accounts.Calls.ShouldNotContain(call => call.StartsWith("AddTelegram", StringComparison.Ordinal));
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_code_for_an_account_with_a_two_step_password_asks_for_it_and_the_password_completes()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;

        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.PasswordRequired);
        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.WrongPhase);
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(1);
        var outcome = await SubmitPasswordAsync(signInId, Password);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Created);
        _accounts.Read(outcome.Completed!.AccountId).ProtectedSecret.ShouldNotContain(Password);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_password_route_before_the_password_phase_is_the_wrong_phase()
    {
        var signInId = (await StartAsync()).Started!.SignInId;

        (await SubmitPasswordAsync(signInId, Password)).Result.ShouldBe(SubmitTelegramSignInResult.WrongPhase);
        _world.CallCount(FakeTelegramConnection.Password).ShouldBe(0);
        _store.Find(signInId).ShouldNotBeNull();
    }

    [Test]
    public async Task A_wrong_password_three_times_ends_the_sign_in_and_no_further_password_reaches_telegram()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        _world.CheckPassword = _ => throw new TelegramCallException(TelegramErrorKind.PasswordInvalid);
        await SubmitCodeAsync(signInId, Code);

        for (var attempt = 0; attempt < TelegramDefaults.MaxPasswordTries; attempt++)
        {
            _store.Find(signInId).ShouldNotBeNull();
            (await SubmitPasswordAsync(signInId, Password)).Refusal.ShouldBe(TelegramSignInRefusal.PasswordInvalid);
        }

        _store.Find(signInId).ShouldBeNull();
        (await SubmitPasswordAsync(signInId, Password)).Result.ShouldBe(SubmitTelegramSignInResult.UnknownSignIn);
        _world.CallCount(FakeTelegramConnection.Password).ShouldBe(TelegramDefaults.MaxPasswordTries);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_flood_wait_on_the_password_ends_the_sign_in_with_the_wait()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        _world.CheckPassword = _ => throw new TelegramCallException(TelegramErrorKind.FloodWait, 30);
        await SubmitCodeAsync(signInId, Code);

        var outcome = await SubmitPasswordAsync(signInId, Password);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.RateLimited);
        outcome.RetryAfterSeconds.ShouldBe(30);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_password_call_that_times_out_logs_the_new_session_out()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        _world.CheckPassword = _ => throw new OperationCanceledException();
        await SubmitCodeAsync(signInId, Code);

        (await SubmitPasswordAsync(signInId, Password)).Result.ShouldBe(SubmitTelegramSignInResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Two_codes_sent_at_the_same_time_for_one_sign_in_never_both_reach_telegram()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;

        var first = SubmitCodeAsync(signInId, Code);
        var second = SubmitCodeAsync(signInId, Code);

        first.IsCompleted.ShouldBeFalse();
        second.IsCompleted.ShouldBeFalse();
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(1);
        hold.SetResult();
        (await first).Result.ShouldBe(SubmitTelegramSignInResult.Created);
        (await second).Result.ShouldBe(SubmitTelegramSignInResult.UnknownSignIn);
        _world.CallCount(FakeTelegramConnection.SignIn).ShouldBe(1);
        (await _accounts.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
        _world.DisposeCalls[signInId].ShouldBe(1);
    }

    [Test]
    public async Task A_request_dropped_while_telegram_signs_the_session_in_still_stores_the_account()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;
        using var dropped = new CancellationTokenSource();

        var submit = CodeHandler()
            .Handle(new SubmitTelegramCodeCommand(signInId, Code), dropped.Token);
        await dropped.CancelAsync();
        hold.SetResult();

        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.Created);
        (await _accounts.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
        _world.LogOuts.ShouldBe(0);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_cancel_while_a_code_is_running_waits_for_it_and_disposes_nothing_twice()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldSignIn = hold.Task;

        var submit = SubmitCodeAsync(signInId, Code);
        var cancel = new CancelTelegramSignInCommandHandler(_store, _time).Handle(new CancelTelegramSignInCommand(signInId), CancellationToken.None);

        cancel.IsCompleted.ShouldBeFalse();
        _world.OpenConnections.ShouldBe(1);
        hold.SetResult();
        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.Created);
        (await cancel).ShouldBeFalse();
        _world.DisposeCalls[signInId].ShouldBe(1);
        _world.LogOuts.ShouldBe(0);
    }

    [Test]
    public async Task A_second_sign_in_of_the_same_telegram_user_logs_only_the_new_session_out_and_keeps_the_existing_account()
    {
        var existing = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var before = _accounts.Read(existing).ProtectedSecret;
        _world.SessionAfterConnect = [5, 5, 5];
        var secondId = (await StartAsync()).Started!.SignInId;

        var second = await SubmitCodeAsync(secondId, Code);

        second.Result.ShouldBe(SubmitTelegramSignInResult.Refused);
        second.Refusal.ShouldBe(TelegramSignInRefusal.AccountAlreadyExists);
        _world.LogOuts.ShouldBe(1);
        _world.LoggedOutPacingKeys.ShouldBe([secondId]);
        (await _accounts.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
        _accounts.Read(existing).ProtectedSecret.ShouldBe(before);
        _world.OpenConnections.ShouldBe(0);
        _world.DisposeCalls[secondId].ShouldBe(1);
    }

    [Test]
    public async Task Renewal_with_another_telegram_user_logs_the_new_session_out_and_changes_nothing()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var before = _accounts.Read(accountId).ProtectedSecret;
        _world.Self = new TelegramSelf(5555, "Mallory", "99");

        var renewal = await RenewAsync(accountId);
        var outcome = await SubmitCodeAsync(renewal.Started!.SignInId, Code);

        outcome.Refusal.ShouldBe(TelegramSignInRefusal.WrongAccount);
        _world.LoggedOutPacingKeys.ShouldBe([renewal.Started.SignInId]);
        var account = _accounts.Read(accountId);
        account.ProtectedSecret.ShouldBe(before);
        account.ExternalUserId.ShouldBe(FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture));
        account.UserName.ShouldBe("Owner (…42)");
        (await _accounts.ListAsync(CancellationToken.None)).Count.ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task Renewal_with_the_same_user_replaces_the_session_with_the_stored_api_credentials_and_clears_the_flag()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var stored = _accounts.Read(accountId);
        await _accounts.MarkNeedsSignInAsync(accountId, stored.ProtectedSecret, CancellationToken.None);
        _world.SessionAfterConnect = [1, 1, 1];
        _world.Requests.Clear();

        var renewal = await RenewAsync(accountId);
        var outcome = await SubmitCodeAsync(renewal.Started!.SignInId, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);
        outcome.Completed!.Renewed.ShouldBeTrue();
        outcome.Completed.AccountId.ShouldBe(accountId);
        _world.Requests.Single().ApiId.ShouldBe(12345);
        _world.Requests.Single().ApiHash.ShouldBe(ApiHash);
        _world.Requests.Single().Session.ShouldBeNull();
        var renewed = _accounts.Read(accountId);
        renewed.NeedsSignIn.ShouldBeFalse();
        TelegramStoredSecret.TryParse(_protector.Unprotect(renewed.ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.Session.ShouldBe(new byte[] { 1, 1, 1 });
        _world.LogOuts.ShouldBe(0);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_second_renewal_of_an_account_with_a_waiting_sign_in_is_refused_without_asking_telegram()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var first = await RenewAsync(accountId);
        _world.Calls.Clear();
        _world.Requests.Clear();

        var second = await RenewAsync(accountId);

        first.Result.ShouldBe(StartTelegramSignInResult.Started);
        second.Result.ShouldBe(StartTelegramSignInResult.AlreadyRenewing);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
        _store.Find(first.Started!.SignInId).ShouldNotBeNull();
        (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.Started);
    }

    [Test]
    public async Task A_renewal_of_a_healthy_account_logs_the_old_session_out_once_and_never_the_new_one()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        _world.Requests.Clear();

        var outcome = await SubmitCodeAsync(renewal, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        var removal = _world.Requests.Single();
        removal.Purpose.ShouldBe(TelegramConnectionPurpose.Removal);
        removal.Session.ShouldBe(SessionBytes);
        removal.PacingKey.ShouldBe(accountId);
        _world.LoggedOutPacingKeys.ShouldBe([accountId]);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_old_session_is_logged_out_after_the_new_one_is_stored_and_the_account_lock_is_held_across_both()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        var hold = new TaskCompletionSource();
        _world.HoldLogOut = hold.Task;

        var submit = SubmitCodeAsync(renewal, Code);

        submit.IsCompleted.ShouldBeFalse();
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(1);
        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(accountId).ProtectedSecret), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 1, 1, 1 });
        var waiting = _lock.AcquireAsync(accountId, CancellationToken.None);
        waiting.IsCompleted.ShouldBeFalse();
        hold.SetResult();
        (await submit).RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        (await waiting).Dispose();
    }

    [Test]
    public async Task A_renewal_whose_write_committed_but_threw_goes_on_as_a_success()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        _accounts.FailAfterTelegramRenewal = new InvalidOperationException("the answer of the database was lost");

        SubmitTelegramSignInOutcome? submitted = null;
        await Should.NotThrowAsync(async () => submitted = await SubmitCodeAsync(renewal, Code));

        var outcome = submitted!;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        outcome.State.ShouldBe(TelegramSignInState.Ended);
        _world.LoggedOutPacingKeys.ShouldBe([accountId]);
        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(accountId).ProtectedSecret), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 1, 1, 1 });
        stored.AuthorizationId.ShouldBe(renewal);
        _world.OpenConnections.ShouldBe(0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_renewal_whose_write_and_re_read_both_threw_logs_out_neither_session_and_answers_that_a_session_may_remain(
        bool writeCommitted)
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        var lost = new InvalidOperationException("the database is gone");
        if (writeCommitted)
        {
            _accounts.FailAfterTelegramRenewal = lost;
        }
        else
        {
            _accounts.FailBeforeTelegramRenewal = lost;
        }

        _accounts.FailReadsAfterRenewalFailure = new InvalidOperationException("the database is still gone");
        var logOutsBefore = _world.CallCount(FakeTelegramConnection.LogOut);

        SubmitTelegramSignInOutcome? submitted = null;
        await Should.NotThrowAsync(async () => submitted = await SubmitCodeAsync(renewal, Code));

        var outcome = submitted!;
        outcome.Result.ShouldBe(SubmitTelegramSignInResult.SessionMayRemain);
        outcome.State.ShouldBe(TelegramSignInState.Ended);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(logOutsBefore);
        _world.LoggedOutPacingKeys.ShouldBeEmpty();
        _store.Find(renewal).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_renewal_whose_write_threw_without_writing_logs_the_new_session_out_and_fails_as_before()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var before = _accounts.Read(accountId).ProtectedSecret;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        _accounts.FailBeforeTelegramRenewal = new InvalidOperationException("the database is gone");

        await Should.ThrowAsync<InvalidOperationException>(() => SubmitCodeAsync(renewal, Code));

        _world.LoggedOutPacingKeys.ShouldBe([renewal]);
        _accounts.Read(accountId).ProtectedSecret.ShouldBe(before);
        _store.Find(renewal).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_connection_with_the_new_session_is_disposed_before_the_account_lock_is_released()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        var events = new List<string>();
        _lock = new RecordingTelegramSessionLock(events);
        _world.WhenDisposed = key => events.Add(key.ToString());

        (await SubmitCodeAsync(renewal, Code)).Result.ShouldBe(SubmitTelegramSignInResult.Renewed);

        events.ShouldBe(
            [RecordingTelegramSessionLock.Acquired, accountId.ToString(), renewal.ToString(), RecordingTelegramSessionLock.Released]);
    }

    [Test]
    public async Task The_renewal_takes_the_account_lock_before_it_writes()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        var before = _accounts.Read(accountId).ProtectedSecret;
        var held = await _lock.AcquireAsync(accountId, CancellationToken.None);
        _accounts.Calls.Clear();

        var submit = SubmitCodeAsync(renewal, Code);

        submit.IsCompleted.ShouldBeFalse();
        _accounts.Read(accountId).ProtectedSecret.ShouldBe(before);
        _accounts.Calls.ShouldBeEmpty();
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        held.Dispose();
        (await submit).Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        _accounts.Read(accountId).ProtectedSecret.ShouldNotBe(before);
    }

    [Test]
    public async Task A_failed_log_out_of_the_old_session_is_reported_and_the_renewal_still_stands()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var outcome = await SubmitCodeAsync(renewal, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Failed);
        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(accountId).ProtectedSecret), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 1, 1, 1 });
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_renewal_after_a_pass_rotated_the_old_session_still_succeeds()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        _world.SessionAfterConnect = [1, 1, 1];
        var renewal = (await RenewAsync(accountId)).Started!.SignInId;
        var stored = _accounts.Read(accountId).ProtectedSecret;
        TelegramStoredSecret.TryParse(_protector.Unprotect(stored), out var old).ShouldBeTrue();
        var rotated = _protector.Protect(old!.WithSession([3, 3, 3]).Serialize());
        (await _accounts.SaveRotatedSecretAsync(accountId, stored, rotated, CancellationToken.None)).ShouldBeTrue();

        var outcome = await SubmitCodeAsync(renewal, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(accountId).ProtectedSecret), out var renewed).ShouldBeTrue();
        renewed!.Session.ShouldBe(new byte[] { 1, 1, 1 });
        renewed.AuthorizationId.ShouldBe(renewal);
    }

    [Test]
    public async Task A_second_completion_for_one_account_never_overwrites_the_first_and_logs_only_its_own_session_out_once()
    {
        var accountId = (await SubmitCodeAsync((await StartAsync()).Started!.SignInId, Code)).Completed!.AccountId;
        var first = (await RenewAsync(accountId)).Started!.SignInId;
        var second = await AddRenewalBypassingTheStoreCheckAsync(accountId, _store.Find(first)!);
        (await SubmitCodeAsync(first, Code)).Result.ShouldBe(SubmitTelegramSignInResult.Renewed);
        var afterFirst = _accounts.Read(accountId).ProtectedSecret;

        var outcome = await SubmitCodeAsync(second, Code);

        outcome.Result.ShouldBe(SubmitTelegramSignInResult.Refused);
        outcome.Refusal.ShouldBe(TelegramSignInRefusal.RenewalSuperseded);
        _accounts.Read(accountId).ProtectedSecret.ShouldBe(afterFirst);
        _world.LoggedOutPacingKeys.Count(key => key == second).ShouldBe(1);
        _world.LoggedOutPacingKeys.ShouldNotContain(first);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_session_saved_at_disposal_never_overwrites_a_secret_that_changed_after_the_completion()
    {
        _world.SessionAfterDispose = [4, 4, 4, 4];
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.WhenDisposed = key =>
        {
            var account = _accounts.ListAsync(CancellationToken.None).GetAwaiter().GetResult().Single();
            _accounts.SaveRotatedSecretAsync(account.Id, account.ProtectedSecret, "rotated-by-a-pass", CancellationToken.None)
                .GetAwaiter().GetResult();
        };

        var outcome = await SubmitCodeAsync(signInId, Code);

        _accounts.Read(outcome.Completed!.AccountId).ProtectedSecret.ShouldBe("rotated-by-a-pass");
        _accounts.Calls.ShouldContain("SaveRotatedSecret:False");
    }

    [Test]
    public async Task A_session_saved_at_disposal_keeps_a_needs_sign_in_flag_and_an_error_set_after_the_completion()
    {
        _world.SessionAfterDispose = [4, 4, 4, 4];
        var signInId = (await StartAsync()).Started!.SignInId;
        _world.WhenDisposed = _ =>
        {
            var account = _accounts.ListAsync(CancellationToken.None).GetAwaiter().GetResult().Single();
            _accounts.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, CancellationToken.None).GetAwaiter().GetResult().ShouldBeTrue();
            _accounts.SetLastError(account.Id, SourceAccountErrors.TelegramUnreachable);
        };

        var outcome = await SubmitCodeAsync(signInId, Code);

        var stored = _accounts.Read(outcome.Completed!.AccountId);
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe(SourceAccountErrors.TelegramUnreachable);
        TelegramStoredSecret.TryParse(_protector.Unprotect(stored.ProtectedSecret), out var secret).ShouldBeTrue();
        secret!.Session.ShouldBe(new byte[] { 4, 4, 4, 4 });
        secret.AuthorizationId.ShouldBe(signInId);
    }

    [Test]
    public async Task A_renewal_for_a_mail_account_is_refused_before_telegram_is_asked()
    {
        var mail = new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, CreatedUtc = Now };
        await _accounts.AddAsync(mail, CancellationToken.None);

        (await RenewAsync(mail.Id)).Result.ShouldBe(StartTelegramSignInResult.NotTelegramAccount);
        (await RenewAsync(Guid.NewGuid())).Result.ShouldBe(StartTelegramSignInResult.UnknownAccount);
        _world.Calls.ShouldBeEmpty();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_code_is_refused_within_sixty_seconds_and_sent_after()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var handler = ResendHandler();
        _world.SendCode = _ => new TelegramSentCode("hash-2", TelegramCodeDelivery.Sms, false);

        var early = await handler.Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        var later = await handler.Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        early.Result.ShouldBe(ResendTelegramCodeResult.TooEarly);
        early.RetryAfterSeconds.ShouldBe(TelegramDefaults.CodeResendAfterSeconds);
        later.Result.ShouldBe(ResendTelegramCodeResult.Resent);
        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(1);
        _store.Find(signInId)!.PhoneCodeHash.ShouldBe("hash-2");
    }

    [Test]
    public async Task The_way_a_code_went_is_logged_on_the_start_and_on_a_resend_without_the_code_hash_or_the_number()
    {
        var capture = new LogCapture();
        _world.SendCode = _ => new TelegramSentCode("hash-marker-4f1a", TelegramCodeDelivery.App, false, codeType: "Auth_SentCodeTypeApp", nextCodeType: "Sms");
        var started = await StartHandler(capture: capture).Handle(new StartTelegramSignInCommand(Input(), null, Phone), CancellationToken.None);
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.SendCode = _ => new TelegramSentCode("hash-marker-8c2d", TelegramCodeDelivery.Sms, false, codeType: "Auth_SentCodeTypeSms");

        await ResendHandler(capture).Handle(new ResendTelegramCodeCommand(started.Started!.SignInId), CancellationToken.None);

        capture.Messages.ShouldContain(message => message.Contains("App") && message.Contains("Auth_SentCodeTypeApp") && message.Contains("Sms"));
        capture.Messages.ShouldContain(message => message.Contains("resent") && message.Contains("Auth_SentCodeTypeSms"));
        capture.AllText.ShouldAllBe(text => !text.Contains("hash-marker") && !text.Contains("000 00 42") && !text.Contains("790000042"));
    }

    [Test]
    public async Task A_resend_that_signs_the_session_in_ends_the_sign_in_after_a_log_out_and_creates_nothing()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.SendCode = _ => new TelegramSentCode(string.Empty, TelegramCodeDelivery.Other, false, alreadyAuthorized: true);

        (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.TelegramUnavailable);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _store.Find(signInId).ShouldBeNull();
        (await _accounts.ListAsync(CancellationToken.None)).ShouldBeEmpty();
        _world.OpenConnections.ShouldBe(0);
    }

    [TestCase(TelegramErrorKind.Unreachable)]
    [TestCase(TelegramErrorKind.Other)]
    [TestCase(TelegramErrorKind.CodeExpired)]
    [TestCase(TelegramErrorKind.SignInFailed)]
    public async Task A_telegram_failure_on_a_resend_ends_the_sign_in_after_a_log_out(TelegramErrorKind kind)
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(kind));

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        outcome.Result.ShouldBe(ResendTelegramCodeResult.TelegramUnavailable);
        outcome.State.ShouldBe(TelegramSignInState.Ended);
        _world.LoggedOutPacingKeys.ShouldBe([signInId]);
        _store.Find(signInId).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_telegram_failure_on_a_resend_whose_log_out_fails_says_that_the_session_may_remain()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.Unreachable));
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.Unreachable);

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        outcome.Result.ShouldBe(ResendTelegramCodeResult.SessionMayRemain);
        outcome.State.ShouldBe(TelegramSignInState.Ended);
        _store.Find(signInId).ShouldBeNull();
    }

    [Test]
    public async Task A_resend_without_a_further_delivery_keeps_the_sign_in_and_its_code_and_logs_nothing_out()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.NoFurtherDelivery));

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        outcome.Result.ShouldBe(ResendTelegramCodeResult.NoFurtherDelivery);
        outcome.State.ShouldBe(TelegramSignInState.Waiting);
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(0);
        _store.Find(signInId)!.PhoneCodeHash.ShouldBe("hash-1");
        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.Created);
    }

    [Test]
    public async Task Resends_after_no_further_delivery_answer_the_same_without_asking_telegram_again()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.NoFurtherDelivery));
        (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.NoFurtherDelivery);

        for (var resend = 0; resend < LaterResends; resend++)
        {
            var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

            outcome.Result.ShouldBe(ResendTelegramCodeResult.NoFurtherDelivery);
            outcome.State.ShouldBe(TelegramSignInState.Waiting);
        }

        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(1);
        _store.Find(signInId)!.PhoneCodeHash.ShouldBe("hash-1");
    }

    [Test]
    public async Task After_no_further_delivery_a_resend_inside_the_spacing_window_answers_no_further_delivery_not_too_early()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.NoFurtherDelivery));
        (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.NoFurtherDelivery);
        _clock.UtcNow = Now.AddSeconds(InsideTheSpacingWindowSeconds);

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        (outcome.Result, outcome.RetryAfterSeconds).ShouldBe((ResendTelegramCodeResult.NoFurtherDelivery, (int?)null));
        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(1);
    }

    [Test]
    public async Task A_flood_wait_on_a_resend_keeps_the_sign_in()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
        _world.FailNext(FakeTelegramConnection.ResendCode, new TelegramCallException(TelegramErrorKind.FloodWait, 45));

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        outcome.Result.ShouldBe(ResendTelegramCodeResult.RateLimited);
        outcome.RetryAfterSeconds.ShouldBe(45);
        _store.Find(signInId).ShouldNotBeNull();
    }

    [Test]
    public async Task A_resend_in_the_password_phase_is_the_wrong_phase_without_a_call_and_keeps_the_sign_in()
    {
        _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        var signInId = (await StartAsync()).Started!.SignInId;
        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.PasswordRequired);
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);

        var outcome = await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None);

        outcome.Result.ShouldBe(ResendTelegramCodeResult.WrongPhase);
        outcome.State.ShouldBe(TelegramSignInState.Waiting);
        _world.CallCount(FakeTelegramConnection.ResendCode).ShouldBe(0);
        _store.Find(signInId).ShouldNotBeNull();
    }

    [Test]
    public async Task A_resend_for_an_unknown_or_expired_sign_in_is_unknown_without_a_call()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _clock.UtcNow = Now.AddSeconds(TelegramDefaults.SignInLifetimeSeconds);
        _world.Calls.Clear();

        (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.UnknownSignIn);
        (await ResendHandler().Handle(new ResendTelegramCodeCommand(Guid.NewGuid()), CancellationToken.None)).Result
            .ShouldBe(ResendTelegramCodeResult.UnknownSignIn);
        _world.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Cancel_ends_the_sign_in_and_disposes_its_connection_once()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        var handler = new CancelTelegramSignInCommandHandler(_store, _time);

        (await handler.Handle(new CancelTelegramSignInCommand(signInId), CancellationToken.None)).ShouldBeTrue();
        (await handler.Handle(new CancelTelegramSignInCommand(signInId), CancellationToken.None)).ShouldBeFalse();
        _world.OpenConnections.ShouldBe(0);
        _world.DisposeCalls[signInId].ShouldBe(1);
        _world.LogOuts.ShouldBe(0);
        (await SubmitCodeAsync(signInId, Code)).Result.ShouldBe(SubmitTelegramSignInResult.UnknownSignIn);
    }

    [Test]
    public async Task Cancelling_an_expired_sign_in_ends_it_through_the_sweep_and_counts_as_cancelled()
    {
        var signInId = (await StartAsync()).Started!.SignInId;
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.SignInLifetimeSeconds));
        var handler = new CancelTelegramSignInCommandHandler(_store, _time);

        (await handler.Handle(new CancelTelegramSignInCommand(signInId), CancellationToken.None)).ShouldBeTrue();
        (await handler.Handle(new CancelTelegramSignInCommand(signInId), CancellationToken.None)).ShouldBeFalse();
        _world.DisposeCalls[signInId].ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public void The_commands_and_the_inputs_never_print_the_code_the_password_the_api_hash_or_the_phone_number()
    {
        new SubmitTelegramCodeCommand(Guid.NewGuid(), Code).ToString().ShouldNotContain(Code);
        new SubmitTelegramPasswordCommand(Guid.NewGuid(), Password).ToString().ShouldNotContain(Password);
        var start = new StartTelegramSignInCommand(Input(), null, Phone).ToString();
        start.ShouldNotContain(ApiHash);
        start.ShouldNotContain("000 00 42");
        new TelegramSentCode("hash-marker-9d", TelegramCodeDelivery.App, false).ToString()!.ShouldNotContain("hash-marker-9d");
    }

    private Task<StartTelegramSignInOutcome> StartAsync() =>
        StartHandler().Handle(new StartTelegramSignInCommand(Input(), null, Phone), CancellationToken.None);

    private Task<StartTelegramSignInOutcome> RenewAsync(Guid accountId) =>
        StartHandler().Handle(new StartTelegramSignInCommand(null, accountId, Phone), CancellationToken.None);

    private Task<SubmitTelegramSignInOutcome> SubmitCodeAsync(Guid signInId, string code) =>
        CodeHandler().Handle(new SubmitTelegramCodeCommand(signInId, code), CancellationToken.None);

    private Task<SubmitTelegramSignInOutcome> SubmitPasswordAsync(Guid signInId, string password) =>
        new SubmitTelegramPasswordCommandHandler(
                _store, Completion(), _signInGate, _clock, _time, NullLogger<SubmitTelegramPasswordCommandHandler>.Instance)
            .Handle(new SubmitTelegramPasswordCommand(signInId, password), CancellationToken.None);

    private SubmitTelegramCodeCommandHandler CodeHandler() =>
        new(_store, Completion(), _signInGate, _clock, _time, NullLogger<SubmitTelegramCodeCommandHandler>.Instance);

    private ResendTelegramCodeCommandHandler ResendHandler(LogCapture? capture = null) =>
        new(_store, Completion(), _signInGate, _clock, _time,
            capture is null ? NullLogger<ResendTelegramCodeCommandHandler>.Instance : new CapturingLogger<ResendTelegramCodeCommandHandler>(capture));

    private StartTelegramSignInCommandHandler StartHandler(ITelegramConnectionFactory? connections = null, LogCapture? capture = null) =>
        new(_accounts, connections ?? new FakeTelegramConnectionFactory(_world), _store, Completion(), _protector, _signInGate, _clock, _time,
            capture is null ? NullLogger<StartTelegramSignInCommandHandler>.Instance : new CapturingLogger<StartTelegramSignInCommandHandler>(capture));

    private TelegramSignInCompletion Completion() =>
        new(_accounts, _store, _protector, _clock, _creationLock, _lock, AccountSession(), _signInGate, _time,
            NullLogger<TelegramSignInCompletion>.Instance);

    private TelegramAccountSession AccountSession()
    {
        var resolver = new MailboxCredentialResolver(
            _accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()), NullLogger<MailboxCredentialResolver>.Instance);
        return TelegramAccountSessions.Create(_world, _accounts, resolver, _protector, _lock);
    }

    private async Task<Guid> AddRenewalBypassingTheStoreCheckAsync(Guid accountId, PendingTelegramSignIn twin)
    {
        var id = Guid.NewGuid();
        var pending = new PendingTelegramSignIn
        {
            Id = id,
            Connection = new FakeTelegramConnectionFactory(_world).Create(
                new TelegramConnectionRequest(id, twin.ApiId, twin.ApiHash, null, TelegramConnectionPurpose.SignIn, NotificationReadMode.None, 0)),
            ApiId = twin.ApiId,
            ApiHash = twin.ApiHash,
            PhoneNumber = twin.PhoneNumber,
            PhoneCodeHash = twin.PhoneCodeHash,
            DisplayName = twin.DisplayName,
            AccountId = accountId,
            ReplacedProtectedSecret = twin.ReplacedProtectedSecret,
            ReplacedAuthorizationId = twin.ReplacedAuthorizationId,
            ExpiresUtc = twin.ExpiresUtc,
            CodeSentUtc = twin.CodeSentUtc,
            Phase = TelegramSignInPhase.CodeRequired,
        };
        await pending.Connection.ConnectAsync(CancellationToken.None);
        _store.AddReserved(pending);
        return id;
    }

    private async Task MeetFloodWaitAsync(string floodedCall, int waitSeconds)
    {
        var flood = new TelegramCallException(TelegramErrorKind.FloodWait, waitSeconds);
        if (floodedCall == FakeTelegramConnection.SendCode)
        {
            _world.FailNext(floodedCall, flood);
            (await StartAsync()).Result.ShouldBe(StartTelegramSignInResult.RateLimited);
            return;
        }

        if (floodedCall == FakeTelegramConnection.Password)
        {
            _world.SignIn = _ => TelegramAuthorizationStep.PasswordRequired;
        }

        var signInId = (await StartAsync()).Started!.SignInId;
        _world.FailNext(floodedCall, flood);
        if (floodedCall == FakeTelegramConnection.ResendCode)
        {
            _clock.UtcNow = _clock.UtcNow.AddSeconds(TelegramDefaults.CodeResendAfterSeconds);
            (await ResendHandler().Handle(new ResendTelegramCodeCommand(signInId), CancellationToken.None)).Result
                .ShouldBe(ResendTelegramCodeResult.RateLimited);
            return;
        }

        var code = await SubmitCodeAsync(signInId, Code);
        if (floodedCall == FakeTelegramConnection.Password)
        {
            code.Result.ShouldBe(SubmitTelegramSignInResult.PasswordRequired);
            (await SubmitPasswordAsync(signInId, Password)).Result.ShouldBe(SubmitTelegramSignInResult.RateLimited);
            _world.SignIn = _ => TelegramAuthorizationStep.Authorized;
            return;
        }

        code.Result.ShouldBe(SubmitTelegramSignInResult.RateLimited);
    }

    private static TelegramSignInInput Input() => new() { ApiId = "12345", ApiHash = ApiHash, PhoneNumber = Phone };
}
