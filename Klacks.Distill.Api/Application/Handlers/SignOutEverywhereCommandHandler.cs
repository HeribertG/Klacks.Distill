// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs the owner out on every device, the asking one included: every session is revoked on the server and fails on its next request.
/// Logs the number of ended sessions only; the sign-in log gets a row with the asking session.
/// </summary>
/// <param name="sessions">Revokes the sessions</param>
/// <param name="time">The time of the revocation</param>
/// <param name="events">Writes the sign-in log</param>
/// <param name="logger">Logs the outcome</param>
public sealed class SignOutEverywhereCommandHandler(
    IOwnerSessionRepository sessions, TimeProvider time, SignInEventRecorder events, ILogger<SignOutEverywhereCommandHandler> logger)
    : IRequestHandler<SignOutEverywhereCommand, Unit>
{
    public async Task<Unit> Handle(SignOutEverywhereCommand request, CancellationToken cancellationToken)
    {
        var ended = await sessions.RevokeAllAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        logger.LogInformation("Owner signed out everywhere, {EndedSessions} sessions ended", ended);
        await events.RecordAsync(
            SignInEventKind.SignOutEverywhere, SignInEventOutcome.Succeeded, null, request.Device, request.CurrentSessionId);
        return Unit.Value;
    }
}
