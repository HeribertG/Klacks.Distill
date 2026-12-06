// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes one passkey (the route needs a fresh sign-in) and, like every removal of a way in (login design §4.5), ends every other
/// signed-in session; the asking one stays. Removing the last passkey is allowed (the UI warns). Written to the sign-in log as
/// <see cref="SignInEventKind.PasskeyRemoved"/>. From a restricted session (recovery way) the removal of a known passkey is announced and
/// done only once released (<see cref="RecoveryRestrictionGate"/>).
/// </summary>
/// <param name="passkeys">Removes the passkey and revokes the other sessions</param>
/// <param name="time">The moment of the removal</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="gate">Announces the change instead when the session is restricted to the recovery way</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class RemovePasskeyCommandHandler(
    IOwnerPasskeyRepository passkeys,
    TimeProvider time,
    SignInEventRecorder events,
    RecoveryRestrictionGate gate,
    ILogger<RemovePasskeyCommandHandler> logger) : IRequestHandler<RemovePasskeyCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(RemovePasskeyCommand request, CancellationToken cancellationToken)
    {
        if (!(await passkeys.ListAsync(cancellationToken)).Any(passkey => passkey.Id == request.Id))
        {
            return new PasskeyOutcome(PasskeyResult.NotFound);
        }

        var change = new RestrictedChangeRequest(
            request.RecoveryRestricted, SignInEventKind.PasskeyRemoved, request.Id, request.SessionId, request.Device, OwnerAuthMethod.Passkey);
        if (await gate.PassOrAnnounceAsync(change, cancellationToken) is { } effectiveUtc)
        {
            return new PasskeyOutcome(PasskeyResult.Announced, EffectiveUtc: effectiveUtc);
        }

        if (!await passkeys.RemoveAsync(request.Id, time.GetUtcNow().UtcDateTime, request.SessionId, cancellationToken))
        {
            return new PasskeyOutcome(PasskeyResult.NotFound);
        }

        logger.LogInformation("Passkey removed");
        await events.RecordAsync(
            SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return new PasskeyOutcome(PasskeyResult.Done);
    }
}
