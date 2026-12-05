// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one check of an authenticator code for a protected change of a signed-in session (step-up, replacing or removing the
/// authenticator, new recovery codes): the attempt is counted on the step-up brake of the session before anything is checked
/// (<see cref="AuthThrottleCounters.ForStepUp"/>), a locked brake refuses it, then the other secret (if any) and the code are checked
/// and the code's time step is stored atomically, so a code is used once. A refusal is logged by kind and written to the sign-in log; a
/// success clears the brake of the session.
/// </summary>
/// <param name="secondFactor">Checks the code</param>
/// <param name="factors">Stores the accepted step</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class StepUpCodeCheck(
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IAuthThrottleRepository throttle,
    SignInEventRecorder events,
    ILogger<StepUpCodeCheck> logger)
{
    /// <param name="owner">The owner row with its authenticator</param>
    /// <param name="attempt">The change, its code and the other secret</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    /// <returns>Null when the check passed; otherwise the refusal (<see cref="SecondFactorResult.Locked"/> or
    /// <see cref="SecondFactorResult.Refused"/>)</returns>
    public async Task<SecondFactorOutcome?> CheckAsync(
        OwnerAccount owner, StepUpCodeAttempt attempt, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var counters = AuthThrottleCounters.ForStepUp(attempt.SessionId);
        var reservation = await throttle.ReserveAsync(counters, nowUtc, cancellationToken);
        if (reservation.RetryAfter is { } retryAfter)
        {
            logger.LogWarning("{Kind} refused: locked after too many failed attempts", attempt.Kind);
            return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
        }

        var otherRight = attempt.OtherSecretRight?.Invoke() ?? true;
        var step = attempt.CodeNeeded ? secondFactor.MatchTotp(owner, attempt.Code, nowUtc) : null;
        var codeRight = !attempt.CodeNeeded
            || (otherRight && step is not null && await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken));
        if (!otherRight || !codeRight)
        {
            logger.LogWarning("{Kind} refused: wrong password or code", attempt.Kind);
            await events.RecordFailureAsync(attempt.Kind, MethodOf(attempt), attempt.Device, attempt.SessionId, reservation);
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        await throttle.ClearAsync(counters, cancellationToken);
        return null;
    }

    /// <param name="attempt">The checked change</param>
    /// <returns>The method the sign-in log names for it</returns>
    public static OwnerAuthMethod MethodOf(StepUpCodeAttempt attempt) =>
        attempt.CodeNeeded ? OwnerAuthMethod.PasswordTotp : OwnerAuthMethod.Password;
}