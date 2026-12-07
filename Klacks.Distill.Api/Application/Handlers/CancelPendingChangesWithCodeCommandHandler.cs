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
/// The anonymous cancel of the recovery way with a code of the authenticator app. A stranger on the recovery way cannot have replaced the
/// app (that waits too), so a right code proves the owner. It only cancels: every announcement, every passkey still in its wait and every
/// restricted session end, nothing is opened. Every attempt counts on its own brake (<see cref="AuthThrottleCounters.ForCancel"/>: per
/// address and for the whole way) before anything is checked; a locked attempt is refused at once. A code is accepted once (its time step
/// is stored), so a guessed code never opens a sign-in. A wrong code is logged as a failed
/// <see cref="SignInEventKind.PendingChangesCancelled"/>; a success always writes the cancel to the sign-in log, which is a security alert.
/// An owner without the app (a passkey chosen at the setup) gets <see cref="SecondFactorResult.NotPossible"/>: such an owner cancels by
/// signing in with a passkey out of its wait (<see cref="CompletePasskeySignInCommandHandler"/>). A recovery code never cancels, because it
/// is what the stranger on the recovery way holds.
/// </summary>
/// <param name="owners">Reads the owner row</param>
/// <param name="secondFactor">Checks the code</param>
/// <param name="factors">Stores the accepted time step</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="cancel">Ends the recovery way</param>
/// <param name="time">The moment of the attempt</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class CancelPendingChangesWithCodeCommandHandler(
    IOwnerAccountRepository owners,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IAuthThrottleRepository throttle,
    RecoveryRestrictionCancel cancel,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<CancelPendingChangesWithCodeCommandHandler> logger) : IRequestHandler<CancelPendingChangesWithCodeCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(CancelPendingChangesWithCodeCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
        }

        var owner = await owners.FindAsync(cancellationToken);
        if (owner is null || !owner.HasTotp)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        var counters = AuthThrottleCounters.ForCancel(request.Device.Ip);
        var now = time.GetUtcNow().UtcDateTime;
        var reservation = await throttle.ReserveAsync(counters, now, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("Cancel of the recovery way refused: locked after too many wrong codes");
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        var step = secondFactor.MatchTotp(owner, request.Code, now);
        if (step is null || !await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken))
        {
            logger.LogWarning("Cancel of the recovery way refused: wrong code");
            await events.RecordFailureAsync(SignInEventKind.PendingChangesCancelled, null, request.Device, null, reservation);
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        await cancel.CancelAsync(null, request.Device, null, cancellationToken, alwaysLogged: true);
        return new SecondFactorOutcome(SecondFactorResult.Done);
    }
}
