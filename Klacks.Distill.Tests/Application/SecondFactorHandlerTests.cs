// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The second factor of delivery L4 on the handlers: sign-in with password and authenticator code (both always checked, one answer,
/// replay refused), sign-in with a recovery code (single use, hashed, its own counters: <c>rc:ip</c> and <c>pw:global</c> for every
/// attempt, <c>rc:global</c> only behind a right password; a success clears them, the authenticator way clears only its own), the internet mode never signs in on the password alone, the
/// set-up needs a confirming code, the step-up renews only the freshness and keeps the session id, removal only in the local mode, new
/// recovery codes make the old ones useless, and no code or secret ever reaches the log.
/// </summary>
[TestFixture]
public class SecondFactorHandlerTests
{
    private const string Password = "first-owner-password-9a7b";
    private const string WrongPassword = "not-the-owner-password-1c";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7");
    private static readonly SignInDevice OtherDevice = new(DevicePlatform.Linux, DeviceBrowser.Firefox, "192.0.2.80");

    private InMemoryOwnerAccountRepository _owners = null!;
    private InMemoryOwnerSessionRepository _sessions = null!;
    private InMemoryOwnerSecondFactorRepository _factors = null!;
    private InMemoryAuthThrottleRepository _throttle = null!;
    private InMemorySignInEventRepository _events = null!;
    private InMemoryPendingTotpEnrolmentStore _pending = null!;
    private InMemoryPendingSecurityChangeRepository _changes = null!;
    private AspNetOwnerPasswordHasher _hasher = null!;
    private DataProtectionSecretProtector _protector = null!;
    private AdjustableTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private DeploymentMode _mode;
    private string _secret = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _sessions = new InMemoryOwnerSessionRepository();
        _owners = new InMemoryOwnerAccountRepository(_sessions);
        _sessions.StoredPasswordHash = () => _owners.Owner?.PasswordHash;
        _factors = new InMemoryOwnerSecondFactorRepository(_owners, _sessions);
        _throttle = new InMemoryAuthThrottleRepository();
        _events = new InMemorySignInEventRepository();
        _time = new AdjustableTimeProvider(Start);
        _pending = new InMemoryPendingTotpEnrolmentStore(_time);
        _changes = new InMemoryPendingSecurityChangeRepository(_sessions);
        _hasher = new AspNetOwnerPasswordHasher();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
        _mode = DeploymentMode.Local;
        _owners.Owner = new OwnerAccount
        {
            Id = SingleRowIds.OwnerAccount,
            PasswordHash = _hasher.Hash(Password),
            CreatedUtc = Start.UtcDateTime,
            PasswordChangedUtc = Start.UtcDateTime,
        };
    }

    [Test]
    public async Task Password_and_authenticator_code_sign_in_and_the_same_code_is_refused_a_second_time()
    {
        var codes = await EnrolAsync();
        var code = CurrentCode();

        var first = await LoginAsync(Password, code);
        var replay = await LoginAsync(Password, code);

        first.Result.ShouldBe(OwnerLoginResult.SignedIn);
        _sessions.Rows.ShouldContain(row => row.AuthMethod == OwnerAuthMethod.PasswordTotp);
        replay.Result.ShouldBe(OwnerLoginResult.WrongPassword);
        _events.Rows.ShouldContain(row => row.Kind == SignInEventKind.SecondFactorRefused && row.Method == OwnerAuthMethod.PasswordTotp);
        codes.Count.ShouldBe(RecoveryCodeDefaults.Count);
    }

    [Test]
    public async Task A_wrong_password_with_a_right_code_and_a_right_password_with_a_wrong_code_get_the_same_answer()
    {
        await EnrolAsync();
        var code = CurrentCode();

        var wrongPassword = await LoginAsync(WrongPassword, code);
        var wrongCode = await LoginAsync(Password, OtherCode(code));
        var right = await LoginAsync(Password, code);

        wrongPassword.ShouldBe(wrongCode);
        wrongPassword.Result.ShouldBe(OwnerLoginResult.WrongPassword);
        right.Result.ShouldBe(OwnerLoginResult.SignedIn);
        _events.Rows.Select(row => row.Kind).ShouldBe(
            [SignInEventKind.TotpEnabled, SignInEventKind.SignIn, SignInEventKind.SecondFactorRefused, SignInEventKind.SignIn]);
    }

    [Test]
    public async Task With_an_authenticator_a_sign_in_without_a_code_is_refused_before_anything_is_counted()
    {
        await EnrolAsync();

        (await LoginAsync(Password, null)).Result.ShouldBe(OwnerLoginResult.SecondFactorMissing);
        _throttle.Rows.ShouldBeEmpty();
        _events.Rows.ShouldNotContain(row => row.Kind == SignInEventKind.SignIn);
    }

    [Test]
    public async Task The_internet_mode_never_signs_in_on_the_password_alone()
    {
        _mode = DeploymentMode.Internet;

        (await LoginAsync(Password, null)).Result.ShouldBe(OwnerLoginResult.SecondFactorMissing);
        (await LoginAsync(Password, "123456")).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        (await LoginAsync(Password, null, "ABCDE-FGH23")).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        _sessions.Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task The_local_mode_without_an_authenticator_signs_in_on_the_password_and_ignores_a_code()
    {
        (await LoginAsync(Password, "123456")).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _sessions.Rows.ShouldHaveSingleItem().AuthMethod.ShouldBe(OwnerAuthMethod.Password);
    }

    [Test]
    public async Task A_secret_the_key_ring_cannot_open_refuses_the_sign_in_like_a_wrong_code()
    {
        await EnrolAsync();
        _owners.Owner!.ProtectedTotpSecret = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider()).Protect(_secret);

        (await LoginAsync(Password, CurrentCode())).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        _logs.Messages.ShouldContain(message => message.Contains("could not be opened", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_recovery_code_signs_in_once_and_is_stored_only_as_a_hash()
    {
        var codes = await EnrolAsync();

        var first = await LoginAsync(Password, null, codes[0]);
        var again = await LoginAsync(Password, null, codes[0].ToLowerInvariant());

        first.Result.ShouldBe(OwnerLoginResult.SignedIn);
        _sessions.Rows.ShouldContain(row => row.AuthMethod == OwnerAuthMethod.PasswordRecoveryCode);
        again.Result.ShouldBe(OwnerLoginResult.WrongPassword);
        _owners.RecoveryCodes.Count(row => row.UsedUtc is not null).ShouldBe(1);
        foreach (var row in _owners.RecoveryCodes)
        {
            foreach (var code in codes)
            {
                row.CodeHash.ShouldNotContain(code);
                row.CodeHash.ShouldNotContain(RecoveryCodes.Normalize(code)!);
            }
        }
    }

    [Test]
    public async Task A_wrong_password_on_the_recovery_way_counts_on_its_address_counter_and_on_the_whole_password_way()
    {
        var codes = await EnrolAsync();

        await LoginAsync(WrongPassword, null, codes[0]);

        _throttle.Rows.Keys.Order(StringComparer.Ordinal).ShouldBe(
            new[]
            {
                AuthThrottleCounters.PasswordPathKey, AuthThrottleCounters.RecoveryPathShadowKey,
                AuthThrottleCounters.AddressKey(Device.Ip, AuthThrottleCounters.RecoveryAddressKeyPrefix),
            }.Order(StringComparer.Ordinal));
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.RecoveryPathKey);
    }

    [Test]
    public async Task On_the_recovery_way_a_refused_attempt_does_the_same_work_with_a_wrong_and_with_a_right_password()
    {
        await EnrolAsync();
        await LoginAsync(WrongPassword, null, "22222-22222");
        await LoginAsync(Password, null, "22222-22222");
        var wrongPassword = await RefusedRecoveryWorkAsync(WrongPassword);
        var rightPassword = await RefusedRecoveryWorkAsync(Password);

        wrongPassword.Reservations.ShouldBe([(2, 0, true), (1, 1, true)]);
        rightPassword.Reservations.ShouldBe(wrongPassword.Reservations);
        wrongPassword.LogRows.ShouldBe(1);
        rightPassword.LogRows.ShouldBe(1);
        _throttle.Rows[AuthThrottleCounters.RecoveryPathShadowKey].Failures.ShouldBe(2);
        _throttle.Rows[AuthThrottleCounters.RecoveryPathKey].Failures.ShouldBe(2);
    }

    [Test]
    public async Task While_the_recovery_way_is_locked_a_refused_attempt_does_the_same_work_with_a_wrong_and_with_a_right_password()
    {
        var codes = await EnrolAsync();
        _throttle.Rows[AuthThrottleCounters.RecoveryPathKey] = new AuthThrottleEntry
        {
            Key = AuthThrottleCounters.RecoveryPathKey,
            Failures = AuthThrottleDefaults.RecoveryPathMaxFailures,
            WindowStartUtc = _time.GetUtcNow().UtcDateTime,
            LockedUntilUtc = _time.GetUtcNow().UtcDateTime.AddHours(AuthThrottleDefaults.RecoveryPathLockHours),
        };

        var wrongPassword = await RefusedRecoveryWorkAsync(WrongPassword, codes[0]);
        var rightPassword = await RefusedRecoveryWorkAsync(Password, codes[0]);

        wrongPassword.Reservations.ShouldBe([(2, 0, true), (1, 1, false)]);
        rightPassword.Reservations.ShouldBe(wrongPassword.Reservations);
        wrongPassword.LogRows.ShouldBe(1);
        rightPassword.LogRows.ShouldBe(1);
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.RecoveryPathShadowKey);
        _throttle.Rows[AuthThrottleCounters.RecoveryPathKey].Failures.ShouldBe(AuthThrottleDefaults.RecoveryPathMaxFailures);
        _owners.RecoveryCodes.ShouldAllBe(code => code.UsedUtc == null);
        _events.Rows[^1].Kind.ShouldBe(SignInEventKind.SecondFactorRefused);
        _events.Rows[^2].Kind.ShouldBe(SignInEventKind.SignIn);
    }

    [Test]
    public async Task Wrong_passwords_on_the_recovery_way_never_lock_the_recovery_way_or_its_shadow()
    {
        var codes = await EnrolAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.RecoveryPathMaxFailures * 3; attempt++)
        {
            await LoginAsync(WrongPassword, null, codes[0], new SignInDevice(DevicePlatform.Windows, DeviceBrowser.Edge, $"198.51.100.{attempt + 1}"));
            _throttle.Rows.Remove(AuthThrottleCounters.PasswordPathKey);
        }

        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.RecoveryPathKey);
        _throttle.Rows[AuthThrottleCounters.RecoveryPathShadowKey].LockedUntilUtc.ShouldBeNull();
        _events.Rows.ShouldNotContain(row => row.Kind == SignInEventKind.RecoveryPathLocked);
        (await LoginAsync(Password, null, codes[0], OtherDevice)).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.RecoveryPathShadowKey);
    }

    [Test]
    public async Task A_right_password_with_a_wrong_recovery_code_counts_on_the_address_and_both_whole_ways()
    {
        await EnrolAsync();

        (await LoginAsync(Password, null, "22222-22222")).Result.ShouldBe(OwnerLoginResult.WrongPassword);

        _throttle.Rows.Keys.Order(StringComparer.Ordinal).ShouldBe(
            new[]
            {
                AuthThrottleCounters.PasswordPathKey, AuthThrottleCounters.RecoveryPathKey,
                AuthThrottleCounters.AddressKey(Device.Ip, AuthThrottleCounters.RecoveryAddressKeyPrefix),
            }.Order(StringComparer.Ordinal));
        _throttle.Rows[AuthThrottleCounters.PasswordPathKey].Failures.ShouldBe(1);
        _events.Rows.ShouldContain(row => row.Kind == SignInEventKind.SecondFactorRefused && row.Method == OwnerAuthMethod.PasswordRecoveryCode);
    }

    [Test]
    public async Task Wrong_passwords_on_the_recovery_way_alone_lock_the_whole_password_way_and_then_the_recovery_way_before_any_check()
    {
        var codes = await EnrolAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.PasswordPathMaxFailures; attempt++)
        {
            var flooder = new SignInDevice(DevicePlatform.Windows, DeviceBrowser.Edge, $"198.51.100.{attempt + 1}");
            await LoginAsync(WrongPassword, null, codes[1], flooder);
        }

        _events.Rows.Count(row => row.Kind == SignInEventKind.PasswordPathLocked).ShouldBe(1);
        (await LoginAsync(Password, CurrentCode(), device: OtherDevice)).Result.ShouldBe(OwnerLoginResult.Locked);
        var right = await LoginAsync(Password, null, codes[0], OtherDevice);
        var wrong = await LoginAsync(WrongPassword, null, codes[0], OtherDevice);
        right.Result.ShouldBe(OwnerLoginResult.Locked);
        wrong.ShouldBe(right);
        _owners.RecoveryCodes.ShouldAllBe(code => code.UsedUtc == null);
    }

    [Test]
    public async Task While_the_recovery_way_is_locked_a_right_and_a_wrong_password_get_the_same_answer()
    {
        var codes = await EnrolAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.RecoveryPathMaxFailures; attempt++)
        {
            var device = new SignInDevice(DevicePlatform.Windows, DeviceBrowser.Edge, $"198.51.100.{attempt + 1}");
            await LoginAsync(Password, null, "22222-22222", device);
        }

        var right = await LoginAsync(Password, null, codes[0], OtherDevice);
        var wrong = await LoginAsync(WrongPassword, null, codes[0], new SignInDevice(DevicePlatform.Linux, DeviceBrowser.Firefox, "192.0.2.81"));

        right.Result.ShouldBe(OwnerLoginResult.Locked);
        wrong.ShouldBe(right);
        _owners.RecoveryCodes.Count(code => code.UsedUtc is not null).ShouldBe(0);
    }

    [Test]
    public async Task Wrong_codes_behind_the_right_password_lock_the_whole_recovery_way_and_count_on_the_password_way_like_any_attempt()
    {
        var codes = await EnrolAsync();
        for (var attempt = 0; attempt < AuthThrottleDefaults.RecoveryPathMaxFailures; attempt++)
        {
            var device = new SignInDevice(DevicePlatform.Windows, DeviceBrowser.Edge, $"198.51.100.{attempt + 1}");
            await LoginAsync(Password, null, "22222-22222", device);
        }

        var locked = await LoginAsync(Password, null, codes[0], OtherDevice);
        locked.Result.ShouldBe(OwnerLoginResult.Locked);
        _throttle.Rows[AuthThrottleCounters.RecoveryPathKey].LockedUntilUtc
            .ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(AuthThrottleDefaults.RecoveryPathLockHours));
        _events.Rows.Count(row => row.Kind == SignInEventKind.RecoveryPathLocked).ShouldBe(1);
        _events.Rows.Count(row => row.Kind == SignInEventKind.PasswordPathLocked).ShouldBe(1);
        _owners.RecoveryCodes.Count(code => code.UsedUtc is not null).ShouldBe(0);
    }

    [Test]
    public async Task A_recovery_sign_in_clears_its_counters_and_the_password_way_and_the_authenticator_only_its_own()
    {
        var codes = await EnrolAsync();
        await LoginAsync(WrongPassword, CurrentCode());
        await LoginAsync(Password, null, "22222-22222");

        (await LoginAsync(Password, null, codes[0])).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.PasswordPathKey);
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.RecoveryPathKey);

        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        await LoginAsync(Password, null, "22222-22222");
        (await LoginAsync(Password, CurrentCode())).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _throttle.Rows.Keys.ShouldNotContain(AuthThrottleCounters.PasswordPathKey);
        _throttle.Rows.Keys.ShouldContain(AuthThrottleCounters.RecoveryPathKey);
    }

    [Test]
    public async Task New_recovery_codes_make_every_earlier_one_useless()
    {
        var old = await EnrolAsync();

        var renewed = await RenewAsync(Guid.NewGuid(), CurrentCode());


        renewed.Result.ShouldBe(SecondFactorResult.Done);
        var fresh = renewed.RecoveryCodes.ShouldNotBeNull();
        fresh.ShouldNotContain(old[0]);
        (await LoginAsync(Password, null, old[0])).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        (await LoginAsync(Password, null, fresh[0])).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _events.Rows.ShouldContain(row => row.Kind == SignInEventKind.RecoveryCodesRenewed);
    }

    [Test]
    public async Task New_recovery_codes_need_a_current_code_except_in_a_session_opened_with_a_recovery_code_which_waits_instead()
    {
        var session = AddSession();
        var old = await EnrolAsync(session.Id);
        var current = CurrentCode();

        (await RenewAsync(session.Id, null)).Result.ShouldBe(SecondFactorResult.CodeMissing);
        (await RenewAsync(session.Id, OtherCode(current))).Result.ShouldBe(SecondFactorResult.Refused);
        _owners.RecoveryCodes.Count(code => code.UsedUtc is null).ShouldBe(old.Count);
        (await RenewAsync(session.Id, current)).Result.ShouldBe(SecondFactorResult.Done);
        (await RenewAsync(session.Id, current)).Result.ShouldBe(SecondFactorResult.Refused);

        var announced = await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode);
        announced.Result.ShouldBe(SecondFactorResult.Announced);
        announced.EffectiveUtc.ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(RecoveryRestrictionDefaults.WaitHours));
        (await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
        _events.Rows.Count(row => row.Kind == SignInEventKind.RecoveryCodesRenewed && row.Outcome == SignInEventOutcome.Announced).ShouldBe(1);

        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours));
        (await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Done);
        (await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
    }

    [Test]
    public async Task A_session_that_ended_meanwhile_announces_nothing()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);
        session.RevokedUtc = _time.GetUtcNow().UtcDateTime;

        (await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);

        _changes.Rows.ShouldBeEmpty();
        _events.Rows.ShouldNotContain(row => row.Outcome == SignInEventOutcome.Announced);
    }

    [Test]
    public async Task A_released_announcement_expires_after_its_validity_and_is_announced_anew()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);

        (await RenewAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours + RecoveryRestrictionDefaults.ValidityHours));
        var later = AddSession();

        var again = await RenewAsync(later.Id, null, OwnerAuthMethod.PasswordRecoveryCode);
        again.Result.ShouldBe(SecondFactorResult.Announced);
        again.EffectiveUtc.ShouldBe(_time.GetUtcNow().UtcDateTime.AddHours(RecoveryRestrictionDefaults.WaitHours));
        _events.Rows.Count(row => row.Outcome == SignInEventOutcome.Announced).ShouldBe(2);
    }

    [Test]
    public async Task A_sign_in_with_the_authenticator_cancels_the_recovery_way_and_a_recovery_sign_in_does_not()
    {
        var session = AddSession();
        var codes = await EnrolAsync(session.Id);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

        (await LoginAsync(Password, null, codes[0])).Result.ShouldBe(OwnerLoginResult.SignedIn);
        var restricted = _sessions.Rows.Last();
        restricted.RecoveryRestricted.ShouldBeTrue();
        (await RenewAsync(restricted.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
        (await LoginAsync(Password, null, codes[1])).Result.ShouldBe(OwnerLoginResult.SignedIn);
        _changes.Rows.Count.ShouldBe(1);
        restricted.RevokedUtc.ShouldBeNull();

        (await LoginAsync(Password, CurrentCode())).Result.ShouldBe(OwnerLoginResult.SignedIn);

        _sessions.Rows.Last().RecoveryRestricted.ShouldBeFalse();
        _changes.Rows.ShouldBeEmpty();
        _sessions.Rows.Where(row => row.RecoveryRestricted).ShouldAllBe(row => row.RevokedUtc != null);
        _events.Rows.Count(row => row.Kind == SignInEventKind.PendingChangesCancelled).ShouldBe(1);
    }

    [Test]
    public async Task A_recovery_code_session_loses_its_exemption_once_it_set_up_a_new_authenticator()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);
        session.AuthMethod = OwnerAuthMethod.PasswordRecoveryCode;

        (await StartEnrolmentAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours));
        var secret = (await StartEnrolmentAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Enrolment!.Base32Secret;
        (await ConfirmAsync(session.Id, CodeAt(secret, _time.GetUtcNow().UtcDateTime), restricted: true)).Result.ShouldBe(SecondFactorResult.Done);
        _changes.Rows.ShouldBeEmpty();

        session.AuthMethod.ShouldBe(OwnerAuthMethod.PasswordTotp);
    }

    [Test]
    public async Task The_set_up_becomes_active_only_with_a_right_code_and_ends_after_too_many_wrong_ones()
    {
        var session = AddSession();
        var started = await StartEnrolmentAsync(session.Id);
        var secret = started.Enrolment.ShouldNotBeNull().Base32Secret;
        var right = CodeAt(secret, _time.GetUtcNow().UtcDateTime);

        (await ConfirmAsync(session.Id, OtherCode(right))).Result.ShouldBe(SecondFactorResult.Refused);
        _owners.Owner!.HasTotp.ShouldBeFalse();
        for (var attempt = 1; attempt < TotpDefaults.PendingEnrolmentMaxAttempts; attempt++)
        {
            await ConfirmAsync(session.Id, OtherCode(right));
        }

        (await ConfirmAsync(session.Id, right)).Result.ShouldBe(SecondFactorResult.NoPendingEnrolment);
        _owners.Owner.HasTotp.ShouldBeFalse();
    }

    [Test]
    public async Task A_set_up_expires_and_belongs_to_its_session_only()
    {
        var session = AddSession();
        var other = AddSession();
        var secret = (await StartEnrolmentAsync(session.Id)).Enrolment!.Base32Secret;

        (await ConfirmAsync(other.Id, CodeAt(secret, _time.GetUtcNow().UtcDateTime))).Result.ShouldBe(SecondFactorResult.NoPendingEnrolment);
        _time.Advance(TimeSpan.FromMinutes(TotpDefaults.PendingEnrolmentMinutes));
        (await ConfirmAsync(session.Id, CodeAt(secret, _time.GetUtcNow().UtcDateTime))).Result.ShouldBe(SecondFactorResult.NoPendingEnrolment);
        _owners.Owner!.HasTotp.ShouldBeFalse();
    }

    [Test]
    public async Task Confirming_stores_the_secret_encrypted_keeps_this_session_and_revokes_the_others()
    {
        var session = AddSession();
        var other = AddSession();

        var codes = await EnrolAsync(session.Id);

        var owner = _owners.Owner!;
        owner.HasTotp.ShouldBeTrue();
        owner.ProtectedTotpSecret.ShouldNotBeNull().ShouldNotContain(_secret);
        _protector.Unprotect(owner.ProtectedTotpSecret!).ShouldBe(_secret);
        _sessions.Rows.Single(row => row.Id == session.Id).RevokedUtc.ShouldBeNull();
        _sessions.Rows.Single(row => row.Id == other.Id).RevokedUtc.ShouldNotBeNull();
        _owners.RecoveryCodes.Count.ShouldBe(codes.Count);
        var confirmingCode = CodeAt(_secret, _time.GetUtcNow().UtcDateTime.AddSeconds(-TotpDefaults.StepSeconds));
        (await LoginAsync(Password, confirmingCode)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
    }

    [Test]
    public async Task Replacing_the_authenticator_needs_a_current_code_of_it_used_once_and_locks_after_five_wrong_ones()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);
        var current = CurrentCode();

        (await StartEnrolmentAsync(session.Id)).Result.ShouldBe(SecondFactorResult.CodeMissing);
        (await StartEnrolmentAsync(session.Id, OtherCode(current))).Result.ShouldBe(SecondFactorResult.Refused);
        (await StartEnrolmentAsync(session.Id, current)).Result.ShouldBe(SecondFactorResult.Done);
        (await StartEnrolmentAsync(session.Id, current)).Result.ShouldBe(SecondFactorResult.Refused);
        _events.Rows.Count(row => row.Kind == SignInEventKind.TotpEnabled && row.Outcome == SignInEventOutcome.Failed).ShouldBe(2);

        for (var attempt = 1; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            await StartEnrolmentAsync(session.Id, OtherCode(current));
        }

        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        (await StartEnrolmentAsync(session.Id, CurrentCode())).Result.ShouldBe(SecondFactorResult.Locked);
    }

    [Test]
    public async Task A_session_opened_with_a_recovery_code_replaces_the_authenticator_without_a_code_but_only_after_the_wait()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);

        (await StartEnrolmentAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Announced);
        _time.Advance(TimeSpan.FromHours(RecoveryRestrictionDefaults.WaitHours));
        (await StartEnrolmentAsync(session.Id, null, OwnerAuthMethod.PasswordRecoveryCode)).Result.ShouldBe(SecondFactorResult.Done);
        _changes.Rows.Count.ShouldBe(1);
        (await StartEnrolmentAsync(session.Id)).Result.ShouldBe(SecondFactorResult.CodeMissing);
    }

    [Test]
    public async Task Parallel_confirmations_never_check_more_codes_than_the_limit()
    {
        var session = AddSession();
        var secret = (await StartEnrolmentAsync(session.Id)).Enrolment!.Base32Secret;
        var right = CodeAt(secret, _time.GetUtcNow().UtcDateTime);

        var now = _time.GetUtcNow().UtcDateTime;
        var key = PendingTotpEnrolmentKeys.ForSession(session.Id);

        var reserved = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => Task.Run(() => _pending.ReserveAttempt(key, now))));

        reserved.Count(enrolment => enrolment is not null).ShouldBe(TotpDefaults.PendingEnrolmentMaxAttempts);
        (await ConfirmAsync(session.Id, right)).Result.ShouldBe(SecondFactorResult.NoPendingEnrolment);
    }

    [Test]
    public async Task The_step_up_renews_only_the_freshness_and_keeps_the_session_id()
    {
        await EnrolAsync();
        var session = AddSession();
        var before = (session.Id, session.TokenHash, session.CreatedUtc, session.IdleExpiresUtc, session.AbsoluteExpiresUtc);
        _time.Advance(TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes + 1));

        var outcome = await StepUpAsync(session.Id, Password, CurrentCode());

        outcome.Result.ShouldBe(SecondFactorResult.Done);
        var row = _sessions.Rows.Single(candidate => candidate.Id == session.Id);
        row.AuthenticatedUtc.ShouldBe(_time.GetUtcNow().UtcDateTime);
        (row.Id, row.TokenHash, row.CreatedUtc, row.IdleExpiresUtc, row.AbsoluteExpiresUtc).ShouldBe(before);
        _events.Rows.ShouldContain(entry => entry.Kind == SignInEventKind.StepUp && entry.Outcome == SignInEventOutcome.Succeeded);
    }

    [Test]
    public async Task The_step_up_needs_the_code_refuses_wrong_ones_and_locks_after_five()
    {
        await EnrolAsync();
        var session = AddSession();
        var authenticated = session.AuthenticatedUtc;
        var code = CurrentCode();

        (await StepUpAsync(session.Id, Password, null)).Result.ShouldBe(SecondFactorResult.CodeMissing);
        for (var attempt = 0; attempt < AuthThrottleDefaults.StepUpMaxFailures; attempt++)
        {
            (await StepUpAsync(session.Id, Password, OtherCode(code))).Result.ShouldBe(SecondFactorResult.Refused);
        }

        var locked = await StepUpAsync(session.Id, Password, code);
        locked.Result.ShouldBe(SecondFactorResult.Locked);
        _sessions.Rows.Single(row => row.Id == session.Id).AuthenticatedUtc.ShouldBe(authenticated);
        _events.Rows.Count(row => row.Kind == SignInEventKind.StepUpLocked).ShouldBe(1);
        (await LoginAsync(Password, code)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task Removing_the_authenticator_works_in_the_local_mode_only()
    {
        var session = AddSession();
        await EnrolAsync(session.Id);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));

        _mode = DeploymentMode.Internet;
        (await DisableAsync(session.Id, CurrentCode())).Result.ShouldBe(SecondFactorResult.NotPossible);
        _mode = DeploymentMode.Local;
        (await DisableAsync(session.Id, OtherCode(CurrentCode()))).Result.ShouldBe(SecondFactorResult.Refused);
        (await DisableAsync(session.Id, CurrentCode())).Result.ShouldBe(SecondFactorResult.Done);

        _owners.Owner!.HasTotp.ShouldBeFalse();
        _owners.RecoveryCodes.ShouldBeEmpty();
        (await LoginAsync(Password, null)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task No_code_secret_or_recovery_code_is_ever_logged()
    {
        var session = AddSession();
        var codes = await EnrolAsync(session.Id);
        var code = CurrentCode();
        await LoginAsync(Password, code);
        await LoginAsync(Password, null, codes[0]);
        await LoginAsync(WrongPassword, null, codes[1]);
        await StepUpAsync(session.Id, Password, OtherCode(code));

        var text = string.Join("\n", _logs.AllText);
        _logs.Messages.ShouldNotBeEmpty();
        text.ShouldNotContain(_secret);
        text.ShouldNotContain(code);
        text.ShouldNotContain(Password);
        foreach (var recovery in codes)
        {
            text.ShouldNotContain(recovery);
            text.ShouldNotContain(RecoveryCodes.Normalize(recovery)!);
        }
    }

    private async Task<IReadOnlyList<string>> EnrolAsync(Guid? sessionId = null)
    {
        var id = sessionId ?? AddSession().Id;
        var started = await StartEnrolmentAsync(id);
        _secret = started.Enrolment.ShouldNotBeNull().Base32Secret;
        var confirmed = await ConfirmAsync(id, CurrentCode());
        confirmed.Result.ShouldBe(SecondFactorResult.Done);
        _time.Advance(TimeSpan.FromSeconds(TotpDefaults.StepSeconds));
        return confirmed.RecoveryCodes.ShouldNotBeNull();
    }

    private OwnerSession AddSession()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            TokenHash = OwnerSessionTokens.New().Hash,
            AuthMethod = OwnerAuthMethod.Password,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = now,
            IdleExpiresUtc = now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = now.AddDays(OwnerSessionDefaults.AbsoluteDays),
        };
        _sessions.Rows.Add(session);
        return session;
    }

    private string CurrentCode() => CodeAt(_secret, _time.GetUtcNow().UtcDateTime);

    private static string CodeAt(string base32Secret, DateTime utc)
    {
        Base32.TryDecode(base32Secret, out var secret).ShouldBeTrue();
        return Totp.Code(secret, Totp.StepAt(utc));
    }

    private static string OtherCode(string code) => code == "000000" ? "000001" : "000000";

    private OwnerSecondFactor NewSecondFactor() => new(_protector, _hasher, _factors, new CapturingLogger<OwnerSecondFactor>(_logs));

    private StepUpCodeCheck NewCheck() => new(NewSecondFactor(), _factors, _throttle, NewRecorder(), new CapturingLogger<StepUpCodeCheck>(_logs));

    private Task<SecondFactorOutcome> RenewAsync(
        Guid sessionId, string? currentCode, OwnerAuthMethod sessionAuthMethod = OwnerAuthMethod.Password) =>
        new RenewRecoveryCodesCommandHandler(
                _owners,
                NewCheck(),
                NewSecondFactor(),
                _factors,
                _time,
                NewRecorder(),
                NewGate(),
                Deployment(),
                new CapturingLogger<RenewRecoveryCodesCommandHandler>(_logs))
            .Handle(
                new RenewRecoveryCodesCommand(sessionId, sessionAuthMethod, currentCode, Device, IsRestricted(sessionAuthMethod)),
                CancellationToken.None);

    private SignInEventRecorder NewRecorder() => new(_events, _time, new CapturingLogger<SignInEventRecorder>(_logs));

    private RecoveryRestrictionGate NewGate() => new(_changes, _time, NewRecorder(), new CapturingLogger<RecoveryRestrictionGate>(_logs));

    private RecoveryRestrictionCancel NewCancel() => new(_changes, _time, NewRecorder(), new CapturingLogger<RecoveryRestrictionCancel>(_logs));

    private static bool IsRestricted(OwnerAuthMethod sessionAuthMethod) => sessionAuthMethod == OwnerAuthMethod.PasswordRecoveryCode;

    private IOptions<DeploymentOptions> Deployment() => Options.Create(new DeploymentOptions { Mode = _mode });

    private async Task<(IReadOnlyList<(int Counted, int CheckedOnly, bool Wrote)> Reservations, int LogRows)> RefusedRecoveryWorkAsync(
        string password, string recoveryCode = "22222-22222")
    {
        _throttle.Rows.Remove(AuthThrottleCounters.PasswordPathKey);
        _throttle.Rows.Remove(AuthThrottleCounters.AddressKey(Device.Ip, AuthThrottleCounters.RecoveryAddressKeyPrefix));
        _throttle.Reservations.Clear();
        var logRows = _events.Rows.Count;

        (await LoginAsync(password, null, recoveryCode)).Result.ShouldBe(OwnerLoginResult.WrongPassword);

        return (_throttle.Reservations.ToList(), _events.Rows.Count - logRows);
    }

    private Task<OwnerLoginOutcome> LoginAsync(string password, string? totpCode, string? recoveryCode = null, SignInDevice? device = null) =>
        new LoginOwnerCommandHandler(
                _owners,
                _hasher,
                NewSecondFactor(),
                _factors,
                _throttle,
                _time,
                Deployment(),
                new OwnerSessionIssuer(_sessions, _time),
                NewRecorder(),
                NewCancel(),
                new CapturingLogger<LoginOwnerCommandHandler>(_logs))
            .Handle(new LoginOwnerCommand(password, device ?? Device, null, totpCode, recoveryCode), CancellationToken.None);

    private Task<SecondFactorOutcome> StartEnrolmentAsync(
        Guid sessionId, string? currentCode = null, OwnerAuthMethod sessionAuthMethod = OwnerAuthMethod.Password) =>
        new StartTotpEnrolmentCommandHandler(_owners, _pending, NewCheck(), _time, NewGate())
            .Handle(
                new StartTotpEnrolmentCommand(sessionId, sessionAuthMethod, currentCode, Device, IsRestricted(sessionAuthMethod)),
                CancellationToken.None);

    private Task<SecondFactorOutcome> ConfirmAsync(Guid sessionId, string code, bool restricted = false) =>
        new ConfirmTotpEnrolmentCommandHandler(
                _pending,
                NewSecondFactor(),
                _factors,
                _time,
                NewRecorder(),
                NewGate(),
                new CapturingLogger<ConfirmTotpEnrolmentCommandHandler>(_logs))
            .Handle(new ConfirmTotpEnrolmentCommand(code, sessionId, Device, restricted), CancellationToken.None);

    private Task<SecondFactorOutcome> StepUpAsync(Guid sessionId, string password, string? code) =>
        new StepUpOwnerCommandHandler(
                _owners,
                _hasher,
                NewCheck(),
                _sessions,
                _time,
                Deployment(),
                NewRecorder(),
                new CapturingLogger<StepUpOwnerCommandHandler>(_logs))
            .Handle(new StepUpOwnerCommand(password, code, sessionId, Device), CancellationToken.None);

    private Task<SecondFactorOutcome> DisableAsync(Guid sessionId, string code) =>
        new DisableTotpCommandHandler(
                _owners,
                NewCheck(),
                _factors,
                _time,
                Deployment(),
                NewRecorder(),
                NewGate(),
                new CapturingLogger<DisableTotpCommandHandler>(_logs))
            .Handle(new DisableTotpCommand(code, sessionId, Device, false), CancellationToken.None);
}
