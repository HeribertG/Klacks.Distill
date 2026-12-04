// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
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

    private static readonly DateTimeOffset Start = new(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
    private static readonly SignInDevice Device = new(DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7");
    private static readonly DateTime PictureSaved = new DateTime(2026, 11, 29, 10, 15, 30, DateTimeKind.Utc).AddTicks(1_234_560);

    private InMemoryOwnerAccountRepository _repository = null!;
    private InMemoryOwnerSessionRepository _sessions = null!;
    private InMemoryProfilePictureRepository _pictures = null!;
    private AspNetOwnerPasswordHasher _hasher = null!;
    private CountingOwnerPasswordHasher _counting = null!;
    private AdjustableTimeProvider _time = null!;
    private InMemoryLoginThrottle _throttle = null!;
    private FixedClock _clock = null!;
    private LogCapture _logs = null!;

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
        _throttle = new InMemoryLoginThrottle(_time);
        _clock = new FixedClock(Start.UtcDateTime);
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
            var handler = new SetupOwnerCommandHandler(_repository, _hasher, _clock, gate, NewIssuer(), new CapturingLogger<SetupOwnerCommandHandler>(_logs));
            var state = new GetSessionStateQueryHandler(_repository, _pictures, gate);

            (await state.Handle(new GetSessionStateQuery(false), CancellationToken.None)).SetupCodeRequired.ShouldBeTrue();
            (await handler.Handle(new SetupOwnerCommand(Password, Device), CancellationToken.None)).Result.ShouldBe(SetupOwnerResult.SetupCodeRefused);
            _repository.Owner.ShouldBeNull();
            for (var attempt = 1; attempt < SetupCodeRules.MaxFailedAttempts; attempt++)
            {
                await handler.Handle(new SetupOwnerCommand(Password, Device, "AAAA-AAAA-AAAA-AAAA"), CancellationToken.None);
            }

            var blocked = await handler.Handle(new SetupOwnerCommand(Password, Device, code), CancellationToken.None);
            blocked.Result.ShouldBe(SetupOwnerResult.SetupCodeBlocked);
            blocked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));
            _repository.Owner.ShouldBeNull();
            _time.Advance(TimeSpan.FromMinutes(SetupCodeRules.BlockMinutes));

            (await handler.Handle(new SetupOwnerCommand(Password, Device, code), CancellationToken.None)).Result.ShouldBe(SetupOwnerResult.Created);
            _repository.Owner.ShouldNotBeNull();
            File.Exists(file).ShouldBeFalse();
            (await state.Handle(new GetSessionStateQuery(false), CancellationToken.None)).SetupCodeRequired.ShouldBeFalse();
            (await handler.Handle(new SetupOwnerCommand(NewPassword, Device, code), CancellationToken.None)).Result.ShouldBe(SetupOwnerResult.AlreadyExists);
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
    public async Task A_login_before_the_setup_asks_for_the_setup_and_counts_nothing()
    {
        var outcome = await LoginAsync(Password);

        outcome.Result.ShouldBe(OwnerLoginResult.SetupRequired);
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            _throttle.TryReserve().ShouldBeNull();
        }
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
    public async Task After_five_wrong_passwords_even_the_right_one_is_locked_until_the_lockout_ends()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            (await LoginAsync(WrongPassword)).Result.ShouldBe(OwnerLoginResult.WrongPassword);
        }

        var locked = await LoginAsync(Password);
        locked.Result.ShouldBe(OwnerLoginResult.Locked);
        locked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(LoginThrottleDefaults.LockoutMinutes));

        _time.Advance(TimeSpan.FromMinutes(LoginThrottleDefaults.LockoutMinutes));
        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.SignedIn);
    }

    [Test]
    public async Task A_locked_sign_in_never_reaches_the_password_check()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            await LoginAsync(WrongPassword);
        }

        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.Locked);

        _counting.VerifyCount.ShouldBe(LoginThrottleDefaults.MaxFailedAttempts);
    }

    [Test]
    public async Task A_locked_password_change_never_reaches_the_password_check()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            await ChangeAsync(WrongPassword, NewPassword);
        }

        (await ChangeAsync(Password, NewPassword)).Result.ShouldBe(ChangeOwnerPasswordResult.Locked);

        _counting.VerifyCount.ShouldBe(LoginThrottleDefaults.MaxFailedAttempts);
    }

    [Test]
    public async Task Sign_in_and_password_change_share_one_counter_of_password_checks()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            if (attempt % 2 == 0)
            {
                await LoginAsync(WrongPassword);
            }
            else
            {
                await ChangeAsync(WrongPassword, NewPassword);
            }
        }

        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.Locked);
        (await ChangeAsync(Password, NewPassword)).Result.ShouldBe(ChangeOwnerPasswordResult.Locked);

        _counting.VerifyCount.ShouldBe(LoginThrottleDefaults.MaxFailedAttempts);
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
    public async Task Wrong_current_passwords_share_the_lock_with_the_sign_in()
    {
        await SetupAsync();
        for (var attempt = 0; attempt < LoginThrottleDefaults.MaxFailedAttempts; attempt++)
        {
            await ChangeAsync(WrongPassword, NewPassword);
        }

        (await LoginAsync(Password)).Result.ShouldBe(OwnerLoginResult.Locked);
        (await ChangeAsync(Password, NewPassword)).Result.ShouldBe(ChangeOwnerPasswordResult.Locked);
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

    private GetSessionStateQueryHandler NewStateHandler() => new(_repository, _pictures, LocalSetupCode());

    private SetupOwnerCommandHandler NewSetupHandler() =>
        new(_repository, _hasher, _clock, LocalSetupCode(), NewIssuer(), new CapturingLogger<SetupOwnerCommandHandler>(_logs));

    private OwnerSessionIssuer NewIssuer() => new(_sessions, _time);

    private SetupCodeGate LocalSetupCode() => new(false, LocalSetupCodePath, _time, new CapturingLogger<SetupCodeGate>(_logs));

    private Task<SetupOwnerOutcome> SetupAsync() => NewSetupHandler().Handle(new SetupOwnerCommand(Password, Device), CancellationToken.None);

    private Task<OwnerLoginOutcome> LoginAsync(string password) =>
        new LoginOwnerCommandHandler(_repository, _counting, _throttle, NewIssuer(), new CapturingLogger<LoginOwnerCommandHandler>(_logs))
            .Handle(new LoginOwnerCommand(password, Device), CancellationToken.None);

    private Task<ChangeOwnerPasswordOutcome> ChangeAsync(string current, string next, Guid? currentSession = null) =>
        new ChangeOwnerPasswordCommandHandler(_repository, _counting, _throttle, _clock, new CapturingLogger<ChangeOwnerPasswordCommandHandler>(_logs))
            .Handle(new ChangeOwnerPasswordCommand(current, next, currentSession ?? Guid.Empty), CancellationToken.None);
}
