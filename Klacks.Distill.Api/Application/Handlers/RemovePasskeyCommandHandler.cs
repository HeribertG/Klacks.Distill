// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes one passkey (the route needs a fresh sign-in) and, like every removal of a way in (login design §4.5), ends every other
/// signed-in session; the asking one stays. Removing the last passkey is allowed (the UI warns). Written to the sign-in log as
/// <see cref="SignInEventKind.PasskeyRemoved"/>.
/// </summary>
/// <param name="passkeys">Removes the passkey and revokes the other sessions</param>
/// <param name="time">The moment of the removal</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class RemovePasskeyCommandHandler(
    IOwnerPasskeyRepository passkeys,
    TimeProvider time,
    SignInEventRecorder events,
    ILogger<RemovePasskeyCommandHandler> logger) : IRequestHandler<RemovePasskeyCommand, bool>
{
    public async Task<bool> Handle(RemovePasskeyCommand request, CancellationToken cancellationToken)
    {
        if (!await passkeys.RemoveAsync(request.Id, time.GetUtcNow().UtcDateTime, request.SessionId, cancellationToken))
        {
            return false;
        }

        logger.LogInformation("Passkey removed");
        await events.RecordAsync(
            SignInEventKind.PasskeyRemoved, SignInEventOutcome.Succeeded, OwnerAuthMethod.Passkey, request.Device, request.SessionId);
        return true;
    }
}
