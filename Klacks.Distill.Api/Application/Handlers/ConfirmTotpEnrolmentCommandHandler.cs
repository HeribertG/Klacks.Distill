// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Confirms the waiting authenticator set-up of the session with a code from the app. Only a right code makes the authenticator active:
/// its secret is stored encrypted with the confirming step (that code cannot be used again), a new set of recovery codes replaces any
/// earlier one, and every other session is revoked (login design §4.5); this session stays. Every attempt counts against the set-up, which
/// ends after the limit. The new recovery codes are in the answer, the only time they are shown. In a restricted session the released
/// announcement is only looked at before the set-up is taken, and used up after it, so a wrong or expired set-up never wastes it.
/// </summary>
/// <param name="pending">The waiting set-ups</param>
/// <param name="secondFactor">Checks the code, protects the secret, makes the recovery codes</param>
/// <param name="factors">Stores the authenticator</param>
/// <param name="time">The moment of the confirmation</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="gate">Announces the change instead when the session is restricted to the recovery way</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class ConfirmTotpEnrolmentCommandHandler(
    IPendingTotpEnrolmentStore pending,
    OwnerSecondFactor secondFactor,
    IOwnerSecondFactorRepository factors,
    TimeProvider time,
    SignInEventRecorder events,
    RecoveryRestrictionGate gate,
    ILogger<ConfirmTotpEnrolmentCommandHandler> logger) : IRequestHandler<ConfirmTotpEnrolmentCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(ConfirmTotpEnrolmentCommand request, CancellationToken cancellationToken)
    {
        var key = PendingTotpEnrolmentKeys.ForSession(request.SessionId);
        var now = time.GetUtcNow().UtcDateTime;
        var enrolment = pending.ReserveAttempt(key, now);
        if (enrolment is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.NoPendingEnrolment);
        }

        var step = OwnerSecondFactor.MatchPending(enrolment.Base32Secret, request.Code, now);
        if (step is null)
        {
            logger.LogWarning("Authenticator set-up refused: wrong code");
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.TotpEnabled, Guid.Empty, request.SessionId, request.Device, OwnerAuthMethod.PasswordTotp);
        if (await gate.PeekOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new SecondFactorOutcome(SecondFactorResult.Announced, EffectiveUtc: effectiveUtc);
        }

        if (!pending.TryRemove(key, enrolment))
        {
            return new SecondFactorOutcome(SecondFactorResult.NoPendingEnrolment);
        }

        if (!await gate.UseUpAsync(change, cancellationToken))
        {
            logger.LogWarning("Authenticator set-up refused: its announcement was cancelled meanwhile");
            return new SecondFactorOutcome(SecondFactorResult.Refused);
        }

        var codes = secondFactor.NewRecoveryCodes(now);
        if (!await factors.EnableTotpAsync(
                secondFactor.Protect(enrolment.Base32Secret), step.Value, now, codes.Rows, request.SessionId, cancellationToken))
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        logger.LogInformation("Authenticator set up, other sessions ended");
        await events.RecordAsync(SignInEventKind.TotpEnabled, SignInEventOutcome.Succeeded, OwnerAuthMethod.PasswordTotp, request.Device, request.SessionId);
        return new SecondFactorOutcome(SecondFactorResult.Done, RecoveryCodes: codes.Plain);
    }
}
