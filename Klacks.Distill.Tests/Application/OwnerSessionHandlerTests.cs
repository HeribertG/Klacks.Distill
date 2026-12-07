// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Klacks.Distill.Api.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class OwnerSessionHandlerTests
{
    private const string Password = "first-owner-password-9a7b";
    private const string WrongPassword = "not-the-owner-password-1c";
    private const string NewPassword = "second-owner-password-3d5e";
    private const string LocalSetupCodePath = "local-mode-never-writes-this-file.txt";
    private const string UnknownEnrolment = "no-such-enrolment";
    private const string AnyCode = "000000";

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7");
    private static readonly SignInDevice OtherDevice = new(DevicePlatform.Linux, DeviceBrowser.Firefox, "192.0.2.80");
    private static readonly DateTime PictureSaved = new DateTime(2026, 11, 29, 10, 15, 30, DateTimeKind.Utc).AddTicks(1_234_560);

    private InMemoryOwnerAccountRepository _repository = null!;
    private InMemoryOwnerSessionRepository _sessions = null!;
    private InMemoryProfilePictureRepository _pictures = null!;
    private AspNetOwnerPasswordHasher _hasher = null!;
    private CountingOwnerPasswordHasher _counting = null!;
    private AdjustableTimeProvider _time = null!;
    private InMemoryAuthThrottleRepository _throttle = null!;
    private InMemorySignInEventRepository _events = null!;
    private FixedClock _clock = null!;
    private DeploymentMode _mode;
    private LogCapture _logs = null!;
    private InMemoryOwnerSecondFactorRepository _factors = null!;
    private InMemoryPendingTotpEnrolmentStore _pending = null!;
    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    [SetUp]
    public void SetUp()
    {
        _sessions = new InMemoryOwnerSessionRepository();
        _repository = new InMemoryOwnerAccountRepository(_sessions);
        _sessions.StoredPasswordHash = () => _repository.Owner?.PasswordHash;
        _pictures = new InMemoryProfilePictureRepository();
        _hasher = new AspNetOwnerPasswordHasher();
        _counting = new CountingOwnerPasswordHasher(_hasher);
        _time = new AdjustableTimeProvider(Start);
        _throttle = new InMemoryAuthThrottleRepository();
        _events = new InMemorySignInEventRepository();
        _clock = new FixedClock(Start.UtcDateTime);
        _factors = new InMemoryOwnerSecondFactorRepository(_repository, _sessions);
        _pending = new InMemoryPendingTotpEnrolmentStore(_time);
        _mode = DeploymentMode.Local;
        _logs = new LogCapture();
    }

    [Test]
    public async Task Without_an_owner_the_state_is_setup_required_even_with_a_session()
    {
        var state = await NewStateHandler().Handle(new GetSessionStateQuery(true), CancellationToken.None);

        state.State.ShouldBe(SessionState.SetupRequired);
        state.PasswordMinLength.ShouldBe(OwnerPasswordRules.MinLength);
        state.PasswordMaxLength.ShouldBe(OwnerPasswordRules.MaxLength);
    }

    [TestCase(true, SessionState.SignedIn)]
    [TestCase(false, SessionState.SignedOut)]
    public async Task With_an_owner_the_state_follows_the_session(bool authenticated, SessionState expected)
    {
        await SetupAsync();

        var state = await NewStateHandler().Handle(new GetSessionStateQuery(authenticated), CancellationToken.None);

        state.State.ShouldBe(expected);
    }

    [Test]
    public async Task A_signed_in_session_without_a_picture_has_no_picture_and_no_version()
    {
        await SetupAsync();

        var state = await NewStateHandler().Handle(new GetSessionStateQuery(true), CancellationToken.None);

        state.HasProfilePicture.ShouldBeFalse();
        state.ProfilePictureVersion.ShouldBeNull();
    }

    [Test]
    public async Task A_signed_in_session_with_a_picture_names_its_time_as_unix_milliseconds()
    {
        await SetupAsync();
        _pictures.Stored = new ProfilePicture { Id = SingleRowIds.ProfilePicture, Content = [1], UpdatedUtc = PictureSaved };

        var state = await NewStateHandler().Handle(new GetSessionStateQuery(true), CancellationToken.None);

        state.HasProfilePicture.ShouldBeTrue();
        state.ProfilePictureVersion.ShouldBe(new DateTimeOffset(PictureSaved).ToUnixTimeMilliseconds());
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Without_a_signed_in_session_the_picture_is_never_read_and_never_named(bool withOwner)
    {
        if (withOwner)
        {
            await SetupAsync();
        }

        _pictures.Stored = new ProfilePicture { Id = SingleRowIds.ProfilePicture, Content = [1], UpdatedUtc = PictureSaved };

        var state = await NewStateHandler().Handle(new GetSessionStateQuery(withOwner ? false : true), CancellationToken.None);

        state.HasProfilePicture.ShouldBeFalse();
        state.ProfilePictureVersion.ShouldBeNull();
        _pictures.Reads.ShouldBe(0);
    }

    [Test]
    public async Task The_setup_stores_a_hash_and_opens_the_first_session_whose_hash_alone_is_stored()
    {
        var outcome = await SetupAsync();

        outcome.Result.ShouldBe(SetupOwnerResult.Created);
        _repository.Owner.ShouldNotBeNull();
        _repository.Owner.Id.ShouldBe(SingleRowIds.OwnerAccount);
        _repository.Owner.PasswordHash.ShouldNotContain(Password);
        _hasher.Verify(_repository.Owner.PasswordHash, Password).ShouldBe(OwnerPasswordCheck.Correct);
        var session = _sessions.Rows.ShouldHaveSingleItem();
        session.TokenHash.ShouldBe(OwnerSessionTokens.Hash(outcome.SessionToken!));
        session.TokenHash.ShouldNotContain(outcome.SessionToken!);
        session.AuthMethod.ShouldBe(OwnerAuthMethod.Password);
        session.DevicePlatform.ShouldBe(Device.Platform);
        session.DeviceBrowser.ShouldBe(Device.Browser);
        session.CreatedIp.ShouldBe(Device.Ip);
        session.AuthenticatedUtc.ShouldBe(Start.UtcDateTime);
        session.IdleExpiresUtc.ShouldBe(Start.UtcDateTime.AddHours(OwnerSessionDefaults.IdleHours));
        session.AbsoluteExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(OwnerSessionDefaults.AbsoluteDays));
        outcome.ToString().ShouldNotContain(outcome.SessionToken!);
    }

    [Test]
    public async Task A_second_setup_is_refused_and_changes_nothing()
    {
        await SetupAsync();
        var before = _repository.Owner!.PasswordHash;

        var outcome = await NewSetupHandler().Handle(new SetupOwnerCommand(NewPassword, Device), CancellationToken.None);

        outcome.ShouldBe(new SetupOwnerOutcome(SetupOwnerResult.AlreadyExists, null));
        _repository.Owner!.PasswordHash.ShouldBe(before);
    }

    [Test]
    public async Task In_the_internet_mode_the_setup_needs_the_issued_code_blocks_after_six_wrong_ones_and_retires_it()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-setup-handler-{Guid.NewGuid():N}");
        var file = Path.Combine(folder, SetupCodeRules.FileName);
        try
        {
            var gate = new SetupCodeGate(true, file, _time, new CapturingLogger<SetupCodeGate>(_logs));
            gate.Issue();
            var code = File.ReadAllText(file).Trim();
            var handler = new SetupOwnerCommandHandler(
                _repository, _hasher, _clock, gate, _pending, NewSecondFactor(), NewPasskeyRegistrar(), NewIssuer(), NewRecorder(), new CapturingLogger<SetupOwnerCommandHandler>(_logs));
            var state = new GetSessionStateQueryHandler(_repository, _pictures, gate, Options.Create(new DeploymentOptions { Mode = DeploymentMode.Internet }));

            (await state.Handle(new GetSessionStateQuery(false), CancellationToken.None)).SetupCodeRequired.ShouldBeTrue();
            (await handler.Handle(new SetupOwnerCommand(Password, Device, null, UnknownEnrolment, AnyCode), CancellationToken.None))
                .Result.ShouldBe(SetupOwnerResult.SetupCodeRefused);
            _repository.Owner.ShouldBeNull();
            for (var attempt = 1; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
            {
                await handler.Handle(new SetupOwnerCommand(Password, Device, "AAAA-AAAA-AAAA-AAAA", UnknownEnrolment, AnyCode), CancellationToken.None);
            }

            var blocked = await handler.Handle(new SetupOwnerCommand(Password, Device, code, UnknownEnrolment, AnyCode), CancellationToken.None);
            blocked.Result.ShouldBe(SetupOwnerResult.SetupCodeBlocked);
            blocked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));
            _repository.Owner.ShouldBeNull();
            _time.Advance(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));

            var enrolment = (await NewSetupEnrolmentHandler(gate).Handle(new StartSetupTotpEnrolmentCommand(code, Device), CancellationToken.None))
                .Enrolment.ShouldNotBeNull();
            var created = await handler.Handle(
                new SetupOwnerCommand(Password, Device, code, enrolment.EnrolmentId, CodeAt(enrolment.Base32Secret, Start.UtcDateTime)),
                CancellationToken.None);
            created.Result.ShouldBe(SetupOwnerResult.Created);
            created.RecoveryCodes.ShouldNotBeNull().Count.ShouldBe(RecoveryCodeDefaults.Count);
            _repository.Owner.ShouldNotBeNull().HasTotp.ShouldBeTrue();
            File.Exists(file).ShouldBeFalse();
            (await state.Handle(new GetSessionStateQuery(false), CancellationToken.None)).SetupCodeRequired.ShouldBeFalse();
            (await handler.Handle(new SetupOwnerCommand(NewPassword, Device, code, UnknownEnrolment, AnyCode), CancellationToken.None))
                .Result.ShouldBe(SetupOwnerResult.AlreadyExists);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Test]
    public async Task In_the_local_mode_the_setup_needs_no_code_and_the_state_asks_for_none()
    {
        (await NewStateHandler().Handle(new GetSessionStateQuery(false), CancellationToken.None)).SetupCodeRequired.ShouldBeFalse();
        (await SetupAsync()).Result.ShouldBe(SetupOwnerResult.Created);
        File.Exists(LocalSetupCodePath).ShouldBeFalse();
    }

    [Test]
    public async Task A_login_before_the_setup_asks_for_the_setup_and_counts_and_logs_nothing()
    {
        var outcome = await LoginAsync(Password);

        outcome.Result.ShouldBe(OwnerLoginResult.SetupRequired);
        _throttle.Rows.ShouldBeEmpty();
        _events.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task The_right_password_opens_a_new_session_with_a_new_id_and_a_wrong_one_opens_none()
    {
        var first = (await SetupAsync()).SessionToken;

        (await LoginAsync(WrongPassword)).ShouldBe(new OwnerLoginOutcome(OwnerLoginResult.WrongPassword, null, null));
        _sessions.Rows.Count.ShouldBe(1);
        var signedIn = await LoginAsync(Password);

        signedIn.Result.ShouldBe(OwnerLoginResult.SignedIn);
        signedIn.SessionToken.ShouldNotBeNull();
        signedIn.SessionToken.ShouldNotBe(first);
        _sessions.Rows.Count.ShouldBe(2);
        _sessions.Rows[1].TokenHash.ShouldBe(OwnerSessionTokens.Hash(signedIn.SessionToken));
        signedIn.ToString().ShouldNotContain(signedIn.SessionToken);
    }

    [Test]
    public async Task After_five_wrong_passwords_from_one_address_even_the_right_one_is_locked_until_the_lockout_ends()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            (await LoginAsync(WrongPassword)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        }

        var locked = await LoginAsync(Password);
        locked.Result.ShouldBe(OwnerLoginResult.Locked);
        locked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));

        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));
        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _throttle.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task A_locked_address_does_not_lock_another_address()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            await LoginAsync(WrongPassword);
        }

        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.Locked);
        (await LoginAsync(Password, OtherDevice)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task A_locked_sign_in_never_reaches_the_password_check_and_is_neither_counted_nor_logged()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            await LoginAsync(WrongPassword);
        }

        var rowsBefore = _events.Rows.Count;
        var globalBefore = _throttle.Rows[AuthThrottleCounters.PasswordPathKey].Failures;
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.Locked);
        }

        _counting.VerifyCount.ShouldBe(AuthThrottleDefaults.AddressMaxFailures);
        _events.Rows.Count.ShouldBe(rowsBefore);
        _throttle.Rows[AuthThrottleCounters.PasswordPathKey].Failures.ShouldBe(globalBefore);
    }

    [Test]
    public async Task A_locked_password_change_never_reaches_the_password_check()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordChangeMaxFailures; attempt++)
        {
            await ChangeAsync(WrongPassword, NewPassword);
        }

        var locked = await ChangeAsync(Password, NewPassword);

        locked.Result.ShouldBe(ChangeOwnerPasswordResult.Locked);
        locked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes));
        _counting.VerifyCount.ShouldBe(AuthThrottleDefaults.PasswordChangeMaxFailures);
    }

    [Test]
    public async Task Wrong_current_passwords_lock_only_the_change_of_this_session_never_the_sign_in()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordChangeMaxFailures; attempt++)
        {
            await ChangeAsync(WrongPassword, NewPassword);
        }

        (await ChangeAsync(Password, NewPassword)).Result.ShouldBe(ChangeOwnerPasswordResult.Locked);
        (await ChangeAsync(Password, NewPassword, Guid.NewGuid())).Result.ShouldBe(ChangeOwnerPasswordResult.Changed);
        (await LoginAsync(NewPassword)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task A_password_way_locked_from_many_addresses_never_blocks_the_password_change_of_a_signed_in_session()
    {
        await SetupAsync();
        await LockPasswordPathAsync();

        (await LoginAsync(Password, OtherDevice)).Result.ShouldBe(OwnerLoginResult.Locked);
        (await ChangeAsync(Password, NewPassword)).Result.ShouldBe(ChangeOwnerPasswordResult.Changed);
    }

    [Test]
    public async Task In_the_internet_mode_the_password_way_locks_after_ten_failures_and_every_later_failure_locks_again_twice_as_long()
    {
        _mode = DeploymentMode.Internet;
        await SetupAsync();
        await EnableTotpAsync();
        await LockPasswordPathAsync();

        var first = await LoginAsync(Password, OtherDevice);
        first.Result.ShouldBe(OwnerLoginResult.Locked);
        first.RetryAfter.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        _events.Rows.Count(row => row.Kind == SignInEventKind.PasswordPathLocked).ShouldBe(1);

        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        (await LoginAsync(WrongPassword, OtherDevice)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        var second = await LoginAsync(Password, OtherDevice);
        second.Result.ShouldBe(OwnerLoginResult.Locked);
        second.RetryAfter.ShouldBe(TimeSpan.FromMinutes(2 * AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        _events.Rows.Count(row => row.Kind == SignInEventKind.PasswordPathLocked).ShouldBe(2);

        _time.Advance(TimeSpan.FromMinutes(2 * AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        (await LoginAsync(Password, OtherDevice)).Result.ShouldBe(OwnerLoginResult.SignedIn);
        (await LoginAsync(WrongPassword, OtherDevice)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await LoginAsync(Password, OtherDevice)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task In_the_local_mode_the_password_way_locks_for_the_fixed_time_and_never_escalates()
    {
        await SetupAsync();
        await LockPasswordPathAsync();

        var first = await LoginAsync(Password, OtherDevice);
        first.Result.ShouldBe(OwnerLoginResult.Locked);
        first.RetryAfter.ShouldBe(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));

        _time.Advance(TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));
        (await LoginAsync(WrongPassword, OtherDevice)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        (await LoginAsync(Password, OtherDevice)).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _events.Rows.Count(row => row.Kind == SignInEventKind.PasswordPathLocked).ShouldBe(1);
    }

    [Test]
    public async Task Setup_sign_in_and_password_change_write_the_closed_vocabulary_with_device_address_and_session()
    {
        await SetupAsync();
        (await LoginAsync(WrongPassword)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.SignedIn);
        var current = _sessions.Rows[1].Id;
        await ChangeAsync(WrongPassword, NewPassword, current);
        await ChangeAsync(Password, NewPassword, current);

        _events.Rows.Select(row => (row.Kind, row.Outcome)).ShouldBe(
        [
            (SignInEventKind.Setup, SignInEventOutcome.Succeeded),
            (SignInEventKind.SignIn, SignInEventOutcome.Failed),
            (SignInEventKind.SignIn, SignInEventOutcome.Succeeded),
            (SignInEventKind.PasswordChange, SignInEventOutcome.Failed),
            (SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded),
        ]);
        _events.Rows.ShouldAllBe(row => row.Method == OwnerAuthMethod.Password);
        _events.Rows.ShouldAllBe(row => row.Ip == Device.Ip && row.DevicePlatform == Device.Platform && row.DeviceBrowser == Device.Browser);
        _events.Rows.ShouldAllBe(row => row.OccurredUtc == Start.UtcDateTime);
        _events.Rows[0].SessionId.ShouldBe(_sessions.Rows[0].Id);
        _events.Rows[1].SessionId.ShouldBeNull();
        _events.Rows[2].SessionId.ShouldBe(current);
        _events.Rows[3].SessionId.ShouldBe(current);
        _events.Rows[4].SessionId.ShouldBe(current);
    }

    [Test]
    public async Task The_failure_that_locks_an_address_adds_exactly_one_lock_row()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.AddressMaxFailures; attempt++)
        {
            await LoginAsync(WrongPassword);
        }

        _events.Rows.Count(row => row.Kind == SignInEventKind.SignIn && row.Outcome == SignInEventOutcome.Failed)
            .ShouldBe(AuthThrottleDefaults.AddressMaxFailures);
        var locks = _events.Rows.Where(row => row.Kind == SignInEventKind.AddressLocked).ToList();
        locks.ShouldHaveSingleItem().Outcome.ShouldBe(SignInEventOutcome.Failed);
        locks[0].Ip.ShouldBe(Device.Ip);
        _events.Rows.ShouldNotContain(row => row.Kind == SignInEventKind.PasswordPathLocked);
    }

    [Test]
    public async Task A_wrong_setup_code_is_logged_as_a_failed_setup_without_a_method()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"distill-setup-log-{Guid.NewGuid():N}");
        try
        {
            var gate = new SetupCodeGate(true, Path.Combine(folder, SetupCodeRules.FileName), _time, new CapturingLogger<SetupCodeGate>(_logs));
            gate.Issue();
            var handler = new SetupOwnerCommandHandler(
                _repository, _hasher, _clock, gate, _pending, NewSecondFactor(), NewPasskeyRegistrar(), NewIssuer(), NewRecorder(), new CapturingLogger<SetupOwnerCommandHandler>(_logs));

            await handler.Handle(new SetupOwnerCommand(Password, Device, "AAAA-AAAA-AAAA-AAAA", UnknownEnrolment, AnyCode), CancellationToken.None);

            var row = _events.Rows.ShouldHaveSingleItem();
            row.Kind.ShouldBe(SignInEventKind.Setup);
            row.Outcome.ShouldBe(SignInEventOutcome.Failed);
            row.Method.ShouldBeNull();
            row.SessionId.ShouldBeNull();
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Test]
    public async Task A_failing_log_write_never_fails_the_sign_in_and_is_logged_by_exception_type_only()
    {
        await SetupAsync();
        _events.FailWrites = true;

        (await LoginAsync(WrongPassword)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.SignedIn);

        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains("unavailable in this test", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_hash_in_an_older_format_is_replaced_at_the_next_sign_in_and_the_sessions_stay()
    {
        await SetupAsync();
        _repository.Owner!.PasswordHash = OldFormatHash(Password);

        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.SignedIn);

        _repository.RehashCount.ShouldBe(1);
        _hasher.Verify(_repository.Owner.PasswordHash, Password).ShouldBe(OwnerPasswordCheck.Correct);
        _sessions.Rows.Count(row => row.IsActiveAt(Start.UtcDateTime)).ShouldBe(2);
    }

    [Test]
    public async Task A_rehash_never_overwrites_a_password_changed_meanwhile()
    {
        await SetupAsync();
        _repository.Owner!.PasswordHash = OldFormatHash(Password);
        _repository.BeforeRehash = () => _repository.Owner!.PasswordHash = _hasher.Hash(NewPassword);

        var outcome = await LoginAsync(Password);

        outcome.Result.ShouldBe(OwnerLoginResult.SignedIn);
        _hasher.Verify(_repository.Owner!.PasswordHash, NewPassword).ShouldBe(OwnerPasswordCheck.Correct);
        _hasher.Verify(_repository.Owner.PasswordHash, Password).ShouldBe(OwnerPasswordCheck.Wrong);
        _repository.RehashCount.ShouldBe(0);
    }

    [Test]
    public async Task A_sign_in_that_loses_the_race_against_a_password_change_opens_no_session_and_answers_wrong_password()
    {
        await SetupAsync();
        var changedMeanwhile = _hasher.Hash(NewPassword);
        _sessions.StoredPasswordHash = () => changedMeanwhile;

        var outcome = await LoginAsync(Password);

        outcome.Result.ShouldBe(OwnerLoginResult.WrongPassword);
        outcome.SessionToken.ShouldBeNull();
        _sessions.Rows.Count.ShouldBe(1);
        _throttle.Rows[AuthThrottleCounters.PasswordPathKey].Failures.ShouldBe(1);
        _throttle.Rows[AuthThrottleCounters.AddressKey(Device.Ip)].Failures.ShouldBe(1);
    }

    [Test]
    public async Task A_password_change_needs_the_current_password_and_ends_every_other_session_but_this_one()
    {
        await SetupAsync();
        await LoginAsync(Password);
        var current = _sessions.Rows[0].Id;

        (await ChangeAsync(WrongPassword, NewPassword, current)).Result.ShouldBe(ChangeOwnerPasswordResult.WrongPassword);
        _sessions.Rows.ShouldAllBe(row => row.RevokedUtc == null);

        var changed = await ChangeAsync(Password, NewPassword, current);

        changed.Result.ShouldBe(ChangeOwnerPasswordResult.Changed);
        _sessions.Rows.Single(row => row.Id == current).RevokedUtc.ShouldBeNull();
        _sessions.Rows.Single(row => row.Id != current).RevokedUtc.ShouldBe(_clock.UtcNow);
        _hasher.Verify(_repository.Owner!.PasswordHash, NewPassword).ShouldBe(OwnerPasswordCheck.Correct);
        _hasher.Verify(_repository.Owner.PasswordHash, Password).ShouldBe(OwnerPasswordCheck.Wrong);
        _repository.Owner.PasswordChangedUtc.ShouldBe(_clock.UtcNow);
    }

    [Test]
    public async Task No_password_appears_in_any_log_line()
    {
        await SetupAsync();
        await LoginAsync(WrongPassword);
        await LoginAsync(Password);
        await ChangeAsync(WrongPassword, NewPassword);
        await ChangeAsync(Password, NewPassword);

        var text = string.Join("\n", _logs.AllText);
        text.ShouldNotContain(Password);
        text.ShouldNotContain(WrongPassword);
        text.ShouldNotContain(NewPassword);
        _logs.Messages.ShouldNotBeEmpty();
    }

    private static string OldFormatHash(string password) =>
        new PasswordHasher<OwnerAccount>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2,
        })).HashPassword(new OwnerAccount(), password);

    private GetSessionStateQueryHandler NewStateHandler() =>
        new(_repository, _pictures, LocalSetupCode(), Options.Create(new DeploymentOptions { Mode = DeploymentMode.Local }));

    private SetupOwnerCommandHandler NewSetupHandler() =>
        new(_repository, _hasher, _clock, LocalSetupCode(), _pending, NewSecondFactor(), NewPasskeyRegistrar(), NewIssuer(), NewRecorder(), new CapturingLogger<SetupOwnerCommandHandler>(_logs));

    private SetupPasskeyRegistrar NewPasskeyRegistrar() =>
        new(new PasskeyCeremonyStore(_time, new EphemeralDataProtectionProvider()), new RefusingRelyingParty());

    private OwnerSecondFactor NewSecondFactor() => new(_protector, _hasher, _factors, new CapturingLogger<OwnerSecondFactor>(_logs));

    private StartSetupTotpEnrolmentCommandHandler NewSetupEnrolmentHandler(SetupCodeGate gate) =>
        new(_repository, gate, _pending, _clock, NewRecorder());

    private static string CodeAt(string base32Secret, DateTime utc)
    {
        Base32.TryDecode(base32Secret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(utc));
    }

    private SignInEventRecorder NewRecorder() => new(_events, _time, new CapturingLogger<SignInEventRecorder>(_logs));

    private OwnerSessionIssuer NewIssuer() => new(_sessions, _time);

    private SetupCodeGate LocalSetupCode() => new(false, LocalSetupCodePath, _time, new CapturingLogger<SetupCodeGate>(_logs));

    private Task<SetupOwnerOutcome> SetupAsync() => NewSetupHandler().Handle(new SetupOwnerCommand(Password, Device), CancellationToken.None);

    private const string TestTotpSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    private async Task EnableTotpAsync()
    {
        (await _factors.EnableTotpAsync(_protector.Protect(TestTotpSecret), 0, _time.GetUtcNow().UtcDateTime, [], Guid.Empty, CancellationToken.None))
            .ShouldBeTrue();
    }

    private string CurrentCode() => CodeAt(TestTotpSecret, _time.GetUtcNow().UtcDateTime);

    private Task<OwnerLoginOutcome> LoginAsync(string password, SignInDevice? device = null, string? totpCode = null, string? recoveryCode = null) =>
        new LoginOwnerCommandHandler(
                _repository,
                _counting,
                NewSecondFactor(),
                _factors,
                _throttle,
                _time,
                Options.Create(new DeploymentOptions { Mode = _mode }),
                NewIssuer(),
                NewRecorder(),
                new RecoveryRestrictionCancel(
                    new InMemoryPendingSecurityChangeRepository(_sessions), _time, NewRecorder(), new CapturingLogger<RecoveryRestrictionCancel>(_logs)),
                new CapturingLogger<LoginOwnerCommandHandler>(_logs))
            .Handle(
                new LoginOwnerCommand(
                    password,
                    device ?? Device,
                    null,
                    totpCode ?? (recoveryCode is null && _repository.Owner?.HasTotp == true ? CurrentCode() : null),
                    recoveryCode),
                CancellationToken.None);

    private async Task LockPasswordPathAsync()
    {
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            var device = new SignInDevice(DevicePlatform.Windows, DeviceBrowser.Edge, $"198.51.100.{attempt + 1}");
            (await LoginAsync(WrongPassword, device)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        }
    }

    private Task<ChangeOwnerPasswordOutcome> ChangeAsync(string current, string next, Guid? currentSession = null) =>
        new ChangeOwnerPasswordCommandHandler(
                _repository,
                _counting,
                _throttle,
                _clock,
                NewRecorder(),
                new RecoveryRestrictionGate(
                    new InMemoryPendingSecurityChangeRepository(_sessions), _time, NewRecorder(), new CapturingLogger<RecoveryRestrictionGate>(_logs)),
                new CapturingLogger<ChangeOwnerPasswordCommandHandler>(_logs))
            .Handle(new ChangeOwnerPasswordCommand(current, next, currentSession ?? Guid.Empty, Device, false), CancellationToken.None);
}
