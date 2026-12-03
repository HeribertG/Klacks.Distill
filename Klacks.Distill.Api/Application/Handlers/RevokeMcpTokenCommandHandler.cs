// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Revokes an MCP token at the current time. The row stays, so the list and the call log keep their history.
/// </summary>
/// <param name="tokens">Writes the revocation</param>
/// <param name="time">Names the time of the revocation</param>
public sealed class RevokeMcpTokenCommandHandler(IMcpTokenRepository tokens, TimeProvider time) : IRequestHandler<RevokeMcpTokenCommand, bool>
{
    public Task<bool> Handle(RevokeMcpTokenCommand request, CancellationToken cancellationToken) =>
        tokens.RevokeAsync(request.Id, time.GetUtcNow().UtcDateTime, cancellationToken);
}
