// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Replaces the owner password after checking the current one under the brake of this session's password change
/// (<see cref="AuthThrottleCounters.ForPasswordChange"/>): its own counter, so a password way locked from the internet never keeps the
/// signed-in owner from changing the password, and a stolen session cannot lock the sign-in of the owner. A locked attempt is refused
/// before the password is looked at. A wrong current password and a success are written to the sign-in log. The new hash is stored and
/// every other session is revoked in one transaction; the session of the request stays signed in with its cookie unchanged. From a
/// restricted session (recovery way) the change is announced after the password check and done only once released
/// (<see cref="RecoveryRestrictionGate"/>).
/// </summary>
/// <param name="repository">Reads the owner row and stores the new hash, ending the other sessions</param>
/// <param name="hasher">Checks the current and hashes the new password</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="clock">The moment of the attempt and of the change</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="gate">Announces the change instead when the session is restricted to the recovery way</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class ChangeOwnerPasswordCommandHandler(
    IOwnerAccountRepository repository,
    IOwnerPasswordHasher hasher,
    IAuthThrottleRepository throttle,
    IDistillClock clock,
    SignInEventRecorder events,
    RecoveryRestrictionGate gate,
    ILogger<ChangeOwnerPasswordCommandHandler> logger) : IRequestHandler<ChangeOwnerPasswordCommand, ChangeOwnerPasswordOutcome>
{
    public async Task<ChangeOwnerPasswordOutcome> Handle(ChangeOwnerPasswordCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null);
        }

        var counters = AuthThrottleCounters.ForPasswordChange(request.CurrentSessionId);
        var reservation = await throttle.ReserveAsync(counters, clock.UtcNow, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("Owner password change refused: locked after too many wrong passwords");
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Locked, retryAfter);
        }

        if (hasher.Verify(owner.PasswordHash, request.CurrentPassword) == OwnerPasswordCheck.Wrong)
        {
            logger.LogWarning("Owner password change refused: wrong current password");
            await events.RecordFailureAsync(
                SignInEventKind.PasswordChange, OwnerAuthMethod.Password, request.Device, request.CurrentSessionId, reservation);
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.WrongPassword, null);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.PasswordChange, Guid.Empty, request.CurrentSessionId, request.Device, OwnerAuthMethod.Password);
        if (await gate.PassOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Announced, null, effectiveUtc);
        }

        if (!await repository.SavePasswordAsync(
                hasher.Hash(request.NewPassword), clock.UtcNow, request.CurrentSessionId, cancellationToken))
        {
            return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.SetupRequired, null);
        }

        logger.LogInformation("Owner password changed, other sessions ended");
        await events.RecordAsync(
            SignInEventKind.PasswordChange, SignInEventOutcome.Succeeded, OwnerAuthMethod.Password, request.Device, request.CurrentSessionId);
        return new ChangeOwnerPasswordOutcome(ChangeOwnerPasswordResult.Changed, null);
    }
}
