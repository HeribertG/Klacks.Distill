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
/// changes for the sign-in until a code confirms it. The answer is the one place that carries the secret.
/// </summary>
/// <param name="repository">Reads whether an owner exists</param>
/// <param name="pending">Keeps the waiting set-up</param>
/// <param name="time">The start of the set-up</param>
public sealed class StartTotpEnrolmentCommandHandler(IOwnerAccountRepository repository, IPendingTotpEnrolmentStore pending, TimeProvider time)
    : IRequestHandler<StartTotpEnrolmentCommand, SecondFactorOutcome>
{
    public async Task<SecondFactorOutcome> Handle(StartTotpEnrolmentCommand request, CancellationToken cancellationToken)
    {
        if (await repository.FindAsync(cancellationToken) is null)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupRequired);
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(
            time.GetUtcNow().UtcDateTime.AddMinutes(TotpDefaults.PendingEnrolmentMinutes), null);
        pending.Put(PendingTotpEnrolmentKeys.ForSession(request.SessionId), enrolment);
        return new SecondFactorOutcome(SecondFactorResult.Done, Enrolment: enrolment);
    }
}
