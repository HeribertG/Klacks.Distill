// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lifts every lock of the sign-in brake (login design §7.2: with a passkey the owner can lift every global lock): every counter of
/// every way goes, escalation levels included, and one <see cref="SignInEventKind.LocksLifted"/> row is written. The route lets only a
/// session through whose owner a passkey proved within the freshness time, never a session that only a recovery code or a password
/// confirmed; a restricted session (recovery code, or a passkey still in its wait) is refused here even after a passkey step-up (<see cref="PasskeyRules.MayLiftLocks"/>,
/// logged as a failed <see cref="SignInEventKind.LocksLifted"/>).
/// </summary>
/// <param name="throttle">The persistent brake</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the count only</param>
public sealed class LiftSignInLocksCommandHandler(
    IAuthThrottleRepository throttle,
    SignInEventRecorder events,
    ILogger<LiftSignInLocksCommandHandler> logger) : IRequestHandler<LiftSignInLocksCommand, bool>
{
    public async Task<bool> Handle(LiftSignInLocksCommand request, CancellationToken cancellationToken)
    {
        if (!PasskeyRules.MayLiftLocks(request.RecoveryRestricted))
        {
            await events.RecordAsync(
                SignInEventKind.LocksLifted, SignInEventOutcome.Failed, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
            return false;
        }

        var lifted = await throttle.ClearAllAsync(cancellationToken);
        logger.LogInformation("Sign-in locks lifted by the owner ({Count} counters)", lifted);
        await events.RecordAsync(
            SignInEventKind.LocksLifted, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return true;
    }
}
