// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Signs the owner out on every device, the asking one included: every session is revoked on the server and fails on its next request.
/// Logs the number of ended sessions only.
/// </summary>
/// <param name="sessions">Revokes the sessions</param>
/// <param name="time">The time of the revocation</param>
/// <param name="logger">Logs the outcome</param>
public sealed class SignOutEverywhereCommandHandler(
    IOwnerSessionRepository sessions, TimeProvider time, ILogger<SignOutEverywhereCommandHandler> logger)
    : IRequestHandler<SignOutEverywhereCommand, Unit>
{
    public async Task<Unit> Handle(SignOutEverywhereCommand request, CancellationToken cancellationToken)
    {
        var ended = await sessions.RevokeAllAsync(time.GetUtcNow().UtcDateTime, cancellationToken);
        logger.LogInformation("Owner signed out everywhere, {EndedSessions} sessions ended", ended);
        return Unit.Value;
    }
}
