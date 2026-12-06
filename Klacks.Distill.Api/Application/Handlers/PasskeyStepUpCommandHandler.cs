// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// The step-up of a signed-in session with a passkey (login design §4.1, §5): <see cref="PasskeyAssertionCheck"/> checks the answer of
/// a ceremony this session started, under the brake of the passkey way (never the step-up counter of the session, so wrong
/// authenticator codes do not block it). On success the session's freshness and its passkey proof are renewed; the session id and the
/// cookie stay. The sign-in method of the session does not change. A passkey still in its wait (added in a restricted session) steps
/// up only a restricted session, which it cannot lift out of the restriction; an unrestricted session refuses it, so such a passkey never
/// renews the proof that cancels the recovery way or lifts the locks.
/// </summary>
/// <param name="check">Checks the answer</param>
/// <param name="sessions">Renews the freshness of the session</param>
/// <param name="time">The moment of the step-up</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class PasskeyStepUpCommandHandler(
    PasskeyAssertionCheck check,
    IOwnerSessionRepository sessions,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<PasskeyStepUpCommandHandler> logger) : IRequestHandler<PasskeyStepUpCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(PasskeyStepUpCommand request, CancellationToken cancellationToken)
    {
        var (passkey, refusal) = await check.CheckAsync(
            request.CeremonyId,
            PasskeyCeremonyPurpose.StepUp,
            request.SessionId,
            request.Assertion,
            SignInEventKind.StepUp,
            request.Device,
            cancellationToken);
        if (passkey is null)
        {
            return refusal!;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (!request.RecoveryRestricted && !passkey.IsTrustedAt(now))
        {
            logger.LogWarning("Step-up refused: a passkey still in its wait cannot confirm an unrestricted session");
            await events.RecordAsync(
                SignInEventKind.StepUp, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
            return new PasskeyOutcome(PasskeyResult.Refused);
        }

        if (!await sessions.RenewAuthenticationAsync(request.SessionId, now, true, cancellationToken))
        {
            return new PasskeyOutcome(PasskeyResult.SetupRequired);
        }

        logger.LogInformation("Step-up done ({Method})", OwnerAuthMethod.Passkey);
        await events.RecordAsync(
            SignInEventKind.StepUp, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(PasskeyResult.Done);
    }
}
