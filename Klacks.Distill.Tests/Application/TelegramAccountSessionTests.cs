// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The connection test and the removal of a stored Telegram account: one call each, under the account's session lock, with the
/// matching purpose and the account as stored once the lock is held; a lost session flags the account conditionally; a rotated
/// session is kept; the removal ends the session within its own time limit and removes the rows in every case.
/// </summary>
[TestFixture]
public class TelegramAccountSessionTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";
    private const string PreviousError = "previous-error";
    private const int ApiId = 12345;
    private const int RealWaitLimitSeconds = 3;

    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    private FakeTelegram _world = null!;
    private TelegramFloodGate _gate = null!;
    private ManualTimeProvider _time = null!;
    private InMemorySourceAccountRepository _accounts = null!;
    private DataProtectionSecretProtector _protector = null!;
    private TelegramSessionLock _lock = null!;
    private SourceAccount _account = null!;

    [SetUp]
    public async Task SetUp()
    {
        _world = new FakeTelegram();
        _gate = new TelegramFloodGate();
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _accounts = new InMemorySourceAccountRepository(conditionalWrites: true);
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _lock = new TelegramSessionLock();
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, IsEnabled = true,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(ApiHash, [1, 2, 3]).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = ApiId,
            ProcessingMode = SourceProcessingMode.NotifyOnly, LastError = PreviousError,
        };
        await _accounts.AddAsync(_account, CancellationToken.None);
    }

    [Test]
    public async Task The_test_reads_only_the_own_user_with_the_test_purpose()
    {
        var result = await Session().TestAsync(_account.Id, CancellationToken.None);

        result!.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        result.Ok.ShouldBeTrue();
        result.MessageCount.ShouldBeNull();
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.GetSelf]);
        var request = _world.Requests.Single();
        request.Purpose.ShouldBe(TelegramConnectionPurpose.Test);
        request.Session.ShouldBe(new byte[] { 1, 2, 3 });
        request.ApiId.ShouldBe(ApiId);
        request.ReadMode.ShouldBe(NotificationReadMode.None);
        request.SelfUserId.ShouldBe(FakeTelegram.SelfUserId);
        _world.DisposeCalls[_account.Id].ShouldBe(1);
        _world.OpenConnections.ShouldBe(0);
        _accounts.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Another_telegram_user_behind_the_session_fails_the_test_and_flags_nothing()
    {
        _world.Self = new TelegramSelf(5555, "Mallory", "99");

        (await Session().TestAsync(_account.Id, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.Failed);
        _accounts.Read(_account.Id).NeedsSignIn.ShouldBeFalse();
    }

    [TestCase(FakeTelegramConnection.GetSelf)]
    [TestCase(FakeTelegramConnection.Connect)]
    public async Task A_lost_or_unloadable_session_flags_the_account_like_a_pass(string failingCall)
    {
        _world.FailNext(failingCall, new TelegramCallException(TelegramErrorKind.SignInRequired));

        (await Session().TestAsync(_account.Id, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        var stored = _accounts.Read(_account.Id);
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe(PreviousError);
        _accounts.Calls.ShouldBe(["MarkNeedsSignIn:True"]);
    }

    [Test]
    public async Task A_lost_session_does_not_flag_or_overwrite_an_account_renewed_meanwhile()
    {
        var renewed = _protector.Protect(TelegramStoredSecret.From(ApiHash, [9, 9]).Serialize());
        _world.SessionAfterConnect = [7, 7];
        _world.CancelWhen = call =>
        {
            if (call == FakeTelegramConnection.GetSelf)
            {
                _accounts.SaveRenewedTelegramSessionAsync(
                        _account.Id, _account.ExternalUserId!, _account.ProtectedSecret, renewed, CancellationToken.None)
                    .GetAwaiter().GetResult();
            }

            return false;
        };
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.SignInRequired));

        (await Session().TestAsync(_account.Id, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.Failed);

        var stored = _accounts.Read(_account.Id);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.ProtectedSecret.ShouldBe(renewed);
        _accounts.Calls.ShouldContain("MarkNeedsSignIn:False");
        _accounts.Calls.ShouldContain("SaveRotatedSecret:False");
    }

    [TestCase(TelegramErrorKind.FloodWait, SourceConnectionTestKind.TelegramFloodWait)]
    [TestCase(TelegramErrorKind.Unreachable, SourceConnectionTestKind.TelegramUnreachable)]
    [TestCase(TelegramErrorKind.Other, SourceConnectionTestKind.TelegramUnreachable)]
    [TestCase(TelegramErrorKind.MethodRefused, SourceConnectionTestKind.Failed)]
    public async Task A_failed_test_reports_its_kind_and_marks_nothing(TelegramErrorKind error, SourceConnectionTestKind expected)
    {
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(error, 30));

        var result = await Session().TestAsync(_account.Id, CancellationToken.None);

        result!.Kind.ShouldBe(expected);
        result.Ok.ShouldBeFalse();
        var stored = _accounts.Read(_account.Id);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBe(PreviousError);
        _accounts.Calls.ShouldBeEmpty();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_flood_wait_on_a_test_closes_the_flood_gate_of_that_account()
    {
        const int waitSeconds = 300;
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.FloodWait, waitSeconds));

        (await Session().TestAsync(_account.Id, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.TelegramFloodWait);

        _gate.ClosedUntil(_account.Id, Now).ShouldBe(Now.AddSeconds(waitSeconds));
        _gate.ClosedUntil(Guid.NewGuid(), Now).ShouldBeNull();
    }

    [Test]
    public async Task A_test_while_the_flood_gate_is_closed_answers_flood_wait_without_any_telegram_call()
    {
        _gate.Close(_account.Id, Now.AddMinutes(5));

        var result = await Session().TestAsync(_account.Id, CancellationToken.None);

        result!.Kind.ShouldBe(SourceConnectionTestKind.TelegramFloodWait);
        _world.Requests.ShouldBeEmpty();
        _world.Calls.ShouldBeEmpty();
        _accounts.Calls.ShouldBeEmpty();
        _time.Advance(TimeSpan.FromMinutes(5));
        (await Session().TestAsync(_account.Id, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.Connected);
    }

    [Test]
    public async Task A_removal_while_the_flood_gate_is_closed_still_tries_its_log_out_once()
    {
        _gate.Close(_account.Id, Now.AddMinutes(5));

        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.ShouldBe(new(true, RemoteLogoutResult.Done));
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(1);
    }

    [Test]
    public async Task A_flood_wait_on_a_removal_reports_failed_removes_the_rows_and_closes_the_flood_gate()
    {
        const int waitSeconds = 120;
        _world.LogOutFailure = new TelegramCallException(TelegramErrorKind.FloodWait, waitSeconds);

        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.ShouldBe(new(true, RemoteLogoutResult.Failed));
        _world.CallCount(FakeTelegramConnection.LogOut).ShouldBe(1);
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
        _gate.ClosedUntil(_account.Id, Now).ShouldBe(Now.AddSeconds(waitSeconds));
    }

    [Test]
    public async Task A_test_that_telegram_does_not_answer_ends_within_its_own_limit_and_releases_the_lock()
    {
        _world.HoldSelf = new TaskCompletionSource().Task;
        var bounded = _time.NextTimerCreated();

        var test = Session().TestAsync(_account.Id, CancellationToken.None);
        await ShouldFinishAsync(bounded);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.ConnectionTestTimeoutSeconds));
        await ShouldFinishAsync(test);

        (await test)!.Kind.ShouldBe(SourceConnectionTestKind.TelegramUnreachable);
        _world.ConnectTokenCanBeCancelled.ShouldBe([true]);
        _world.OpenConnections.ShouldBe(0);
        _accounts.Read(_account.Id).NeedsSignIn.ShouldBeFalse();
        (await _lock.AcquireAsync(_account.Id, CancellationToken.None)).Dispose();
    }

    [Test]
    public async Task A_test_dropped_by_its_request_while_telegram_does_not_answer_ends_as_cancelled()
    {
        _world.HoldSelf = new TaskCompletionSource().Task;
        using var dropped = new CancellationTokenSource();

        var test = Session().TestAsync(_account.Id, dropped.Token);
        await dropped.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => test);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task The_log_out_limit_of_a_removal_runs_on_the_injected_clock()
    {
        _world.HoldLogOut = new TaskCompletionSource().Task;
        var bounded = _time.NextTimerCreated();

        var removal = Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);
        await ShouldFinishAsync(bounded);
        _time.Advance(TimeSpan.FromSeconds(TelegramDefaults.LogOutTimeoutSeconds));
        await ShouldFinishAsync(removal);

        (await removal).ShouldBe(new(true, RemoteLogoutResult.Failed));
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task An_account_that_needs_a_sign_in_or_has_no_readable_secret_is_not_tested_at_telegram()
    {
        var flagged = await AddAccountAsync(account => account.NeedsSignIn = true);
        var unreadable = await AddAccountAsync(account => account.ProtectedSecret = "not-protected");
        var notTelegramJson = await AddAccountAsync(account => account.ProtectedSecret = _protector.Protect("{}"));

        (await Session().TestAsync(flagged, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        (await Session().TestAsync(unreadable, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        (await Session().TestAsync(notTelegramJson, CancellationToken.None))!.Kind.ShouldBe(SourceConnectionTestKind.SignInRequired);
        _world.Requests.ShouldBeEmpty();
        _accounts.Read(unreadable).NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task A_test_of_an_account_removed_meanwhile_finds_nothing()
    {
        await _accounts.RemoveAsync(_account.Id, CancellationToken.None);

        (await Session().TestAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_session_the_library_rotated_during_the_test_is_stored()
    {
        _world.SessionAfterConnect = [7, 7];

        await Session().TestAsync(_account.Id, CancellationToken.None);

        StoredSecret().Session.ShouldBe(new byte[] { 7, 7 });
        StoredSecret().ApiHash.ShouldBe(ApiHash);
        _accounts.Calls.ShouldBe(["SaveRotatedSecret:True"]);
    }

    [Test]
    public async Task A_session_the_library_saved_at_disposal_is_stored()
    {
        _world.SessionAfterConnect = [7, 7];
        _world.SessionAfterDispose = [8, 8];

        await Session().TestAsync(_account.Id, CancellationToken.None);

        StoredSecret().Session.ShouldBe(new byte[] { 8, 8 });
    }

    [Test]
    public async Task A_rotated_session_is_stored_even_when_the_test_fails()
    {
        _world.SessionAfterConnect = [7, 7];
        _world.FailNext(FakeTelegramConnection.GetSelf, new TelegramCallException(TelegramErrorKind.Unreachable));

        await Session().TestAsync(_account.Id, CancellationToken.None);

        StoredSecret().Session.ShouldBe(new byte[] { 7, 7 });
    }

    [Test]
    public async Task An_unchanged_session_is_not_written()
    {
        _world.SessionAfterConnect = [1, 2, 3];

        await Session().TestAsync(_account.Id, CancellationToken.None);

        _accounts.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task The_test_uses_the_session_stored_when_it_gets_the_lock()
    {
        var lease = await _lock.AcquireAsync(_account.Id, CancellationToken.None);
        var test = Session().TestAsync(_account.Id, CancellationToken.None);
        test.IsCompleted.ShouldBeFalse();
        _world.Requests.ShouldBeEmpty();

        var rotated = _protector.Protect(TelegramStoredSecret.From(ApiHash, [4, 4]).Serialize());
        (await _accounts.SaveRotatedSecretAsync(_account.Id, _account.ProtectedSecret, rotated, CancellationToken.None)).ShouldBeTrue();
        lease.Dispose();

        (await test)!.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        _world.Requests.Single().Session.ShouldBe(new byte[] { 4, 4 });
    }

    [Test]
    public async Task A_test_and_a_removal_at_the_same_moment_never_use_the_session_twice()
    {
        var hold = new TaskCompletionSource();
        _world.HoldSelf = hold.Task;
        var session = Session();

        var test = session.TestAsync(_account.Id, CancellationToken.None);
        var removal = session.LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        removal.IsCompleted.ShouldBeFalse();
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.GetSelf]);
        _world.OpenConnections.ShouldBe(1);
        hold.SetResult();
        (await test)!.Kind.ShouldBe(SourceConnectionTestKind.Connected);
        (await removal).RemoteLogout.ShouldBe(RemoteLogoutResult.Done);

        _world.MaxOpenConnections.ShouldBe(1);
        _world.Calls.ShouldBe(
            [FakeTelegramConnection.Connect, FakeTelegramConnection.GetSelf, FakeTelegramConnection.Connect, FakeTelegramConnection.LogOut]);
    }

    [Test]
    public async Task The_removal_ends_the_session_with_the_removal_purpose_within_its_own_limit_and_then_removes_the_rows()
    {
        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.Removed.ShouldBeTrue();
        outcome.RemoteLogout.ShouldBe(RemoteLogoutResult.Done);
        _world.LogOuts.ShouldBe(1);
        _world.LogOutTokenCanBeCancelled.ShouldBe([true]);
        _world.Requests.Single().Purpose.ShouldBe(TelegramConnectionPurpose.Removal);
        _world.Requests.Single().Session.ShouldBe(new byte[] { 1, 2, 3 });
        _world.Calls.ShouldBe([FakeTelegramConnection.Connect, FakeTelegramConnection.LogOut]);
        _world.OpenConnections.ShouldBe(0);
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
    }

    [TestCase(TelegramErrorKind.Unreachable)]
    [TestCase(TelegramErrorKind.SignInRequired)]
    [TestCase(TelegramErrorKind.MethodRefused)]
    public async Task A_removal_whose_log_out_fails_still_removes_the_rows_and_reports_failed(TelegramErrorKind error)
    {
        _world.LogOutFailure = new TelegramCallException(error);

        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.ShouldBe(new(true, RemoteLogoutResult.Failed));
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_removal_whose_log_out_fails_unexpectedly_still_removes_the_rows_and_reports_failed()
    {
        _world.LogOutFailure = new ObjectDisposedException(nameof(FakeTelegramConnection));

        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.ShouldBe(new(true, RemoteLogoutResult.Failed));
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
        _world.OpenConnections.ShouldBe(0);
    }

    [TestCase(FakeTelegramConnection.Connect)]
    [TestCase(FakeTelegramConnection.LogOut)]
    public async Task A_removal_whose_log_out_runs_out_of_time_still_removes_the_rows_and_reports_failed(string slowCall)
    {
        _world.CancelWhen = call => call == slowCall;

        var outcome = await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None);

        outcome.ShouldBe(new(true, RemoteLogoutResult.Failed));
        _world.LogOuts.ShouldBe(0);
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task An_account_without_a_usable_session_is_removed_without_any_telegram_call_and_reports_failed()
    {
        var flagged = await AddAccountAsync(account => account.NeedsSignIn = true);
        var unreadable = await AddAccountAsync(account => account.ProtectedSecret = "not-protected");

        (await Session().LogOutAndRemoveAsync(flagged, CancellationToken.None)).ShouldBe(new(true, RemoteLogoutResult.Failed));
        (await Session().LogOutAndRemoveAsync(unreadable, CancellationToken.None)).ShouldBe(new(true, RemoteLogoutResult.Failed));
        _world.Requests.ShouldBeEmpty();
        (await _accounts.FindAsync(flagged, CancellationToken.None)).ShouldBeNull();
        (await _accounts.FindAsync(unreadable, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_removal_waits_for_the_lock_and_a_request_dropped_while_waiting_changes_nothing()
    {
        var lease = await _lock.AcquireAsync(_account.Id, CancellationToken.None);
        using var dropped = new CancellationTokenSource();

        var removal = Session().LogOutAndRemoveAsync(_account.Id, dropped.Token);
        removal.IsCompleted.ShouldBeFalse();
        await dropped.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => removal);
        lease.Dispose();
        _world.Requests.ShouldBeEmpty();
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_request_dropped_after_the_lock_is_held_still_ends_the_session_and_removes_the_rows()
    {
        var hold = new TaskCompletionSource();
        _world.HoldLogOut = hold.Task;
        using var dropped = new CancellationTokenSource();

        var removal = Session().LogOutAndRemoveAsync(_account.Id, dropped.Token);
        await dropped.CancelAsync();
        hold.SetResult();

        (await removal).ShouldBe(new(true, RemoteLogoutResult.Done));
        (await _accounts.FindAsync(_account.Id, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_removal_of_an_account_removed_meanwhile_reports_nothing_removed()
    {
        await _accounts.RemoveAsync(_account.Id, CancellationToken.None);

        (await Session().LogOutAndRemoveAsync(_account.Id, CancellationToken.None)).ShouldBe(new(false, RemoteLogoutResult.NotNeeded));
        _world.Requests.ShouldBeEmpty();
    }

    private static async Task ShouldFinishAsync(Task task) =>
        (await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(RealWaitLimitSeconds)))).ShouldBe(task);

    private TelegramStoredSecret StoredSecret()
    {
        TelegramStoredSecret.TryParse(_protector.Unprotect(_accounts.Read(_account.Id).ProtectedSecret), out var stored).ShouldBeTrue();
        return stored!;
    }

    private async Task<Guid> AddAccountAsync(Action<SourceAccount> change)
    {
        var account = _accounts.Read(_account.Id);
        account.Id = Guid.NewGuid();
        change(account);
        await _accounts.AddAsync(account, CancellationToken.None);
        return account.Id;
    }

    private TelegramAccountSession Session()
    {
        var resolver = new MailboxCredentialResolver(
            _accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()), NullLogger<MailboxCredentialResolver>.Instance);
        return TelegramAccountSessions.Create(_world, _accounts, resolver, _protector, _lock, _gate, _time);
    }
}
