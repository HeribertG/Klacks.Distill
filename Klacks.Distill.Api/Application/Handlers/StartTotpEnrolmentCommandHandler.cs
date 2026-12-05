// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts an authenticator set-up (or the replacement of the one in use) for the session of the request: a new random secret that waits
/// in memory, bound to this session, for <see cref="TotpDefaults.PendingEnrolmentMinutes"/> minutes. Nothing is stored and nothing
/// changes for the sign-in until a code confirms it. Replacing an authenticator in use needs a current code of it (owner decision L4),
/// checked under the step-up brake of this session and used once; only a session opened with a recovery code (the phone is lost) may
/// replace it without one. The answer is the one place that carries the secret.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="pending">Keeps the waiting set-up</param>
/// <param name="secondFactor">Checks the current code</param>
/// <param name="factors">Stores the accepted step of the current code</param>
/// <param name="throttle">The persistent brake</param>
/// <param name="time">The start of the set-up</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class StartTotpEnrolmentCommandHandler(
    IOwnerAccountRepository repository,
    IPendingTotpEnrolmentStore pending,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    IAuthThrottleRepository throttle,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<StartTotpEnrolmentCommandHandler> logger) : IRequestHandler<StartTotpEnrolmentCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StartTotpEnrolmentCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (owner.HasTotp && request.SessionAuthMethod != OwnerAuthMethod.PasswordRecoveryCode)
        {
            if (request.CurrentCode is null)
            {
                return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
            }

            var counters = AuthThrottleCounters.ForStepUp(request.SessionId);
            var reservation = await throttle.ReserveAsync(counters, now, cancellationToken);
            if (reservation.RetryAfter is { } retryAfter)
            {
                return new SecondFactorOutcome(SecondFactorResult.Locked, retryAfter);
            }

            var step = secondFactor.MatchTotp(owner, request.CurrentCode, now);
            if (step is null || !await factors.TryAcceptTotpStepAsync(step.Value, cancellationToken))
            {
                logger.LogWarning("Authenticator replacement refused: wrong current code");
                await events.RecordFailureAsync(
                    SignInEventKind.TotpEnabled, OwnerAuthMethod.PasswordTotp, request.Device, request.SessionId, reservation);
                return new SecondFactorOutcome(SecondFactorResult.Refused);
            }

            await throttle.ClearAsync(counters, cancellationToken);
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(now.AddMinutes(TotpDefaults.PendingEnrolmentMinutes), null);
        pending.Put(PendingTotpEnrolmentKeys.ForSession(request.SessionId), enrolment);
        return new SecondFactorOutcome(SecondFactorResult.Done, Enrolment: enrolment);
    }
}