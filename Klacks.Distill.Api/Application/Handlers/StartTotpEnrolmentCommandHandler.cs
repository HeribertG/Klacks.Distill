// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts an authenticator set-up (or the replacement of the one in use) for the session of the request: a new random secret that waits
/// in memory, bound to this session, for <see cref="TotpDefaults.PendingEnrolmentMinutes"/> minutes. Nothing is stored and nothing
/// changes for the sign-in until a code confirms it. Replacing an authenticator in use needs a current code of it
/// (<see cref="CurrentCodeRule"/>, checked by <see cref="StepUpCodeCheck"/>). The answer is the one place that carries the secret.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="pending">Keeps the waiting set-up</param>
/// <param name="check">Checks the current code under the step-up brake</param>
/// <param name="gate">Announces the replacement instead when the session is restricted to the recovery way (the confirm uses the
/// released announcement up)</param>
/// <param name="time">The start of the set-up</param>
public sealed class StartTotpEnrolmentCommandHandler(
    IOwnerAccountRepository repository,
    IPendingTotpEnrolmentStore pending,
    StepUpCodeCheck check,
    TimeProvider time,
    RecoveryRestrictionGate gate)
    : IRequestHandler<StartTotpEnrolmentCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StartTotpEnrolmentCommand request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        if (owner is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (CurrentCodeRule.Applies(owner, request.SessionAuthMethod))
        {
            if (request.CurrentCode is null)
            {
                return new SecondFactorOutcome(SecondFactorResult.CodeMissing);
            }

            var attempt = new StepUpCodeAttempt(request.SessionId, request.Device, SignInEventKind.TotpEnabled, request.CurrentCode);
            if (await check.CheckAsync(owner, attempt, now, cancellationToken) is { } refusal)
            {
                return refusal;
            }
        }

        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.TotpEnabled, Guid.Empty, request.SessionId, request.Device, OwnerAuthMethod.PasswordTotp);
        if (await gate.PeekOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new SecondFactorOutcome(SecondFactorResult.Announced, EffectiveUtc: effectiveUtc);
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(now.AddMinutes(TotpDefaults.PendingEnrolmentMinutes), null);
        pending.Put(PendingTotpEnrolmentKeys.ForSession(request.SessionId), enrolment);
        return new SecondFactorOutcome(SecondFactorResult.Done, Enrolment: enrolment);
    }
}