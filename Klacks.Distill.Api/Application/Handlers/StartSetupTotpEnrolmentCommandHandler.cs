// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// The authenticator step of the first setup in the internet mode (login design §8): only while no owner exists and only with the right
/// one-time setup code (checked and counted by the setup code gate; a wrong code is written to the sign-in log), a new secret waits in
/// memory under the one setup key, with a random enrolment id that the setup must name together with a confirming code. A new start
/// replaces the waiting one. Nothing is stored in the database. The local mode has no such step (its setup needs no authenticator).
/// </summary>
/// <param name="repository">Reads whether an owner exists</param>
/// <param name="setupCode">Checks the setup code</param>
/// <param name="pending">Keeps the waiting set-up</param>
/// <param name="clock">The start of the set-up (the same clock as the setup)</param>
/// <param name="events">Writes the sign-in log</param>
public sealed class StartSetupTotpEnrolmentCommandHandler(
    IOwnerAccountRepository repository,
    ISetupCodeGate setupCode,
    IPendingTotpEnrolmentStore pending,
    IDistillClock clock,
    SignInEventRecorder events) : IRequestHandler<StartSetupTotpEnrolmentCommand, SecondFactorOutcome>
{
    private const int EnrolmentIdBytes = 16;

    public async Task<SecondFactorOutcome> Handle(StartSetupTotpEnrolmentCommand request, CancellationToken cancellationToken)
    {
        if (!setupCode.IsRequired)
        {
            return new SecondFactorOutcome(SecondFactorResult.NotPossible);
        }

        if (await repository.FindAsync(cancellationToken) is not null)
        {
            return new SecondFactorOutcome(SecondFactorResult.AlreadyExists);
        }

        var verdict = setupCode.Verify(request.SetupCode);
        if (verdict.Result == SetupCodeCheck.Blocked)
        {
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeBlocked, verdict.RetryAfter);
        }

        if (verdict.Result != SetupCodeCheck.Accepted)
        {
            await events.RecordAsync(SignInEventKind.Setup, SignInEventOutcome.Failed, null, request.Device, null);
            return new SecondFactorOutcome(SecondFactorResult.SetupCodeRefused);
        }

        var enrolment = OwnerSecondFactor.NewEnrolment(
            clock.UtcNow.AddMinutes(TotpDefaults.PendingEnrolmentMinutes),
            Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(EnrolmentIdBytes)));
        pending.Put(PendingTotpEnrolmentKeys.Setup, enrolment);
        return new SecondFactorOutcome(SecondFactorResult.Done, Enrolment: enrolment);
    }
}
