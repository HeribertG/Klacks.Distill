// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs the owner in with one request that carries everything (login design §7.1): the password, and the authenticator code or a
/// recovery code when the owner has an authenticator. There is no step in between that could tell whether the password alone was
/// right, so a wrong password and a wrong code give the same answer. The ways:
/// <list type="bullet">
/// <item>Password with authenticator code (<see cref="OwnerAuthMethod.PasswordTotp"/>): counted on the password way
/// (<see cref="AuthThrottleCounters.ForPassword"/>) before anything is checked; both parts are always checked; the code's time step is
/// stored atomically, so a code is never accepted twice.</item>
/// <item>Password with recovery code (<see cref="OwnerAuthMethod.PasswordRecoveryCode"/>; with an authenticator, and always in the
/// internet mode, whose owner may have chosen a passkey instead of the app at the setup): every attempt counts on its own address counter
/// and on the whole password way, and is refused (locked) while one of them is locked, before anything is checked; so the recovery way
/// never opens a second door for guessing passwords, and a lock of the whole password way never tells whether a password was right
/// (a right password counts like a wrong one; a success clears the counters like a sign-in with the code of the app). Both parts are always checked, so the
/// time of the answer does not tell a right password. The whole recovery way (<see cref="AuthThrottleCounters.RecoveryPath"/>) counts
/// only an attempt whose password was right; while it is locked every attempt gets the same refusal as a wrong password, right password
/// or not, so the lock never tells whether a password was right. A refused attempt does the same work whether the password was right
/// or wrong (apart from the one attempt that sets the lock of the recovery way, which also writes the lock's row): the same checks,
/// then one reservation that reads the recovery way and
/// its shadow counter (<see cref="AuthThrottleCounters.RecoveryPathShadow"/>) and counts on one of them (the recovery way behind a
/// right password, the shadow behind a wrong one; on neither while the recovery way is locked), then one row in the sign-in log. A
/// code is used once (conditional update).</item>
/// <item>Password alone (<see cref="OwnerAuthMethod.Password"/>): only in the local mode and only while the owner has no authenticator.
/// The internet mode never opens a session on the password alone.</item>
/// </list>
/// A missing code where one is needed is refused before anything is counted. A locked attempt is refused before anything is checked,
/// and nothing is logged for it. A success removes only the counters of its own way. The session is opened only while the hash the
/// password was checked against is still stored. A correct password in an old hash format is re-hashed afterwards. A sign-in that came
/// with a still valid cookie ends that cookie's session. A session opened with a recovery code is restricted to the recovery way
/// (<see cref="RecoveryRestrictionGate"/>); every other sign-in cancels that way (<see cref="RecoveryRestrictionCancel"/>), because the
/// authenticator it proves cannot have been replaced before the wait.
/// </summary>
/// <param name="repository">Reads the owner row, saves a re-hash</param>
/// <param name="hasher">Checks the password</param>
/// <param name="secondFactor">Checks the authenticator code and the recovery codes</param>
/// <param name="factors">Stores the accepted step and the use of a recovery code</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="time">The moment of the attempt</param>
/// <param name="deployment">The deployment mode</param>
/// <param name="sessions">Opens the session</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="cancel">Cancels the recovery way after a sign-in it does not cover</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class LoginOwnerCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IAuthThrottleRepository throttle,
    TimeProvider time,
    IOptions<DeploymentOptions> deployment,
    OwnerSessionIssuer sessions,
    SignInEventRecorder events,
    RecoveryRestrictionCancel cancel,
    ILogger<LoginOwnerCommandHandler> logger) : IRequestHandler<LoginOwnerCommand, OwnerLoginOutcome>
{
    private static readonly OwnerLoginOutcome Refused = new(OwnerLoginResult.WrongPassword, null, null);

    public async Task<OwnerLoginOutcome> Handle(LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new OwnerLoginOutcome(OwnerLoginResult.SetupRequired, null, null);
        }

        var codeGiven = request.TotpCode is not null || request.RecoveryCode is not null;
        if (!codeGiven && (owner.HasTotp || deployment.Value.IsInternet))
        {
            return new OwnerLoginOutcome(OwnerLoginResult.SecondFactorMissing, null, null);
        }

        if (request.RecoveryCode is not null && (owner.HasTotp || deployment.Value.IsInternet))
        {
            return await SignInWithRecoveryCodeAsync(owner, request, cancellationToken);
        }

        return owner.HasTotp || deployment.Value.IsInternet
            ? await SignInWithTotpAsync(owner, request, cancellationToken)
            : await SignInWithPasswordAsync(owner, request, cancellationToken);
    }

    private async Task<OwnerLoginOutcome> SignInWithPasswordAsync(OwnerAccount owner, LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        var counters = AuthThrottleCounters.ForPassword(request.Device.Ip, deployment.Value.Mode);
        var reservation = await throttle.ReserveAsync(counters, Now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return Locked(retryAfter);
        }

        var check = hasher.Verify(owner.PasswordHash, request.Password);
        if (check == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner sign-in refused: wrong password");
            await events.RecordFailureAsync(SignInEventKind.SignIn, OwnerAuthMethod.Password, request.Device, null, reservation);
            return Refused;
        }

        return await OpenAsync(owner, request, check, OwnerAuthMethod.Password, counters, cancellationToken);
    }

    private async Task<OwnerLoginOutcome> SignInWithTotpAsync(OwnerAccount owner, LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        var counters = AuthThrottleCounters.ForPassword(request.Device.Ip, deployment.Value.Mode);
        var reservation = await throttle.ReserveAsync(counters, Now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return Locked(retryAfter);
        }

        var check = hasher.Verify(owner.PasswordHash, request.Password);
        var step = secondFactor.MatchTotp(owner, request.TotpCode, Now);
        if (check == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner sign-in refused: wrong password or code");
            await events.RecordFailureAsync(SignInEventKind.SignIn, OwnerAuthMethod.PasswordTotp, request.Device, null, reservation);
            return Refused;
        }

        if (!owner.HasTotp)
        {
            logger.LogWarning("Owner sign-in refused: the internet mode needs an authenticator and none is set up");
            await events.RecordFailureAsync(SignInEventKind.SecondFactorRefused, OwnerAuthMethod.PasswordTotp, request.Device, null, reservation);
            return Refused;
        }

        if (step is null || !await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken))
        {
            logger.LogWarning("Owner sign-in refused: wrong password or code");
            await events.RecordFailureAsync(SignInEventKind.SecondFactorRefused, OwnerAuthMethod.PasswordTotp, request.Device, null, reservation);
            return Refused;
        }

        return await OpenAsync(owner, request, check, OwnerAuthMethod.PasswordTotp, counters, cancellationToken);
    }

    private async Task<OwnerLoginOutcome> SignInWithRecoveryCodeAsync(
        OwnerAccount owner, LoginOwnerCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<AuthThrottleCounter> counted =
            [AuthThrottleCounters.ForRecoveryAddress(request.Device.Ip), .. AuthThrottleCounters.ForPasswordPath(deployment.Value.Mode)];
        IReadOnlyList<AuthThrottleCounter> path = [AuthThrottleCounters.RecoveryPath];
        IReadOnlyList<AuthThrottleCounter> shadow = [AuthThrottleCounters.RecoveryPathShadow];
        var reservation = await throttle.ReserveAsync(counted, Now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return Locked(retryAfter);
        }

        var check = hasher.Verify(owner.PasswordHash, request.Password);
        var stored = await secondFactor.MatchRecoveryCodeAsync(request.RecoveryCode, cancellationToken);
        var wrongPassword = check == OwnerPasswordCheck.Wrong;
        var pathReservation = await throttle.ReserveAsync(wrongPassword ? shadow : path, wrongPassword ? path : shadow, Now, cancellationToken);
        if (wrongPassword)
        {
            logger.LogWarning("Owner sign-in refused: wrong password or code");
            await events.RecordFailureAsync(SignInEventKind.SignIn, OwnerAuthMethod.PasswordRecoveryCode, request.Device, null, reservation);
            return Refused;
        }

        if (pathReservation.RetryAfter is not null)
        {
            logger.LogWarning("Owner sign-in refused: wrong password or code");
            await events.RecordFailureAsync(
                SignInEventKind.SecondFactorRefused, OwnerAuthMethod.PasswordRecoveryCode, request.Device, null, reservation);
            return Refused;
        }

        if (stored is null || !await factors.TryUseRecoveryCodeAsync(stored.Id, Now, cancellationToken))
        {
            logger.LogWarning("Owner sign-in refused: wrong password or code");
            var locked = new AuthThrottleReservation(null, [.. reservation.LockedScopes, .. pathReservation.LockedScopes]);
            await events.RecordFailureAsync(SignInEventKind.SecondFactorRefused, OwnerAuthMethod.PasswordRecoveryCode, request.Device, null, locked);
            return Refused;
        }

        return await OpenAsync(
            owner, request, check, OwnerAuthMethod.PasswordRecoveryCode, [.. counted, .. path, .. shadow], cancellationToken);
    }

    private async Task<OwnerLoginOutcome> OpenAsync(
        OwnerAccount owner,
        LoginOwnerCommand request,
        OwnerPasswordCheck check,
        OwnerAuthMethod method,
        IReadOnlyList<AuthThrottleCounter> counters,
        CancellationToken cancellationToken)
    {
        var restricted = method == OwnerAuthMethod.PasswordRecoveryCode;
        var opened = await sessions.OpenAsync(
            owner.PasswordHash, method, request.Device, request.ReplacedSessionId, restricted, cancellationToken);
        if (opened is null)
        {
            logger.LogWarning("Owner sign-in refused: the password was changed meanwhile, or no place is free for a restricted session");
            await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Failed, method, request.Device, null);
            return Refused;
        }

        await throttle.ClearAsync(counters, cancellationToken);
        if (check == OwnerPasswordCheck.CorrectRehashNeeded
            && !await repository.SavePasswordHashAsync(owner.PasswordHash, hasher.Hash(request.Password), cancellationToken))
        {
            logger.LogInformation("Owner password re-hash skipped: the password was changed meanwhile");
        }

        logger.LogInformation("Owner signed in ({Method})", method);
        await events.RecordAsync(SignInEventKind.SignIn, SignInEventOutcome.Succeeded, method, request.Device, opened.Id);
        if (!restricted)
        {
            await cancel.CancelAsync(method, request.Device, opened.Id, cancellationToken);
        }

        return new OwnerLoginOutcome(OwnerLoginResult.SignedIn, opened.PlainToken, null);
    }

    private OwnerLoginOutcome Locked(TimeSpan retryAfter)
    {
        logger.LogWarning("Owner sign-in refused: locked after too many failed attempts");
        return new OwnerLoginOutcome(OwnerLoginResult.Locked, null, retryAfter);
    }

    private DateTime Now => time.GetUtcNow().UtcDateTime;
}
