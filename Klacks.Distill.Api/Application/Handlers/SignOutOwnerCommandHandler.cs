// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs this device out: the session of the request is revoked on the server, so a copied cookie cannot outlive the sign-out. Other
/// devices stay signed in. Nothing is logged but the fact; the sign-in log gets a row when a session was ended.
/// </summary>
/// <param name="sessions">Revokes the session</param>
/// <param name="time">The time of the revocation</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome kind only</param>
public sealed class SignOutOwnerCommandHandler(
    IOwnerSessionRepository sessions, TimeProvider time, SignInEventRecorder events, ILogger<SignOutOwnerCommandHandler> logger) : IRequestHandler<SignOutOwnerCommand, Unit>
{
    public async Task<Unit> Handle(SignOutOwnerCommand request, CancellationToken cancellationToken)
    {
        if (await sessions.RevokeAsync(request.SessionId, time.GetUtcNow().UtcDateTime, cancellationToken))
        {
            logger.LogInformation("Owner signed out on this device");
            await events.RecordAsync(SignInEventKind.SignOut, SignInEventOutcome.Succeeded, null, request.Device, request.SessionId);
        }

        return Unit.Value;
    }
}
